using static Org.Apache.Lucene.Search.DocIdSetIterator;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Packed;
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

namespace Org.Apache.Lucene.Index;
internal abstract class DocValuesFieldUpdates : Accountable
{
    protected static readonly int PAGE_SIZE = 1024;
    private static readonly long HAS_VALUE_MASK = 1;
    private static readonly long HAS_NO_VALUE_MASK = 0;
    // we use the first bit of each value to mark if the doc has a value or not
    private static readonly int SHIFT = 1;
    /// <summary>
    /// An iterator over documents and their updated values. Only documents with updates are returned
    /// by this iterator, and the documents are returned in increasing order.
    /// </summary>
    internal abstract class Iterator : DocValuesIterator
    {
        public override bool AdvanceExact(int target)
        {
            throw new NotSupportedException();
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override long Cost()
        {
            throw new NotSupportedException();
        }

        public abstract override int NextDoc(); // no IOException
        /// <summary>
        /// Returns a long value for the current document if this iterator is a long iterator.
        /// </summary>
        internal abstract long LongValue();
        /// <summary>
        /// Returns a binary value for the current document if this iterator is a binary value iterator.
        /// </summary>
        internal abstract BytesRef BinaryValue();
        /// <summary>
        /// Returns delGen for this packet.
        /// </summary>
        internal abstract long DelGen();
        /// <summary>
        /// Returns true if this doc has a value
        /// </summary>
        internal abstract bool HasValue();
        /// <summary>
        /// Wraps the given iterator as a BinaryDocValues instance.
        /// </summary>
        internal static BinaryDocValues AsBinaryDocValues(IEnumerator iterator)
        {
            return new AnonymousBinaryDocValues(iterator);
        }

        private sealed class AnonymousBinaryDocValues : BinaryDocValues
        {
            public override int DocID()
            {
                return iterator.DocID();
            }

            public override BytesRef BinaryValue()
            {
                return iterator.BinaryValue();
            }

            public override bool AdvanceExact(int target)
            {
                return iterator.AdvanceExact(target);
            }

            public override int NextDoc()
            {
                return iterator.NextDoc();
            }

            public override int Advance(int target)
            {
                return iterator.Advance(target);
            }

            public override long Cost()
            {
                return iterator.Cost();
            }

            private readonly IEnumerator iterator;
            public AnonymousBinaryDocValues(IEnumerator iterator)
            {
                this.iterator = iterator;
            }
        }

        /// <summary>
        /// Wraps the given iterator as a NumericDocValues instance.
        /// </summary>
        internal static NumericDocValues AsNumericDocValues(IEnumerator iterator)
        {
            return new AnonymousNumericDocValues(iterator);
        }

        private sealed class AnonymousNumericDocValues : NumericDocValues
        {
            public override long LongValue()
            {
                return iterator.LongValue();
            }

            public override bool AdvanceExact(int target)
            {
                throw new NotSupportedException();
            }

            public override int DocID()
            {
                return iterator.DocID();
            }

            public override int NextDoc()
            {
                return iterator.NextDoc();
            }

            public override int Advance(int target)
            {
                return iterator.Advance(target);
            }

            public override long Cost()
            {
                return iterator.Cost();
            }

            private readonly IEnumerator iterator;
            public AnonymousNumericDocValues(IEnumerator iterator)
            {
                this.iterator = iterator;
            }
        }
    }

    /// <summary>
    /// Merge-sorts multiple iterators, one per delGen, favoring the largest delGen that has updates
    /// for a given docID.
    /// </summary>
    public static IEnumerator MergedIterator(IEnumerator[] subs)
    {
        if (subs.Length == 1)
        {
            return subs[0];
        }

        PriorityQueue<IEnumerator> queue = new AnonymousPriorityQueue(subs.Length);
        foreach (IEnumerator sub in subs)
        {
            if (sub.NextDoc() != NO_MORE_DOCS)
            {
                queue.Add(sub);
            }
        }

        if (queue.Count() == 0)
        {
            return null;
        }

        return new AnonymousIEnumerator(queue);
    }

    private sealed class AnonymousPriorityQueue : PriorityQueue<IEnumerator>
    {
        protected override bool LessThan(IEnumerator a, IEnumerator b)
        {
            // sort by smaller docID
            int cmp = Integer.Compare(a.DocID(), b.DocID());
            if (cmp == 0)
            {
                // then by larger delGen
                cmp = Long.Compare(b.DelGen(), a.DelGen());
                // delGens are unique across our subs:
                if (!(cmp != 0))
                    Debug.Fail("cmp!=0");
            }

            return cmp < 0;
        }
    }

    private sealed class AnonymousIEnumerator : IEnumerator
    {
        private int doc = -1;
        public int NextDoc()
        {
            // Advance all sub iterators past current doc
            while (true)
            {
                if (queue.Count() == 0)
                {
                    doc = NO_MORE_DOCS;
                    break;
                }

                int newDoc = queue.Top().DocID();
                if (newDoc != doc)
                {
                    if (!(newDoc > doc))
                        Debug.Fail("doc=" + doc + " newDoc=" + newDoc);
                    doc = newDoc;
                    break;
                }

                if (queue.Top().NextDoc() == NO_MORE_DOCS)
                {
                    queue.Pop();
                }
                else
                {
                    queue.UpdateTop();
                }
            }

            return doc;
        }

        public int DocID()
        {
            return doc;
        }

        internal long LongValue()
        {
            return queue.Top().LongValue();
        }

        internal BytesRef BinaryValue()
        {
            return queue.Top().BinaryValue();
        }

        public long DelGen()
        {
            throw new NotSupportedException();
        }

        internal bool HasValue()
        {
            return queue.Top().HasValue();
        }

        private readonly PriorityQueue<IEnumerator> queue;
        public AnonymousIEnumerator(PriorityQueue<IEnumerator> queue)
        {
            this.queue = queue;
        }
    }

    internal readonly string field;
    internal readonly DocValuesType type;
    internal readonly long delGen;
    private readonly int bitsPerValue;
    private bool finished;
    protected readonly int maxDoc;
    protected PagedMutable docs;
    protected int size;
    protected DocValuesFieldUpdates(int maxDoc, long delGen, string field, DocValuesType type)
    {
        this.maxDoc = maxDoc;
        this.delGen = delGen;
        this.field = field;
        if (type == null)
        {
            throw new NullReferenceException("DocValuesType must not be null");
        }

        this.type = type;
        bitsPerValue = PackedInts.BitsRequired(maxDoc - 1) + SHIFT;
        docs = new PagedMutable(1, PAGE_SIZE, bitsPerValue, PackedInts.DEFAULT);
    }

    internal bool GetFinished()
    {
        return finished;
    }

    internal abstract void Add(int doc, long value);
    internal abstract void Add(int doc, BytesRef value);
    /// <summary>
    /// Adds the value for the given docID. This method prevents conditional calls to {@link
    /// Iterator#longValue()} or {@link Iterator#binaryValue()} since the implementation knows if it's
    /// a long value iterator or binary value
    /// </summary>
    internal abstract void Add(int docId, IEnumerator iterator);
    /// <summary>
    /// Returns an {@link Iterator} over the updated documents and their values.
    /// </summary>
     // TODO: also use this for merging, instead of having to write through to disk first
    internal abstract IEnumerator GetEnumerator();
    /// <summary>
    /// Freezes internal data structures and sorts updates by docID for efficient iteration.
    /// </summary>
    internal void Finish()
    {
        lock (this)
        {
            if (finished)
            {
                throw new InvalidOperationException("already finished");
            }

            finished = true;
            // shrink wrap
            if (size < docs.Count())
            {
                Resize(size);
            }

            if (size > 0)
            {
                // We need a stable sort but InPlaceMergeSorter performs lots of swaps
                // which hurts performance due to all the packed ints we are using.
                // Another option would be TimSorter, but it needs additional API (copy to
                // temp storage, compare with item in temp storage, etc.) so we instead
                // use quicksort and record ords of each update to guarantee stability.
                PackedInts.Mutable ords = PackedInts.GetMutable(size, PackedInts.BitsRequired(size - 1), PackedInts.DEFAULT);
                for (int i = 0; i < size; ++i)
                {
                    ords[i] = i;
                }

                new AnonymousIntroSorter(this, ords).Sort(0, size);
            }
        }
    }

    private sealed class AnonymousIntroSorter : IntroSorter
    {
        protected void Swap(int i, int j)
        {
            long tmpOrd = ords[i];
            ords[i] = ords[j];
            ords[j] = tmpOrd;
            this.Swap(i, j);
        }

        protected override int Compare(int i, int j)
        {
            // increasing docID order:
            // NOTE: we can have ties here, when the same docID was updated in the same segment, in
            // which case we rely on sort being
            // stable and preserving original order so the last update to that docID wins
            int cmp = Long.Compare(this.pclass.docs[i] >>> 1, this.pclass.docs[j] >>> 1);
            if (cmp == 0)
            {
                cmp = (int)((ords[i] - ords[j]));
            }

            return cmp;
        }

        internal long pivotDoc;
        internal int pivotOrd;
        protected override void SetPivot(int i)
        {
            pivotDoc = this.pclass.docs[i] >>> 1;
            pivotOrd = (int)(ords[i]);
        }

        protected override int ComparePivot(int j)
        {
            int cmp = Long.Compare(pivotDoc, this.pclass.docs[j] >>> 1);
            if (cmp == 0)
            {
                cmp = pivotOrd - (int)(ords[j]);
            }

            return cmp;
        }

        private readonly DocValuesFieldUpdates pclass;
        private readonly // We need a stable sort but InPlaceMergeSorter performs lots of swaps
        // which hurts performance due to all the packed ints we are using.
        // Another option would be TimSorter, but it needs additional API (copy to
        // temp storage, compare with item in temp storage, etc.) so we instead
        // use quicksort and record ords of each update to guarantee stability.
        PackedInts.Mutable ords;
        public AnonymousIntroSorter(DocValuesFieldUpdates pclass, // We need a stable sort but InPlaceMergeSorter performs lots of swaps
        // which hurts performance due to all the packed ints we are using.
        // Another option would be TimSorter, but it needs additional API (copy to
        // temp storage, compare with item in temp storage, etc.) so we instead
        // use quicksort and record ords of each update to guarantee stability.
        PackedInts.Mutable ords)
        {
            this.pclass = pclass;
            this.ords = ords;
        }
    }

    /// <summary>
    /// Returns true if this instance contains any updates.
    /// </summary>
    internal virtual bool Any()
    {
        lock (this)
        {
            return size > 0;
        }
    }

    internal int Size()
    {
        lock (this)
        {
            return size;
        }
    }

    /// <summary>
    /// Adds an update that resets the documents value.
    /// </summary>
    /// <param name = "doc">the doc to update</param>
    internal virtual void Reset(int doc)
    {
        lock (this)
        {
            AddInternal(doc, HAS_NO_VALUE_MASK);
        }
    }

    internal int Add(int doc)
    {
        lock (this)
        {
            return AddInternal(doc, HAS_VALUE_MASK);
        }
    }

    private int AddInternal(int doc, long hasValueMask)
    {
        lock (this)
        {
            if (finished)
            {
                throw new InvalidOperationException("already finished");
            }

            if (!(doc < maxDoc))
                Debug.Fail("doc<maxDoc");
            // TODO: if the Sorter interface changes to take long indexes, we can remove that limitation
            if (size == int.MaxValue)
            {
                throw new InvalidOperationException("cannot support more than int.MaxValue doc/value entries");
            }

            // grow the structures to have room for more elements
            if (docs.Count() == size)
            {
                Grow(size + 1);
            }

            docs[size] = (((long)(doc)) << SHIFT) | hasValueMask;
            ++size;
            return size - 1;
        }
    }

    protected virtual void Swap(int i, int j)
    {
        long tmpDoc = docs[j];
        docs[j] = docs[i];
        docs[i] = tmpDoc;
    }

    protected virtual void Grow(int size)
    {
        docs = docs.Grow(size);
    }

    protected virtual void Resize(int size)
    {
        docs = docs.Resize(size);
    }

    protected void EnsureFinished()
    {
        if (finished == false)
        {
            throw new InvalidOperationException("call finish first");
        }
    }

    public virtual long RamBytesUsed()
    {
        return docs.RamBytesUsed() + RamUsageEstimator.NUM_BYTES_OBJECT_HEADER + 2 * sizeof(int) + 2 + sizeof(long) + RamUsageEstimator.NUM_BYTES_OBJECT_REF;
    }

    // TODO: can't this just be NumericDocValues now?  avoid boxing the long value...
    protected abstract class AbstractIterator : DocValuesFieldUpdates.Iterator
    {
        private readonly int size;
        private readonly PagedMutable docs;
        // long so we don't overflow if size == int.MaxValue
        private long idx = 0;
        private int doc = -1;
        private readonly long delGen;
        private bool hasValue;
        internal AbstractIterator(int size, PagedMutable docs, long delGen)
        {
            this.size = size;
            this.docs = docs;
            this.delGen = delGen;
        }

        public override int NextDoc()
        {
            if (idx >= size)
            {
                return doc = DocIdSetIterator.NO_MORE_DOCS;
            }

            long longDoc = docs[idx];
            ++idx;
            for (; idx < size; idx++)
            {
                // scan forward to last update to this doc
                long nextLongDoc = docs[idx];
                if ((longDoc >>> 1) != (nextLongDoc >>> 1))
                {
                    break;
                }

                longDoc = nextLongDoc;
            }

            hasValue = (longDoc & HAS_VALUE_MASK) > 0;
            if (hasValue)
            {
                Set(idx - 1);
            }

            doc = (int)((longDoc >> SHIFT));
            return doc;
        }

        /// <summary>
        /// Called when the iterator moved to the next document
        /// </summary>
        /// <param name = "idx">the internal index to set the value to</param>
        protected abstract void Set(long idx);
        public override int DocID()
        {
            return doc;
        }

        internal override long DelGen()
        {
            return delGen;
        }

        internal override bool HasValue()
        {
            return hasValue;
        }
    }

    internal abstract class SingleValueDocValuesFieldUpdates : DocValuesFieldUpdates
    {
        private readonly Org.Apache.Lucene.Util.BitSet bitSet;
        private Org.Apache.Lucene.Util.BitSet hasNoValue;
        private bool hasAtLeastOneValue;
        protected SingleValueDocValuesFieldUpdates(int maxDoc, long delGen, string field, DocValuesType type) : base(maxDoc, delGen, field, type)
        {
            this.bitSet = new SparseFixedBitSet(maxDoc);
        }

        internal override void Add(int doc, long value)
        {
            if (!(LongValue() == value))
                Debug.Fail("LongValue()==value");
            bitSet.Set(doc);
            this.hasAtLeastOneValue = true;
            if (hasNoValue != null)
            {
                hasNoValue.Clear(doc);
            }
        }

        internal override void Add(int doc, BytesRef value)
        {
            if (!(BinaryValue().Equals(value)))
                Debug.Fail("BinaryValue().Equals(value)");
            bitSet.Set(doc);
            this.hasAtLeastOneValue = true;
            if (hasNoValue != null)
            {
                hasNoValue.Clear(doc);
            }
        }

        internal override void Reset(int doc)
        {
            lock (this)
            {
                bitSet.Set(doc);
                this.hasAtLeastOneValue = true;
                if (hasNoValue == null)
                {
                    hasNoValue = new SparseFixedBitSet(maxDoc);
                }

                hasNoValue.Set(doc);
            }
        }

        internal override void Add(int docId, IEnumerator iterator)
        {
            throw new NotSupportedException();
        }

        protected abstract BytesRef BinaryValue();
        protected abstract long LongValue();
        internal override bool Any()
        {
            lock (this)
            {
                return base.Any() || hasAtLeastOneValue;
            }
        }

        public override long RamBytesUsed()
        {
            return base.RamBytesUsed() + bitSet.RamBytesUsed() + (hasNoValue == null ? 0 : hasNoValue.RamBytesUsed());
        }

        internal override IEnumerator GetEnumerator()
        {
            BitSetIterator iterator = new BitSetIterator(bitSet, maxDoc);
            return new AnonymousIEnumerator1(this, iterator);
        }

        private sealed class AnonymousIEnumerator1 : DocValuesFieldUpdates.Iterator
        {
            public override int DocID()
            {
                return iterator.DocID();
            }

            public override int NextDoc()
            {
                return iterator.NextDoc();
            }

            internal override long LongValue()
            {
                return this.LongValue();
            }

            internal override BytesRef BinaryValue()
            {
                return this.BinaryValue();
            }

            internal override long DelGen()
            {
                return this.pclass.pclass.delGen;
            }

            internal override bool HasValue()
            {
                if (this.pclass.hasNoValue != null)
                {
                    return this.pclass.hasNoValue[DocID()] == false;
                }

                return true;
            }

            private readonly SingleValueDocValuesFieldUpdates pclass;
            private readonly BitSetIterator iterator;
            public AnonymousIEnumerator1(SingleValueDocValuesFieldUpdates pclass, BitSetIterator iterator)
            {
                this.pclass = pclass;
                this.iterator = iterator;
            }
        }

        private readonly DocValuesFieldUpdates pclass;
    }
}
