using static Lucene.Search.DocIdSetIterator;
using static Lucene.Util.ByteBlockPool;
using Lucene.Codecs;
using Lucene.Document.Column;
using Lucene.Search;
using Lucene.Util;
using static Lucene.Util.BytesRefHash;
using Lucene.Util.Packed;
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
internal class SortedDocValuesWriter : DocValuesWriter<SortedDocValues>
{
    internal readonly BytesRefHash hash;
    private readonly PackedLongValues.Builder pending;
    private readonly DocsWithFieldSet docsWithField;
    private readonly Counter iwBytesUsed;
    // this currently only tracks differences in 'pending'
    private long bytesUsed;
    private readonly FieldInfo fieldInfo;
    private int lastDocID = -1;
    private readonly SharedIndexingScratch scratch;
    private PackedLongValues finalOrds;
    private int[] finalSortedValues;
    private int[] finalOrdMap;
    public SortedDocValuesWriter(FieldInfo fieldInfo, Counter iwBytesUsed, ByteBlockPool pool, SharedIndexingScratch scratch)
    {
        this.fieldInfo = fieldInfo;
        this.iwBytesUsed = iwBytesUsed;
        this.scratch = scratch;
        hash = new BytesRefHash(pool, BytesRefHash.DEFAULT_CAPACITY, new Lucene.Util.BytesRefHash.DirectBytesStartArray(BytesRefHash.DEFAULT_CAPACITY, iwBytesUsed));
        pending = PackedLongValues.DeltaPackedBuilder(PackedInts.COMPACT);
        docsWithField = new DocsWithFieldSet();
        bytesUsed = pending.RamBytesUsed() + docsWithField.RamBytesUsed();
        iwBytesUsed.AddAndGet(bytesUsed);
    }

    public virtual void AddValue(int docID, BytesRef value)
    {
        if (docID <= lastDocID)
        {
            throw new ArgumentException("DocValuesField \"" + fieldInfo.name + "\" appears more than once in this document (only one value is allowed per field)");
        }

        if (value == null)
        {
            throw new ArgumentException("field \"" + fieldInfo.name + "\": null value not allowed");
        }

        if (value.length > (BYTE_BLOCK_SIZE - 2))
        {
            throw new ArgumentException("DocValuesField \"" + fieldInfo.name + "\" is too large, must be <= " + (BYTE_BLOCK_SIZE - 2));
        }

        AddOneValue(value);
        docsWithField.Add(docID);
        lastDocID = docID;
    }

    private void AddOneValue(BytesRef value)
    {
        int termID = hash.Add(value);
        if (termID < 0)
        {
            termID = -termID - 1;
        }
        else
        {
            // reserve additional space for each unique value:
            // 1. when indexing, when hash is 50% full, rehash() suddenly needs 2*size ints.
            //    TODO: can this same OOM happen in THPF?
            // 2. when flushing, we need 1 int per value (slot in the ordMap).
            iwBytesUsed.AddAndGet(2 * sizeof(int));
        }

        pending.Add(termID);
        UpdateBytesUsed();
    }

    /// <summary>
    /// Bulk-adds dictionary-encoded values from a tuple cursor. Each {@code (docID, ordinal)} pair is
    /// translated to the writer's internal hash term ID on first sight per distinct ordinal;
    /// subsequent docs that use the same ordinal pay only an array lookup. Doc-ids from the cursor are
    /// batch-local and are offset by {@code baseDocID} to produce segment-level ids; they must be
    /// strictly increasing (at most one value per doc).
    /// 
    /// <p>All ordinals must be in {@code [0, dictionary.length)}.
    /// </summary>
    internal virtual void AddOrdinalTuples(int baseDocID, IList<BytesRef> dictionary, OrdinalsTupleCursor cursor)
    {
        int dictSize = dictionary.Count;
        int[] ordToHash = dictSize <= SharedIndexingScratch.INTS_SCRATCH_SIZE ? scratch.IntsScratch() : new int[dictSize];
        DummyArrays.Fill(ordToHash, 0, dictSize, -1);
        int batchDocID;
        while ((batchDocID = cursor.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
        {
            int docID = baseDocID + batchDocID;
            if (docID <= lastDocID)
            {
                throw new ArgumentException("DocValuesField \"" + fieldInfo.name + "\" appears more than once in this document (only one value is allowed per field)");
            }

            int ord = cursor.OrdValue();
            int id = LookupOrTranslate(ord, dictionary, ordToHash);
            pending.Add(id);
            docsWithField.Add(docID);
            lastDocID = docID;
        }

        UpdateBytesUsed();
    }

    /// <summary>
    /// Bulk-adds one dictionary-encoded value per consecutive doc-id starting at {@code firstDocID}.
    /// The cursor provides exactly one ordinal per doc; all ordinals must be in {@code [0,
    /// dictionary.length)}.
    /// 
    /// <p>This path performs one {@code BytesRefHash} lookup per distinct used dictionary entry rather
    /// than one per document.
    /// </summary>
    internal virtual void AddDenseOrdinalValues(int firstDocID, IList<BytesRef> dictionary, OrdinalsCursor cursor)
    {
        int n = cursor.Size();
        if (n == 0)
        {
            return;
        }

        if (Asserts.Enabled && !(firstDocID > lastDocID))
            throw new InvalidOperationException("firstDocID>lastDocID");
        int dictSize = dictionary.Count;
        int[] ordToHash = dictSize <= SharedIndexingScratch.INTS_SCRATCH_SIZE ? scratch.IntsScratch() : new int[dictSize];
        DummyArrays.Fill(ordToHash, 0, dictSize, -1);
        int processed = 0;
        try
        {
            while (processed < n)
            {
                int ord = cursor.NextOrd();
                int id = LookupOrTranslate(ord, dictionary, ordToHash);
                pending.Add(id);
                processed++;
            }
        }
        finally
        {
            if (processed > 0)
            {
                docsWithField.AddRange(firstDocID, firstDocID + processed);
                lastDocID = firstDocID + processed - 1;
            }

            UpdateBytesUsed();
        }
    }

    private int LookupOrTranslate(int ord, IList<BytesRef> dictionary, int[] ordToHash)
    {
        if (ord < 0 || ord >= dictionary.Count)
        {
            throw new ArgumentException("DocValuesField \"" + fieldInfo.name + "\": ordinal " + ord + " is out of range [0, " + dictionary.Count + ")");
        }

        int id = ordToHash[ord];
        if (id < 0)
        {
            id = hash.Add(dictionary[ord]);
            if (id < 0)
            {
                id = -id - 1;
            }
            else
            {
                iwBytesUsed.AddAndGet(2 * sizeof(int));
            }

            ordToHash[ord] = id;
        }

        return id;
    }

    private void UpdateBytesUsed()
    {
        long newBytesUsed = pending.RamBytesUsed() + docsWithField.RamBytesUsed();
        iwBytesUsed.AddAndGet(newBytesUsed - bytesUsed);
        bytesUsed = newBytesUsed;
    }

    private void Finish()
    {
        if (finalSortedValues == null)
        {
            int valueCount = hash.Size();
            UpdateBytesUsed();
            if (Asserts.Enabled && !(finalOrdMap == null && finalOrds == null))
                throw new InvalidOperationException("finalOrdMap==null&&finalOrds==null");
            finalSortedValues = hash.Sort();
            finalOrds = pending.Build();
            finalOrdMap = new int[valueCount];
            for (int ord = 0; ord < valueCount; ord++)
            {
                finalOrdMap[finalSortedValues[ord]] = ord;
            }
        }
    }

    public virtual SortedDocValues GetDocValues()
    {
        Finish();
        return new BufferedSortedDocValues(hash, finalOrds, finalSortedValues, finalOrdMap, docsWithField.GetEnumerator());
    }

    private static int[] SortDocValues(int maxDoc, Lucene.Index.Sorter.DocMap sortMap, SortedDocValues oldValues)
    {
        int[] ords = new int[maxDoc];
        DummyArrays.Fill(ords, -1);
        int docID;
        while ((docID = oldValues.NextDoc()) != NO_MORE_DOCS)
        {
            int newDocID = sortMap.OldToNew(docID);
            ords[newDocID] = oldValues.OrdValue();
        }

        return ords;
    }

    public virtual void Flush(SegmentWriteState state, Lucene.Index.Sorter.DocMap sortMap, DocValuesConsumer dvConsumer)
    {
        Finish();
        dvConsumer.AddSortedField(fieldInfo, GetDocValuesProducer(fieldInfo, hash, finalOrds, finalSortedValues, finalOrdMap, docsWithField, sortMap));
    }

    internal static DocValuesProducer GetDocValuesProducer(FieldInfo writerFieldInfo, BytesRefHash hash, PackedLongValues ords, int[] sortedValues, int[] ordMap, DocsWithFieldSet docsWithField, Lucene.Index.Sorter.DocMap sortMap)
    {
        int[] sorted;
        if (sortMap != null)
        {
            sorted = SortDocValues(sortMap.Size(), sortMap, new BufferedSortedDocValues(hash, ords, sortedValues, ordMap, docsWithField.GetEnumerator()));
        }
        else
        {
            sorted = null;
        }

        return new AnonymousEmptyDocValuesProducer(writerFieldInfo, ords, sortedValues, ordMap, sorted, hash, docsWithField);
    }

    private sealed class AnonymousEmptyDocValuesProducer : EmptyDocValuesProducer
    {
        public override SortedDocValues GetSorted(FieldInfo fieldInfoIn)
        {
            if (fieldInfoIn != writerFieldInfo)
            {
                throw new ArgumentException("wrong fieldInfo");
            }

            SortedDocValues buf = new BufferedSortedDocValues(hash, ords, sortedValues, ordMap, docsWithField.GetEnumerator());
            if (sorted == null)
            {
                return buf;
            }

            return new SortingSortedDocValues(buf, sorted);
        }

        private readonly FieldInfo writerFieldInfo;
        private readonly PackedLongValues ords;
        private readonly int[] sortedValues;
        private readonly int[] ordMap;
        private readonly int[] sorted;
        private readonly BytesRefHash hash;
        private readonly DocsWithFieldSet docsWithField;

        public AnonymousEmptyDocValuesProducer(FieldInfo writerFieldInfo, PackedLongValues ords, int[] sortedValues, int[] ordMap, int[] sorted, BytesRefHash hash, DocsWithFieldSet docsWithField)
        {
            this.writerFieldInfo = writerFieldInfo;
            this.ords = ords;
            this.sortedValues = sortedValues;
            this.ordMap = ordMap;
            this.sorted = sorted;
            this.hash = hash;
            this.docsWithField = docsWithField;
        }
    }

    internal class BufferedSortedDocValues : SortedDocValues
    {
        internal readonly BytesRefHash hash;
        internal readonly BytesRef scratch = new BytesRef();
        internal readonly int[] sortedValues;
        internal readonly int[] ordMap;
        private int ord;
        internal readonly PackedLongValues.Iterator iter;
        internal readonly DocIdSetIterator docsWithField;
        public BufferedSortedDocValues(BytesRefHash hash, PackedLongValues docToOrd, int[] sortedValues, int[] ordMap, DocIdSetIterator docsWithField)
        {
            this.hash = hash;
            this.sortedValues = sortedValues;
            this.iter = docToOrd.GetEnumerator();
            this.ordMap = ordMap;
            this.docsWithField = docsWithField;
        }

        public override int DocID()
        {
            return docsWithField.DocID();
        }

        public override int NextDoc()
        {
            int docID = docsWithField.NextDoc();
            if (docID != NO_MORE_DOCS)
            {
                ord = checked((int)iter.Next());
                ord = ordMap[ord];
            }

            return docID;
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override bool AdvanceExact(int target)
        {
            throw new NotSupportedException();
        }

        public override long Cost()
        {
            return docsWithField.Cost();
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            docsWithField.IntoBitSet(upTo, bitSet, offset);
        }

        public override int DocIDRunEnd()
        {
            return docsWithField.DocIDRunEnd();
        }

        public override int OrdValue()
        {
            return ord;
        }

        public override BytesRef LookupOrd(int ord)
        {
            if (Asserts.Enabled && !(ord >= 0 && ord < sortedValues.Length))
                throw new InvalidOperationException("ord>=0&&ord<sortedValues.length");
            if (Asserts.Enabled && !(sortedValues[ord] >= 0 && sortedValues[ord] < sortedValues.Length))
                throw new InvalidOperationException("sortedValues[ord]>=0&&sortedValues[ord]<sortedValues.length");
            hash.Get(sortedValues[ord], scratch);
            return scratch;
        }

        public override int GetValueCount()
        {
            return hash.Size();
        }
    }

    internal class SortingSortedDocValues : SortedDocValues
    {
        private readonly SortedDocValues @in;
        private readonly int[] ords;
        private int docID = -1;
        internal SortingSortedDocValues(SortedDocValues @in, int[] ords)
        {
            this.@in = @in;
            this.ords = ords;
            if (Asserts.Enabled && !(ords != null))
                throw new InvalidOperationException("ords!=null");
        }

        public override int DocID()
        {
            return docID;
        }

        public override int NextDoc()
        {
            while (true)
            {
                docID++;
                if (docID == ords.Length)
                {
                    docID = NO_MORE_DOCS;
                    break;
                }

                if (ords[docID] != -1)
                {
                    break;
                } // skip missing docs
            }

            return docID;
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException("use nextDoc instead");
        }

        public override bool AdvanceExact(int target)
        {
            // needed in IndexSorter#StringSorter
            docID = target;
            return ords[target] != -1;
        }

        public override int OrdValue()
        {
            return ords[docID];
        }

        public override long Cost()
        {
            return @in.Cost();
        }

        public override BytesRef LookupOrd(int ord)
        {
            return @in.LookupOrd(ord);
        }

        public override int GetValueCount()
        {
            return @in.GetValueCount();
        }
    }
}
