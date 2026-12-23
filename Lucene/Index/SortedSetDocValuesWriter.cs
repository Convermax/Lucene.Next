using static Lucene.Search.DocIdSetIterator;
using static Lucene.Util.ByteBlockPool;
using Lucene.Codecs;
using Lucene.Document.Column;
using static Lucene.Index.SortedDocValuesWriter;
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
internal class SortedSetDocValuesWriter : DocValuesWriter<SortedSetDocValues>
{
    internal readonly BytesRefHash hash;
    // stream of all termIDs
    private readonly PackedLongValues.Builder pending;
    // termIDs per doc
    private PackedLongValues.Builder pendingCounts;
    private readonly DocsWithFieldSet docsWithField;
    private readonly Counter iwBytesUsed;
    // this only tracks differences in 'pending' and 'pendingCounts'
    private long bytesUsed;
    private readonly FieldInfo fieldInfo;
    private int currentDoc = -1;
    private int[] currentValues = new int[8];
    private int currentUpto;
    private int maxCount;
    private readonly SharedIndexingScratch scratch;
    private PackedLongValues finalOrds;
    private PackedLongValues finalOrdCounts;
    private int[] finalSortedValues;
    private int[] finalOrdMap;
    internal SortedSetDocValuesWriter(FieldInfo fieldInfo, Counter iwBytesUsed, ByteBlockPool pool, SharedIndexingScratch scratch)
    {
        this.fieldInfo = fieldInfo;
        this.iwBytesUsed = iwBytesUsed;
        this.scratch = scratch;
        hash = new BytesRefHash(pool, BytesRefHash.DEFAULT_CAPACITY, new Lucene.Util.BytesRefHash.DirectBytesStartArray(BytesRefHash.DEFAULT_CAPACITY, iwBytesUsed));
        pending = PackedLongValues.PackedBuilder(PackedInts.COMPACT);
        docsWithField = new DocsWithFieldSet();
        bytesUsed = pending.RamBytesUsed() + docsWithField.RamBytesUsed() + RamUsageEstimator.SizeOf(currentValues);
        iwBytesUsed.AddAndGet(bytesUsed);
    }

    public virtual void AddValue(int docID, BytesRef value)
    {
        if (Asserts.Enabled && !(docID >= currentDoc))
            throw new InvalidOperationException("docID>=currentDoc");
        if (value == null)
        {
            throw new ArgumentException("field \"" + fieldInfo.name + "\": null value not allowed");
        }

        if (value.length > (BYTE_BLOCK_SIZE - 2))
        {
            throw new ArgumentException("DocValuesField \"" + fieldInfo.name + "\" is too large, must be <= " + (BYTE_BLOCK_SIZE - 2));
        }

        if (docID != currentDoc)
        {
            FinishCurrentDoc();
            currentDoc = docID;
        }

        AddOneValue(value);
        UpdateBytesUsed();
    }

    /// <summary>
    /// Bulk-adds dictionary-encoded values from a tuple cursor. Each {@code (docID, ordinal)} pair is
    /// translated to the writer's internal hash term ID on first sight per distinct ordinal;
    /// subsequent docs that use the same ordinal pay only an array lookup.
    /// 
    /// <p>All ordinals must be in {@code [0, dictionary.length)}. Doc-ids from the cursor are
    /// batch-local and are offset by {@code baseDocID} to produce segment-level ids.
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
            if (Asserts.Enabled && !(docID >= currentDoc))
                throw new InvalidOperationException("docID>=currentDoc");
            if (docID != currentDoc)
            {
                FinishCurrentDoc();
                currentDoc = docID;
            }

            int ord = cursor.OrdValue();
            if (ord < 0 || ord >= dictionary.Count)
            {
                throw new ArgumentException("DocValuesField \"" + fieldInfo.name + "\": ordinal " + ord + " is out of range [0, " + dictionary.Count + ")");
            }

            int hashID = ordToHash[ord];
            if (hashID < 0)
            {
                hashID = hash.Add(dictionary[ord]);
                if (hashID < 0)
                {
                    hashID = -hashID - 1;
                }
                else
                {
                    iwBytesUsed.AddAndGet(2 * sizeof(int));
                }

                ordToHash[ord] = hashID;
            }

            if (currentUpto == currentValues.Length)
            {
                currentValues = ArrayUtil.Grow(currentValues, currentValues.Length + 1);
                iwBytesUsed.AddAndGet((currentValues.Length - currentUpto) * (long)(sizeof(int)));
            }

            currentValues[currentUpto] = hashID;
            currentUpto++;
        }

        UpdateBytesUsed();
    }

    // finalize currentDoc: this deduplicates the current term ids
    private void FinishCurrentDoc()
    {
        if (currentDoc == -1)
        {
            return;
        }

        if (currentUpto > 1)
        {
            DummyArrays.Sort(currentValues, 0, currentUpto);
        }

        int lastValue = -1;
        int count = 0;
        for (int i = 0; i < currentUpto; i++)
        {
            int termID = currentValues[i];
            // if it's not a duplicate
            if (termID != lastValue)
            {
                // record the term id
                pending.Add(termID);
                count++;
            }

            lastValue = termID;
        }

        // record the number of unique term ids for this doc
        if (pendingCounts != null)
        {
            pendingCounts.Add(count);
        }
        else if (count != 1)
        {
            pendingCounts = PackedLongValues.DeltaPackedBuilder(PackedInts.COMPACT);
            for (int i = 0; i < docsWithField.Cardinality(); ++i)
            {
                pendingCounts.Add(1);
            }

            pendingCounts.Add(count);
        }

        maxCount = Math.Max(maxCount, count);
        currentUpto = 0;
        docsWithField.Add(currentDoc);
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

        if (currentUpto == currentValues.Length)
        {
            currentValues = ArrayUtil.Grow(currentValues, currentValues.Length + 1);
            iwBytesUsed.AddAndGet((currentValues.Length - currentUpto) * (long)(sizeof(int)));
        }

        currentValues[currentUpto] = termID;
        currentUpto++;
    }

    private void UpdateBytesUsed()
    {
        long newBytesUsed = pending.RamBytesUsed() + (pendingCounts == null ? 0 : pendingCounts.RamBytesUsed()) + docsWithField.RamBytesUsed() + RamUsageEstimator.SizeOf(currentValues);
        iwBytesUsed.AddAndGet(newBytesUsed - bytesUsed);
        bytesUsed = newBytesUsed;
    }

    private void Finish()
    {
        if (finalOrds == null)
        {
            if (Asserts.Enabled && !(finalOrdCounts == null && finalSortedValues == null && finalOrdMap == null))
                throw new InvalidOperationException("finalOrdCounts==null&&finalSortedValues==null&&finalOrdMap==null");
            FinishCurrentDoc();
            int valueCount = hash.Size();
            finalOrds = pending.Build();
            finalOrdCounts = pendingCounts == null ? null : pendingCounts.Build();
            finalSortedValues = hash.Sort();
            finalOrdMap = new int[valueCount];
            for (int ord = 0; ord < finalOrdMap.Length; ord++)
            {
                finalOrdMap[finalSortedValues[ord]] = ord;
            }
        }
    }

    public virtual SortedSetDocValues GetDocValues()
    {
        Finish();
        return GetValues(finalSortedValues, finalOrdMap, hash, finalOrds, finalOrdCounts, maxCount, docsWithField);
    }

    private SortedSetDocValues GetValues(int[] sortedValues, int[] ordMap, BytesRefHash hash, PackedLongValues ords, PackedLongValues ordCounts, int maxCount, DocsWithFieldSet docsWithField)
    {
        if (ordCounts == null)
        {
            return DocValues.Singleton(new BufferedSortedDocValues(hash, ords, sortedValues, ordMap, docsWithField.GetEnumerator()));
        }
        else
        {
            return new BufferedSortedSetDocValues(sortedValues, ordMap, hash, ords, ordCounts, maxCount, docsWithField.GetEnumerator());
        }
    }

    public virtual void Flush(SegmentWriteState state, Lucene.Index.Sorter.DocMap sortMap, DocValuesConsumer dvConsumer)
    {
        Finish();
        PackedLongValues ords = finalOrds;
        PackedLongValues ordCounts = finalOrdCounts;
        int[] sortedValues = finalSortedValues;
        int[] ordMap = finalOrdMap;
        if (ordCounts == null)
        {
            DocValuesProducer singleValueProducer = SortedDocValuesWriter.GetDocValuesProducer(fieldInfo, hash, ords, sortedValues, ordMap, docsWithField, sortMap);
            dvConsumer.AddSortedSetField(fieldInfo, new AnonymousEmptyDocValuesProducer(singleValueProducer));
            return;
        }

        DocOrds docOrds;
        if (sortMap != null)
        {
            docOrds = new DocOrds(state.segmentInfo.MaxDoc(), sortMap, GetValues(sortedValues, ordMap, hash, ords, ordCounts, maxCount, docsWithField), PackedInts.FASTEST, PackedInts.BitsRequired(maxCount));
        }
        else
        {
            docOrds = null;
        }

        dvConsumer.AddSortedSetField(fieldInfo, new AnonymousEmptyDocValuesProducer1(this, ords, ordCounts, ordMap, sortedValues, docOrds));
    }

    private sealed class AnonymousEmptyDocValuesProducer : EmptyDocValuesProducer
    {
        private DocValuesProducer singleValueProducer;

        public AnonymousEmptyDocValuesProducer(DocValuesProducer singleValueProducer)
        {
            this.singleValueProducer = singleValueProducer;
        }

        public override SortedSetDocValues GetSortedSet(FieldInfo fieldInfo)
        {
            return DocValues.Singleton(singleValueProducer.GetSorted(fieldInfo));
        }
    }

    private sealed class AnonymousEmptyDocValuesProducer1 : EmptyDocValuesProducer
    {
        private SortedSetDocValuesWriter pclass;
        private PackedLongValues ords;
        private PackedLongValues ordCounts;
        private int[] ordMap;
        private int[] sortedValues;
        private DocOrds? docOrds;

        public AnonymousEmptyDocValuesProducer1(SortedSetDocValuesWriter pclass, PackedLongValues ords, PackedLongValues ordCounts, int[] ordMap, int[] sortedValues, DocOrds? docOrds)
        {
            this.pclass = pclass;
            this.ords = ords;
            this.ordCounts = ordCounts;
            this.ordMap = ordMap;
            this.sortedValues = sortedValues;
            this.docOrds = docOrds;
        }

        public override SortedSetDocValues GetSortedSet(FieldInfo fieldInfoIn)
        {
            if (fieldInfoIn != this.pclass.fieldInfo)
            {
                throw new ArgumentException("wrong fieldInfo");
            }

            SortedSetDocValues buf = this.pclass.GetValues(sortedValues, ordMap, this.pclass.hash, ords, ordCounts, this.pclass.maxCount, this.pclass.docsWithField);
            if (docOrds == null)
            {
                return buf;
            }
            else
            {
                return new SortingSortedSetDocValues(buf, docOrds);
            }
        }
    }

    private class BufferedSortedSetDocValues : SortedSetDocValues
    {
        internal readonly int[] sortedValues;
        internal readonly int[] ordMap;
        internal readonly BytesRefHash hash;
        internal readonly BytesRef scratch = new BytesRef();
        internal readonly PackedLongValues.Iterator ordsIter;
        internal readonly PackedLongValues.Iterator ordCountsIter;
        internal readonly DocIdSetIterator docsWithField;
        internal readonly int[] currentDoc;
        private int ordCount;
        private int ordUpto;
        internal BufferedSortedSetDocValues(int[] sortedValues, int[] ordMap, BytesRefHash hash, PackedLongValues ords, PackedLongValues ordCounts, int maxCount, DocIdSetIterator docsWithField)
        {
            this.currentDoc = new int[maxCount];
            this.sortedValues = sortedValues;
            this.ordMap = ordMap;
            this.hash = hash;
            this.ordsIter = ords.GetEnumerator();
            this.ordCountsIter = ordCounts.GetEnumerator();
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
                ordCount = (int)(ordCountsIter.Next());
                if (Asserts.Enabled && !(ordCount > 0))
                    throw new InvalidOperationException("ordCount>0");
                for (int i = 0; i < ordCount; i++)
                {
                    currentDoc[i] = ordMap[checked((int)ordsIter.Next())];
                }

                DummyArrays.Sort(currentDoc, 0, ordCount);
                ordUpto = 0;
            }

            return docID;
        }

        public override long NextOrd()
        {
            return currentDoc[ordUpto++];
        }

        public override int DocValueCount()
        {
            return ordCount;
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

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override bool AdvanceExact(int target)
        {
            throw new NotSupportedException();
        }

        public override long GetValueCount()
        {
            return ordMap.Length;
        }

        public override BytesRef LookupOrd(long ord)
        {
            if (Asserts.Enabled && !(ord >= 0 && ord < ordMap.Length))
                throw new InvalidOperationException("ord=" + ord + " is out of bounds 0 .. " + (ordMap.Length - 1));
            hash.Get(sortedValues[checked((int)ord)], scratch);
            return scratch;
        }
    }

    internal class SortingSortedSetDocValues : SortedSetDocValues
    {
        private readonly SortedSetDocValues @in;
        private readonly DocOrds ords;
        private int docID = -1;
        private long ordUpto;
        private int count;
        internal SortingSortedSetDocValues(SortedSetDocValues @in, DocOrds ords)
        {
            this.@in = @in;
            this.ords = ords;
        }

        public override int DocID()
        {
            return docID;
        }

        public override int NextDoc()
        {
            do
            {
                docID++;
                if (docID == ords.offsets.Length)
                {
                    return docID = NO_MORE_DOCS;
                }
            }
            while (ords.offsets[docID] <= 0);
            InitCount();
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
            InitCount();
            return ords.offsets[docID] > 0;
        }

        public override long NextOrd()
        {
            return ords.ords[ordUpto++];
        }

        public override int DocValueCount()
        {
            if (Asserts.Enabled && !(docID >= 0))
                throw new InvalidOperationException("docID>=0");
            return count;
        }

        public override long Cost()
        {
            return @in.Cost();
        }

        public override BytesRef LookupOrd(long ord)
        {
            return @in.LookupOrd(ord);
        }

        public override long GetValueCount()
        {
            return @in.GetValueCount();
        }

        private void InitCount()
        {
            if (Asserts.Enabled && !(docID >= 0))
                throw new InvalidOperationException("docID>=0");
            ordUpto = ords.offsets[docID] - 1;
            count = (int)(ords.docValueCounts[docID]);
        }
    }

    internal sealed class DocOrds
    {
        internal readonly long[] offsets;
        internal readonly PackedLongValues ords;
        internal readonly GrowableWriter docValueCounts;
        public static readonly int START_BITS_PER_VALUE = 2;
        internal DocOrds(int maxDoc, Lucene.Index.Sorter.DocMap sortMap, SortedSetDocValues oldValues, float acceptableOverheadRatio, int bitsPerValue)
        {
            offsets = new long[maxDoc];
            PackedLongValues.Builder builder = PackedLongValues.PackedBuilder(acceptableOverheadRatio);
            docValueCounts = new GrowableWriter(bitsPerValue, maxDoc, acceptableOverheadRatio);
            long ordOffset = 1;
            int docID;
            while ((docID = oldValues.NextDoc()) != NO_MORE_DOCS)
            {
                int newDocID = sortMap.OldToNew(docID);
                long startOffset = ordOffset;
                int docValueCount = oldValues.DocValueCount();
                ordOffset += docValueCount;
                for (int i = 0; i < docValueCount; i++)
                {
                    builder.Add(oldValues.NextOrd());
                }

                docValueCounts[newDocID] = ordOffset - startOffset;
                if (startOffset != ordOffset)
                {
                    // do we have any values?
                    offsets[newDocID] = startOffset;
                }
            }

            ords = builder.Build();
        }
    }
}
