using static Lucene.Search.DocIdSetIterator;
using Lucene.Codecs;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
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

namespace Lucene.Tests.Codecs.Asserting;
public class AssertingDocValuesFormat : DocValuesFormat
{
    private readonly DocValuesFormat @delegate;
    public AssertingDocValuesFormat() : this(TestUtil.GetDefaultDocValuesFormat())
    {
    }

    public AssertingDocValuesFormat(DocValuesFormat @delegate) : base("Asserting")
    {
        this.@delegate = @delegate;
    }

    public override DocValuesConsumer FieldsConsumer(SegmentWriteState state)
    {
        DocValuesConsumer consumer = @delegate.FieldsConsumer(state);
        if (Asserts.Enabled && !(consumer != null))
            throw new InvalidOperationException("consumer!=null");
        return new AssertingDocValuesConsumer(consumer, state.segmentInfo.MaxDoc());
    }

    public override DocValuesProducer FieldsProducer(SegmentReadState state)
    {
        if (Asserts.Enabled && !(state.fieldInfos.HasDocValues()))
            throw new InvalidOperationException("state.fieldInfos.HasDocValues()");
        DocValuesProducer producer = @delegate.FieldsProducer(state);
        if (Asserts.Enabled && !(producer != null))
            throw new InvalidOperationException("producer!=null");
        return new AssertingDocValuesProducer(producer, state.fieldInfos, state.segmentInfo.MaxDoc(), false);
    }

    public override string ToString()
    {
        return "AssertingDocValuesFormat{" + "delegate=" + @delegate + "}";
    }

    internal class AssertingDocValuesConsumer : DocValuesConsumer
    {
        private readonly DocValuesConsumer @in;
        private readonly int maxDoc;
        internal AssertingDocValuesConsumer(DocValuesConsumer @in, int maxDoc)
        {
            this.@in = @in;
            this.maxDoc = maxDoc;
        }

        public override void AddNumericField(FieldInfo field, DocValuesProducer valuesProducer)
        {
            NumericDocValues values = valuesProducer.GetNumeric(field);
            int docID;
            int lastDocID = -1;
            while ((docID = values.NextDoc()) != NO_MORE_DOCS)
            {
                if (Asserts.Enabled && !(docID >= 0 && docID < maxDoc))
                    throw new InvalidOperationException("docID>=0&&docID<maxDoc");
                if (Asserts.Enabled && !(docID > lastDocID))
                    throw new InvalidOperationException("docID>lastDocID");
                lastDocID = docID;
                values.LongValue();
            }

            @in.AddNumericField(field, valuesProducer);
        }

        public override void AddBinaryField(FieldInfo field, DocValuesProducer valuesProducer)
        {
            BinaryDocValues values = valuesProducer.GetBinary(field);
            int docID;
            int lastDocID = -1;
            while ((docID = values.NextDoc()) != NO_MORE_DOCS)
            {
                if (Asserts.Enabled && !(docID >= 0 && docID < maxDoc))
                    throw new InvalidOperationException("docID>=0&&docID<maxDoc");
                if (Asserts.Enabled && !(docID > lastDocID))
                    throw new InvalidOperationException("docID>lastDocID");
                lastDocID = docID;
                BytesRef value = values.BinaryValue();
                if (Asserts.Enabled && !(value.IsValid()))
                    throw new InvalidOperationException("value.IsValid()");
            }

            @in.AddBinaryField(field, valuesProducer);
        }

        public override void AddSortedField(FieldInfo field, DocValuesProducer valuesProducer)
        {
            SortedDocValues values = valuesProducer.GetSorted(field);
            int valueCount = values.GetValueCount();
            if (Asserts.Enabled && !(valueCount <= maxDoc))
                throw new InvalidOperationException("valueCount<=maxDoc");
            BytesRef lastValue = null;
            for (int ord = 0; ord < valueCount; ord++)
            {
                BytesRef b = values.LookupOrd(ord);
                if (Asserts.Enabled && !(b != null))
                    throw new InvalidOperationException("b!=null");
                if (Asserts.Enabled && !(b.IsValid()))
                    throw new InvalidOperationException("b.IsValid()");
                if (ord > 0)
                {
                    if (Asserts.Enabled && !(b.CompareTo(lastValue) > 0))
                        throw new InvalidOperationException("b.CompareTo(lastValue)>0");
                }

                lastValue = BytesRef.DeepCopyOf(b);
            }

            FixedBitSet seenOrds = new FixedBitSet(valueCount);
            int docID;
            int lastDocID = -1;
            while ((docID = values.NextDoc()) != NO_MORE_DOCS)
            {
                if (Asserts.Enabled && !(docID >= 0 && docID < maxDoc))
                    throw new InvalidOperationException("docID>=0&&docID<maxDoc");
                if (Asserts.Enabled && !(docID > lastDocID))
                    throw new InvalidOperationException("docID>lastDocID");
                lastDocID = docID;
                int ord = values.OrdValue();
                if (Asserts.Enabled && !(ord >= 0 && ord < valueCount))
                    throw new InvalidOperationException("ord>=0&&ord<valueCount");
                seenOrds.Set(ord);
            }

            if (Asserts.Enabled && !(seenOrds.Cardinality() == valueCount))
                throw new InvalidOperationException("seenOrds.Cardinality()==valueCount");
            @in.AddSortedField(field, valuesProducer);
        }

        public override void AddSortedNumericField(FieldInfo field, DocValuesProducer valuesProducer)
        {
            SortedNumericDocValues values = valuesProducer.GetSortedNumeric(field);
            int lastDocID = -1;
            while (true)
            {
                int docID = values.NextDoc();
                if (docID == NO_MORE_DOCS)
                {
                    break;
                }

                if (Asserts.Enabled && !(values.DocID() > lastDocID))
                    throw new InvalidOperationException("values.DocID()>lastDocID");
                lastDocID = values.DocID();
                int count = values.DocValueCount();
                if (Asserts.Enabled && !(count > 0))
                    throw new InvalidOperationException("count>0");
                long previous = long.MinValue;
                for (int i = 0; i < count; i++)
                {
                    long nextValue = values.NextValue();
                    if (Asserts.Enabled && !(nextValue >= previous))
                        throw new InvalidOperationException("nextValue>=previous");
                    previous = nextValue;
                }
            }

            @in.AddSortedNumericField(field, valuesProducer);
        }

        public override void AddSortedSetField(FieldInfo field, DocValuesProducer valuesProducer)
        {
            SortedSetDocValues values = valuesProducer.GetSortedSet(field);
            long valueCount = values.GetValueCount();
            BytesRef lastValue = null;
            for (long i = 0; i < valueCount; i++)
            {
                BytesRef b = values.LookupOrd(i);
                if (Asserts.Enabled && !(b != null))
                    throw new InvalidOperationException("b!=null");
                if (Asserts.Enabled && !(b.IsValid()))
                    throw new InvalidOperationException("b.IsValid()");
                if (i > 0)
                {
                    if (Asserts.Enabled && !(b.CompareTo(lastValue) > 0))
                        throw new InvalidOperationException("b.CompareTo(lastValue)>0");
                }

                lastValue = BytesRef.DeepCopyOf(b);
            }

            LongBitSet seenOrds = new LongBitSet(valueCount);
            while (true)
            {
                int docID = values.NextDoc();
                if (docID == NO_MORE_DOCS)
                {
                    break;
                }

                long lastOrd = -1;
                for (int i = 0; i < values.DocValueCount(); i++)
                {
                    long ord = values.NextOrd();
                    if (Asserts.Enabled && !(ord >= 0 && ord < valueCount))
                        throw new InvalidOperationException("ord=" + ord + " is not in bounds 0 .." + (valueCount - 1));
                    if (Asserts.Enabled && !(ord > lastOrd))
                        throw new InvalidOperationException("ord=" + ord + ",lastOrd=" + lastOrd);
                    seenOrds.Set(ord);
                    lastOrd = ord;
                }
            }

            if (Asserts.Enabled && !(seenOrds.Cardinality() == valueCount))
                throw new InvalidOperationException("seenOrds.Cardinality()==valueCount");
            @in.AddSortedSetField(field, valuesProducer);
        }

        public override void Merge(MergeState mergeState)
        {
            // doc values is per-field, so we need to take a copy so the PerFieldMergeState is maintained
            DocValuesProducer[] assertingProducers = (Lucene.Codecs.DocValuesProducer[])mergeState.docValuesProducers.Clone();
            for (int i = 0; i < assertingProducers.Length; i++)
            {
                if (assertingProducers[i] != null && assertingProducers[i] is AssertingDocValuesProducer == false)
                {
                    assertingProducers[i] = new AssertingDocValuesProducer(assertingProducers[i], mergeState.fieldInfos[i], mergeState.maxDocs[i], true);
                }
            }

            @in.Merge(new MergeState(mergeState.docMaps, mergeState.segmentInfo, mergeState.mergeFieldInfos, mergeState.storedFieldsReaders, mergeState.termVectorsReaders, mergeState.normsProducers, assertingProducers, mergeState.fieldInfos, mergeState.liveDocs, mergeState.fieldsProducers, mergeState.pointsReaders, mergeState.knnVectorsReaders, mergeState.maxDocs, mergeState.infoStream, mergeState.intraMergeTaskExecutor, mergeState.needsIndexSort, mergeState.oneMerge));
        }

        public override void Dispose()
        {
            @in.Dispose();
            // close again
            @in.Dispose();
        }
    }

    internal class AssertingDocValuesProducer : DocValuesProducer
    {
        private readonly DocValuesProducer @in;
        private readonly FieldInfos fieldInfos;
        private readonly int maxDoc;
        private readonly bool merging;
        private readonly ThreadWrapper creationThread;
        internal AssertingDocValuesProducer(DocValuesProducer @in, FieldInfos fieldInfos, int maxDoc, bool merging)
        {
            this.@in = @in;
            this.fieldInfos = fieldInfos;
            this.maxDoc = maxDoc;
            this.merging = merging;
            this.creationThread = Thread.CurrentThread;
            // do a few simple checks on init
            if (Asserts.Enabled && !(ToString() != null))
                throw new InvalidOperationException("ToString()!=null");
        }

        public override NumericDocValues GetNumeric(FieldInfo field)
        {
            if (Asserts.Enabled && !(fieldInfos.FieldInfo(field.name).number == field.number))
                throw new InvalidOperationException("fieldInfos.FieldInfo(field.name).number==field.number");
            if (merging)
            {
                AssertingCodec.AssertThread("DocValuesProducer", creationThread);
            }

            if (Asserts.Enabled && !(field.GetDocValuesType() == DocValuesType.NUMERIC))
                throw new InvalidOperationException("field.GetDocValuesType()==DocValuesType.NUMERIC");
            NumericDocValues values = @in.GetNumeric(field);
            if (Asserts.Enabled && !(values != null))
                throw new InvalidOperationException("values!=null");
            return new AssertingLeafReader.AssertingNumericDocValues(values, maxDoc);
        }

        public override BinaryDocValues GetBinary(FieldInfo field)
        {
            if (Asserts.Enabled && !(fieldInfos.FieldInfo(field.name).number == field.number))
                throw new InvalidOperationException("fieldInfos.FieldInfo(field.name).number==field.number");
            if (merging)
            {
                AssertingCodec.AssertThread("DocValuesProducer", creationThread);
            }

            if (Asserts.Enabled && !(field.GetDocValuesType() == DocValuesType.BINARY))
                throw new InvalidOperationException("field.GetDocValuesType()==DocValuesType.BINARY");
            BinaryDocValues values = @in.GetBinary(field);
            if (Asserts.Enabled && !(values != null))
                throw new InvalidOperationException("values!=null");
            return new AssertingLeafReader.AssertingBinaryDocValues(values, maxDoc);
        }

        public override SortedDocValues GetSorted(FieldInfo field)
        {
            if (Asserts.Enabled && !(fieldInfos.FieldInfo(field.name).number == field.number))
                throw new InvalidOperationException("fieldInfos.FieldInfo(field.name).number==field.number");
            if (merging)
            {
                AssertingCodec.AssertThread("DocValuesProducer", creationThread);
            }

            if (Asserts.Enabled && !(field.GetDocValuesType() == DocValuesType.SORTED))
                throw new InvalidOperationException("field.GetDocValuesType()==DocValuesType.SORTED");
            SortedDocValues values = @in.GetSorted(field);
            if (Asserts.Enabled && !(values != null))
                throw new InvalidOperationException("values!=null");
            return new AssertingLeafReader.AssertingSortedDocValues(values, maxDoc);
        }

        public override SortedNumericDocValues GetSortedNumeric(FieldInfo field)
        {
            if (Asserts.Enabled && !(fieldInfos.FieldInfo(field.name).number == field.number))
                throw new InvalidOperationException("fieldInfos.FieldInfo(field.name).number==field.number");
            if (merging)
            {
                AssertingCodec.AssertThread("DocValuesProducer", creationThread);
            }

            if (Asserts.Enabled && !(field.GetDocValuesType() == DocValuesType.SORTED_NUMERIC))
                throw new InvalidOperationException("field.GetDocValuesType()==DocValuesType.SORTED_NUMERIC");
            SortedNumericDocValues values = @in.GetSortedNumeric(field);
            if (Asserts.Enabled && !(values != null))
                throw new InvalidOperationException("values!=null");
            return AssertingLeafReader.AssertingSortedNumericDocValues.Create(values, maxDoc);
        }

        public override SortedSetDocValues GetSortedSet(FieldInfo field)
        {
            if (Asserts.Enabled && !(fieldInfos.FieldInfo(field.name).number == field.number))
                throw new InvalidOperationException("fieldInfos.FieldInfo(field.name).number==field.number");
            if (merging)
            {
                AssertingCodec.AssertThread("DocValuesProducer", creationThread);
            }

            if (Asserts.Enabled && !(field.GetDocValuesType() == DocValuesType.SORTED_SET))
                throw new InvalidOperationException("field.GetDocValuesType()==DocValuesType.SORTED_SET");
            SortedSetDocValues values = @in.GetSortedSet(field);
            if (Asserts.Enabled && !(values != null))
                throw new InvalidOperationException("values!=null");
            return AssertingLeafReader.AssertingSortedSetDocValues.Create(values, maxDoc);
        }

        public override DocValuesSkipper GetSkipper(FieldInfo field)
        {
            if (Asserts.Enabled && !(fieldInfos.FieldInfo(field.name).number == field.number))
                throw new InvalidOperationException("fieldInfos.FieldInfo(field.name).number==field.number");
            if (Asserts.Enabled && !(field.DocValuesSkipIndexType() != DocValuesSkipIndexType.NONE))
                throw new InvalidOperationException("field.DocValuesSkipIndexType()!=DocValuesSkipIndexType.NONE");
            DocValuesSkipper skipper = @in.GetSkipper(field);
            if (Asserts.Enabled && !(skipper != null))
                throw new InvalidOperationException("skipper!=null");
            return new AssertingLeafReader.AssertingDocValuesSkipper(skipper);
        }

        public override void Dispose()
        {
            @in.Dispose();
            // close again
            @in.Dispose();
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            @in.CheckIntegrity(merge);
        }

        public override DocValuesProducer GetMergeInstance()
        {
            return new AssertingDocValuesProducer(@in.GetMergeInstance(), fieldInfos, maxDoc, true);
        }

        public override string ToString()
        {
            return GetType().GetSimpleName() + "(" + @in.ToString() + ")";
        }
    }
}