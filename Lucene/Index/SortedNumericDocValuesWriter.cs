using static Lucene.Search.DocIdSetIterator;
using Lucene.Codecs;
using Lucene.Document.Column;
using static Lucene.Index.NumericDocValuesWriter;
using Lucene.Search;
using Lucene.Util;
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
internal class SortedNumericDocValuesWriter : DocValuesWriter<SortedNumericDocValues>
{
    // stream of all values
    private readonly PackedLongValues.Builder pending;
    // count of values per doc
    private PackedLongValues.Builder pendingCounts;
    private readonly DocsWithFieldSet docsWithField;
    private readonly Counter iwBytesUsed;
    // this only tracks differences in 'pending' and 'pendingCounts'
    private long bytesUsed;
    private readonly FieldInfo fieldInfo;
    private int currentDoc = -1;
    private long[] currentValues = new long[8];
    private int currentUpto = 0;
    private PackedLongValues finalValues;
    private PackedLongValues finalValuesCount;
    internal SortedNumericDocValuesWriter(FieldInfo fieldInfo, Counter iwBytesUsed)
    {
        this.fieldInfo = fieldInfo;
        this.iwBytesUsed = iwBytesUsed;
        pending = PackedLongValues.DeltaPackedBuilder(PackedInts.COMPACT);
        docsWithField = new DocsWithFieldSet();
        bytesUsed = pending.RamBytesUsed() + docsWithField.RamBytesUsed() + RamUsageEstimator.SizeOf(currentValues);
        iwBytesUsed.AddAndGet(bytesUsed);
    }

    public virtual void AddValue(int docID, long value)
    {
        if (Asserts.Enabled && !(docID >= currentDoc))
            throw new InvalidOperationException("docID>=currentDoc");
        if (docID != currentDoc)
        {
            FinishCurrentDoc();
            currentDoc = docID;
        }

        AddOneValue(value);
        UpdateBytesUsed();
    }

    internal virtual void AddDenseValues(int firstDocID, LongValuesCursor cursor)
    {
        int numValues = cursor.Size();
        if (numValues == 0)
        {
            return;
        }

        if (Asserts.Enabled && !(firstDocID > currentDoc))
            throw new InvalidOperationException("firstDocID>currentDoc");
        FinishCurrentDoc();
        // Write values directly to pending — each value is one doc, single-valued.
        // No currentValues[] buffering, no sorting needed.
        pending.Add(cursor);
        // If pendingCounts is active (some earlier doc was multi-valued),
        // record count=1 for each dense doc.
        if (pendingCounts != null)
        {
            for (int i = 0; i < numValues; i++)
            {
                pendingCounts.Add(1);
            }
        }

        int endDocID = firstDocID + numValues;
        // Bulk-add consecutive doc-ids
        docsWithField.AddRange(firstDocID, endDocID);
        // Set currentDoc to last written doc so ordering is maintained.
        // currentUpto stays 0 — nothing buffered.
        currentDoc = endDocID - 1;
        UpdateBytesUsed();
    }

    // finalize currentDoc: this sorts the values in the current doc
    private void FinishCurrentDoc()
    {
        if (currentDoc == -1)
        {
            return;
        }

        if (currentUpto == 0)
        {
            // doc already committed directly (e.g., via addDenseValues)
            return;
        }

        if (currentUpto > 1)
        {
            DummyArrays.Sort(currentValues, 0, currentUpto);
        }

        for (int i = 0; i < currentUpto; i++)
        {
            pending.Add(currentValues[i]);
        }

        // record the number of values for this doc
        if (pendingCounts != null)
        {
            pendingCounts.Add(currentUpto);
        }
        else if (currentUpto != 1)
        {
            pendingCounts = PackedLongValues.DeltaPackedBuilder(PackedInts.COMPACT);
            for (int i = 0; i < docsWithField.Cardinality(); ++i)
            {
                pendingCounts.Add(1);
            }

            pendingCounts.Add(currentUpto);
        }

        currentUpto = 0;
        docsWithField.Add(currentDoc);
    }

    private void AddOneValue(long value)
    {
        if (currentUpto == currentValues.Length)
        {
            currentValues = ArrayUtil.Grow(currentValues, currentValues.Length + 1);
        }

        currentValues[currentUpto] = value;
        currentUpto++;
    }

    private void UpdateBytesUsed()
    {
        long newBytesUsed = pending.RamBytesUsed() + (pendingCounts == null ? 0 : pendingCounts.RamBytesUsed()) + docsWithField.RamBytesUsed() + RamUsageEstimator.SizeOf(currentValues);
        iwBytesUsed.AddAndGet(newBytesUsed - bytesUsed);
        bytesUsed = newBytesUsed;
    }

    public virtual SortedNumericDocValues GetDocValues()
    {
        if (finalValues == null)
        {
            if (Asserts.Enabled && !(finalValuesCount == null))
                throw new InvalidOperationException("finalValuesCount==null");
            FinishCurrentDoc();
            finalValues = pending.Build();
            finalValuesCount = pendingCounts == null ? null : pendingCounts.Build();
        }

        return GetValues(finalValues, finalValuesCount, docsWithField);
    }

    internal sealed class LongValues
    {
        internal readonly long[] offsets;
        internal readonly PackedLongValues values;
        internal LongValues(int maxDoc, Lucene.Index.Sorter.DocMap sortMap, SortedNumericDocValues oldValues, float acceptableOverheadRatio)
        {
            offsets = new long[maxDoc];
            PackedLongValues.Builder valuesBuilder = PackedLongValues.PackedBuilder(acceptableOverheadRatio);
            int docID;
            // 0 means the doc has no values
            long offsetIndex = 1;
            while ((docID = oldValues.NextDoc()) != NO_MORE_DOCS)
            {
                int newDocID = sortMap.OldToNew(docID);
                int numValues = oldValues.DocValueCount();
                valuesBuilder.Add(numValues);
                offsets[newDocID] = offsetIndex++;
                for (int i = 0; i < numValues; i++)
                {
                    valuesBuilder.Add(oldValues.NextValue());
                    offsetIndex++;
                }
            }

            values = valuesBuilder.Build();
        }
    }

    private SortedNumericDocValues GetValues(PackedLongValues values, PackedLongValues valueCounts, DocsWithFieldSet docsWithField)
    {
        if (valueCounts == null)
        {
            return DocValues.Singleton(new BufferedNumericDocValues(values, docsWithField.GetEnumerator()));
        }
        else
        {
            return new BufferedSortedNumericDocValues(values, valueCounts, docsWithField.GetEnumerator());
        }
    }

    public virtual void Flush(SegmentWriteState state, Lucene.Index.Sorter.DocMap sortMap, DocValuesConsumer dvConsumer)
    {
        PackedLongValues values;
        PackedLongValues valueCounts;
        if (finalValues == null)
        {
            FinishCurrentDoc();
            values = pending.Build();
            valueCounts = pendingCounts == null ? null : pendingCounts.Build();
        }
        else
        {
            values = finalValues;
            valueCounts = finalValuesCount;
        }

        if (valueCounts == null)
        {
            DocValuesProducer singleValueProducer = NumericDocValuesWriter.GetDocValuesProducer(fieldInfo, values, docsWithField, sortMap);
            dvConsumer.AddSortedNumericField(fieldInfo, new AnonymousEmptyDocValuesProducer(singleValueProducer));
            return;
        }

        LongValues sorted;
        if (sortMap != null)
        {
            sorted = new LongValues(state.segmentInfo.MaxDoc(), sortMap, GetValues(values, valueCounts, docsWithField), PackedInts.FASTEST);
        }
        else
        {
            sorted = null;
        }

        dvConsumer.AddSortedNumericField(fieldInfo, new AnonymousEmptyDocValuesProducer1(this, values, valueCounts, sorted));
    }

    private sealed class AnonymousEmptyDocValuesProducer : EmptyDocValuesProducer
    {
        private DocValuesProducer singleValueProducer;

        public AnonymousEmptyDocValuesProducer(DocValuesProducer singleValueProducer)
        {
            this.singleValueProducer = singleValueProducer;
        }

        public override SortedNumericDocValues GetSortedNumeric(FieldInfo fieldInfo)
        {
            return DocValues.Singleton(singleValueProducer.GetNumeric(fieldInfo));
        }
    }

    private sealed class AnonymousEmptyDocValuesProducer1 : EmptyDocValuesProducer
    {
        private SortedNumericDocValuesWriter pclass;
        private PackedLongValues values;
        private PackedLongValues valueCounts;
        private LongValues? sorted;

        public AnonymousEmptyDocValuesProducer1(SortedNumericDocValuesWriter pclass, PackedLongValues values, PackedLongValues valueCounts, LongValues? sorted)
        {
            this.pclass = pclass;
            this.values = values;
            this.valueCounts = valueCounts;
            this.sorted = sorted;
        }

        public override SortedNumericDocValues GetSortedNumeric(FieldInfo fieldInfoIn)
        {
            if (fieldInfoIn != this.pclass.fieldInfo)
            {
                throw new ArgumentException("wrong fieldInfo");
            }

            SortedNumericDocValues buf = this.pclass.GetValues(values, valueCounts, this.pclass.docsWithField);
            if (sorted == null)
            {
                return buf;
            }
            else
            {
                return new SortingSortedNumericDocValues(buf, sorted);
            }
        }
    }

    private class BufferedSortedNumericDocValues : SortedNumericDocValues
    {
        internal readonly PackedLongValues.Iterator valuesIter;
        internal readonly PackedLongValues.Iterator valueCountsIter;
        internal readonly DocIdSetIterator docsWithField;
        private int valueCount;
        private int valueUpto;
        internal BufferedSortedNumericDocValues(PackedLongValues values, PackedLongValues valueCounts, DocIdSetIterator docsWithField)
        {
            valuesIter = values.GetEnumerator();
            valueCountsIter = valueCounts.GetEnumerator();
            this.docsWithField = docsWithField;
        }

        public override int DocID()
        {
            return docsWithField.DocID();
        }

        public override int NextDoc()
        {
            for (int i = valueUpto; i < valueCount; ++i)
            {
                valuesIter.Next();
            }

            int docID = docsWithField.NextDoc();
            if (docID != NO_MORE_DOCS)
            {
                valueCount = checked((int)valueCountsIter.Next());
                valueUpto = 0;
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

        public override int DocValueCount()
        {
            return valueCount;
        }

        public override long NextValue()
        {
            valueUpto++;
            return valuesIter.Next();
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
    }

    internal class SortingSortedNumericDocValues : SortedNumericDocValues
    {
        private readonly SortedNumericDocValues @in;
        private readonly LongValues values;
        private int docID = -1;
        private long upto;
        private int numValues = -1;
        internal SortingSortedNumericDocValues(SortedNumericDocValues @in, LongValues values)
        {
            this.@in = @in;
            this.values = values;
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
                if (docID >= values.offsets.Length)
                {
                    return docID = NO_MORE_DOCS;
                }
            }
            while (values.offsets[docID] <= 0);
            upto = values.offsets[docID];
            numValues = checked((int)values.values[upto - 1]);
            return docID;
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException("use nextDoc instead");
        }

        public override bool AdvanceExact(int target)
        {
            docID = target;
            upto = values.offsets[docID];
            if (values.offsets[docID] > 0)
            {
                numValues = checked((int)values.values[upto - 1]);
                return true;
            }

            return false;
        }

        public override long NextValue()
        {
            return values.values[upto++];
        }

        public override long Cost()
        {
            return @in.Cost();
        }

        public override int DocValueCount()
        {
            return numValues;
        }
    }
}
