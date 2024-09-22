using static Lucene.Index.DocValuesUpdate;
using Lucene.Search;
using Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Index;
public class BufferedUpdates : Accountable
{
    /* Rough logic: HashMap has an array[Entry] w/ varying
     load factor (say 2 * POINTER).  Entry is object w/
     Query key, Integer val, int hash, Entry next
     (OBJ_HEADER + 3*POINTER + INT).  Query we often
     undercount (say 24 bytes).  Integer is OBJ_HEADER + INT. */
    internal static readonly int BYTES_PER_DEL_QUERY = 5 * RamUsageEstimator.NUM_BYTES_OBJECT_REF + 2 * RamUsageEstimator.NUM_BYTES_OBJECT_HEADER + 2 * sizeof(int) + 24;
    internal readonly AtomicInt32 numFieldUpdates = new AtomicInt32();
    internal readonly DeletedTerms deleteTerms = new DeletedTerms();
    internal readonly Dictionary<Query, int> deleteQueries = new Dictionary<Query, int>();
    internal readonly Dictionary<string, FieldUpdatesBuffer> fieldUpdates = new Dictionary<string, FieldUpdatesBuffer>();
    public static readonly int MAX_INT = int.MaxValue;
    private readonly Counter bytesUsed = Counter.NewCounter(true);
    internal readonly Counter fieldUpdatesBytesUsed = Counter.NewCounter(true);
    private static readonly bool VERBOSE_DELETES = false;
    internal long gen;
    internal readonly string segmentName;
    public BufferedUpdates(string segmentName)
    {
        this.segmentName = segmentName;
    }

    public override string ToString()
    {
        if (VERBOSE_DELETES)
        {
            return ("gen=" + gen) + (", deleteTerms=" + deleteTerms) + (", deleteQueries=" + deleteQueries) + (", fieldUpdates=" + fieldUpdates) + (", bytesUsed=" + bytesUsed);
        }
        else
        {
            string s = "gen=" + gen;
            if (!deleteTerms.IsEmpty())
            {
                s += " " + deleteTerms.Size() + " unique deleted terms ";
            }

            if (deleteQueries.Count != 0)
            {
                s += " " + deleteQueries.Count + " deleted queries";
            }

            if (numFieldUpdates.Get() != 0)
            {
                s += " " + numFieldUpdates.Get() + " field updates";
            }

            if (bytesUsed.Get() != 0)
            {
                s += " bytesUsed=" + bytesUsed.Get();
            }

            return s;
        }
    }

    public virtual void AddQuery(Query query, int docIDUpto)
    {
        int current = deleteQueries.Put(query, docIDUpto);
        // increment bytes used only if the query wasn't added so far.
        if (current == null)
        {
            bytesUsed.AddAndGet(BYTES_PER_DEL_QUERY);
        }
    }

    public virtual void AddTerm(Term term, int docIDUpto)
    {
        int current = deleteTerms[term];
        if (current != -1 && docIDUpto < current)
        {
            // Only record the new number if it's greater than the
            // current one.  This is important because if multiple
            // threads are replacing the same doc at nearly the
            // same time, it's possible that one thread that got a
            // higher docID is scheduled before the other
            // threads.  If we blindly replace than we can
            // incorrectly get both docs indexed.
            return;
        }

        deleteTerms.Put(term, docIDUpto);
    }

    internal virtual void AddNumericUpdate(Lucene.Index.DocValuesUpdate.NumericDocValuesUpdate update, int docIDUpto)
    {
        FieldUpdatesBuffer buffer = fieldUpdates.ComputeIfAbsent(update.field, ((_) => new FieldUpdatesBuffer(fieldUpdatesBytesUsed, update, docIDUpto)));
        if (update.hasValue)
        {
            buffer.AddUpdate(update.term, update.GetValue(), docIDUpto);
        }
        else
        {
            buffer.AddNoValue(update.term, docIDUpto);
        }

        numFieldUpdates.IncrementAndGet();
    }

    internal virtual void AddBinaryUpdate(Lucene.Index.DocValuesUpdate.BinaryDocValuesUpdate update, int docIDUpto)
    {
        FieldUpdatesBuffer buffer = fieldUpdates.ComputeIfAbsent(update.field, ((_) => new FieldUpdatesBuffer(fieldUpdatesBytesUsed, update, docIDUpto)));
        if (update.hasValue)
        {
            buffer.AddUpdate(update.term, update.GetValue(), docIDUpto);
        }
        else
        {
            buffer.AddNoValue(update.term, docIDUpto);
        }

        numFieldUpdates.IncrementAndGet();
    }

    internal virtual void ClearDeleteTerms()
    {
        deleteTerms.Clear();
    }

    internal virtual void Clear()
    {
        deleteTerms.Clear();
        deleteQueries.Clear();
        numFieldUpdates.Set(0);
        fieldUpdates.Clear();
        bytesUsed.AddAndGet(-bytesUsed.Get());
        fieldUpdatesBytesUsed.AddAndGet(-fieldUpdatesBytesUsed.Get());
    }

    internal virtual bool Any()
    {
        return deleteTerms.Size() > 0 || deleteQueries.Count() > 0 || numFieldUpdates.Get() > 0;
    }

    public virtual long RamBytesUsed()
    {
        return bytesUsed.Get() + fieldUpdatesBytesUsed.Get() + deleteTerms.RamBytesUsed();
    }

    internal class DeletedTerms : Accountable
    {
        private readonly Counter bytesUsed;
        private readonly ByteBlockPool pool;
        private readonly Dictionary<string, BytesRefIntMap> deleteTerms = new Dictionary<string, BytesRefIntMap>();
        private int termsSize = 0;
        internal DeletedTerms()
        {
            bytesUsed = Counter.NewCounter();
            pool = new ByteBlockPool(new ByteBlockPool.DirectTrackingAllocator(bytesUsed));
        }

        /// <summary>
        /// Get the newest doc id of the deleted term.
        /// </summary>
        /// <param name = "term">The deleted term.</param>
        /// <returns>The newest doc id of this deleted term.</returns>
        internal virtual int Get(Term term)
        {
            BytesRefIntMap hash = deleteTerms[term.field];
            if (hash == null)
            {
                return -1;
            }

            return hash[term.bytes];
        }

        /// <summary>
        /// Put the newest doc id of the deleted term.
        /// </summary>
        /// <param name = "term">The deleted term.</param>
        /// <param name = "value">The newest doc id of the deleted term.</param>
        internal virtual void Put(Term term, int value)
        {
            BytesRefIntMap hash = deleteTerms.ComputeIfAbsent(term.field, ((_) =>
            {
                bytesUsed.AddAndGet(RamUsageEstimator.SizeOf(term.field));
                return new BytesRefIntMap(pool, bytesUsed);
            }));
            if (hash.Put(term.bytes, value))
            {
                termsSize++;
            }
        }

        internal virtual void Clear()
        {
            pool.Reset(false, false);
            bytesUsed.AddAndGet(-bytesUsed.Get());
            deleteTerms.Clear();
            termsSize = 0;
        }

        internal virtual int Size()
        {
            return termsSize;
        }

        internal virtual bool IsEmpty()
        {
            return termsSize == 0;
        }

        /// <summary>
        /// Just for test, not efficient.
        /// </summary>
        internal virtual HashSet<Term> KeySet()
        {
            return deleteTerms.EntrySet().Stream().FlatMap(((entry) => entry.GetValue().KeySet().Stream().Map(((b) => new Term(entry.GetKey(), b))))).Collect(Collectors.ToSet<Term>());
        }

        public interface DeletedTermConsumer<E>
        {
            void Accept(Term term, int docId);
        }

        /// <summary>
        /// Consume all terms in a sorted order.
        /// 
        /// <p>Note: This is a destructive operation as it calls {@link BytesRefHash#sort()}.
        /// </summary>
        /// <remarks>@seeBytesRefHash#sort</remarks>
        internal virtual void ForEachOrdered<E>(DeletedTermConsumer<E> consumer)
            where E : Exception
        {
            IList<KeyValuePair<string, BytesRefIntMap>> deleteFields = new List<KeyValuePair<string, BytesRefIntMap>>(deleteTerms.EntrySet());
            deleteFields.Sort(Map.Entry.ComparingByKey<string, BytesRefIntMap>());
            Term scratch = new Term("", new BytesRef());
            foreach (KeyValuePair<string, BufferedUpdates.BytesRefIntMap> deleteFieldEntry in deleteFields)
            {
                scratch.field = deleteFieldEntry.GetKey();
                BufferedUpdates.BytesRefIntMap terms = deleteFieldEntry.GetValue();
                int[] indices = terms.bytesRefHash.Sort();
                for (int i = 0; i < terms.bytesRefHash.Size(); i++)
                {
                    int index = indices[i];
                    terms.bytesRefHash.Get(index, scratch.bytes);
                    consumer.Accept(scratch, terms.values[index]);
                }
            }
        }

        /// <summary>
        /// Visible for testing.
        /// </summary>
        internal virtual ByteBlockPool GetPool()
        {
            return pool;
        }

        public virtual long RamBytesUsed()
        {
            return bytesUsed.Get();
        }

        /// <summary>
        /// Used for {@link BufferedUpdates#VERBOSE_DELETES}.
        /// </summary>
        public override string ToString()
        {
            return KeySet().Stream().Map(((t) => t + "=" + Get(t))).Collect(Collectors.Joining(", ", "{", "}"));
        }

        public int this[Lucene.Index.Term term]
        {
            get
            {
                return Get(term);
            }
        }
    }

    private class BytesRefIntMap
    {
        private static readonly long INIT_RAM_BYTES = RamUsageEstimator.ShallowSizeOfInstance(typeof(BytesRefIntMap)) + RamUsageEstimator.ShallowSizeOfInstance(typeof(BytesRefHash)) + RamUsageEstimator.SizeOf(new int[BytesRefHash.DEFAULT_CAPACITY]);
        private readonly Counter counter;
        internal readonly BytesRefHash bytesRefHash;
        internal int[] values;
        internal BytesRefIntMap(ByteBlockPool pool, Counter counter)
        {
            this.counter = counter;
            this.bytesRefHash = new BytesRefHash(pool, BytesRefHash.DEFAULT_CAPACITY, new BytesRefHash.DirectBytesStartArray(BytesRefHash.DEFAULT_CAPACITY, counter));
            this.values = new int[BytesRefHash.DEFAULT_CAPACITY];
            counter.AddAndGet(INIT_RAM_BYTES);
        }

        internal HashSet<BytesRef> KeySet()
        {
            BytesRef scratch = new BytesRef();
            HashSet<BytesRef> set = new HashSet<BytesRef>();
            for (int i = 0; i < bytesRefHash.Size(); i++)
            {
                bytesRefHash.Get(i, scratch);
                set.Add(BytesRef.DeepCopyOf(scratch));
            }

            return set;
        }

        internal bool Put(BytesRef key, int value)
        {
            if (!(value >= 0))
                Debug.Fail("value>=0");
            int e = bytesRefHash.Add(key);
            if (e < 0)
            {
                values[-e - 1] = value;
                return false;
            }
            else
            {
                if (e >= values.Length)
                {
                    int originLength = values.Length;
                    values = ArrayUtil.Grow(values, e + 1);
                    counter.AddAndGet((long)((values.Length - originLength)) * sizeof(int));
                }

                values[e] = value;
                return true;
            }
        }

        private int Get(BytesRef key)
        {
            int e = bytesRefHash.Find(key);
            if (e == -1)
            {
                return -1;
            }

            return values[e];
        }

        public int this[Lucene.Util.BytesRef key]
        {
            get
            {
                return Get(key);
            }
        }
    }
}