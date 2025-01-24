using static Org.Apache.Lucene.Search.DocIdSetIterator;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Tests.Codecs.Asserting;
public class AssertingDocValuesFormat : DocValuesFormat
{
    private readonly DocValuesFormat @in = TestUtil.GetDefaultDocValuesFormat();
    public AssertingDocValuesFormat() : base("Asserting")
    {
    }

    public override DocValuesConsumer FieldsConsumer(SegmentWriteState state)
    {
        DocValuesConsumer consumer = @in.FieldsConsumer(state);
        if (!(consumer != null))
            throw new InvalidOperationException();
        return new AssertingDocValuesConsumer(consumer, state.segmentInfo.MaxDoc());
    }

    public override DocValuesProducer FieldsProducer(SegmentReadState state)
    {
        if (!(state.fieldInfos.HasDocValues()))
            throw new InvalidOperationException();
        DocValuesProducer producer = @in.FieldsProducer(state);
        if (!(producer != null))
            throw new InvalidOperationException();
        return new AssertingDocValuesProducer(producer, state.fieldInfos, state.segmentInfo.MaxDoc(), false);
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
                if (!(docID >= 0 && docID < maxDoc))
                    throw new InvalidOperationException();
                if (!(docID > lastDocID))
                    throw new InvalidOperationException();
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
                if (!(docID >= 0 && docID < maxDoc))
                    throw new InvalidOperationException();
                if (!(docID > lastDocID))
                    throw new InvalidOperationException();
                lastDocID = docID;
                BytesRef value = values.BinaryValue();
                if (!(value.IsValid()))
                    throw new InvalidOperationException();
            }

            @in.AddBinaryField(field, valuesProducer);
        }

        public override void AddSortedField(FieldInfo field, DocValuesProducer valuesProducer)
        {
            SortedDocValues values = valuesProducer.GetSorted(field);
            int valueCount = values.GetValueCount();
            if (!(valueCount <= maxDoc))
                throw new InvalidOperationException();
            BytesRef lastValue = null;
            for (int ord = 0; ord < valueCount; ord++)
            {
                BytesRef b = values.LookupOrd(ord);
                if (!(b != null))
                    throw new InvalidOperationException();
                if (!(b.IsValid()))
                    throw new InvalidOperationException();
                if (ord > 0)
                {
                    if (!(b.CompareTo(lastValue) > 0))
                        throw new InvalidOperationException();
                }

                lastValue = BytesRef.DeepCopyOf(b);
            }

            FixedBitSet seenOrds = new FixedBitSet(valueCount);
            int docID;
            int lastDocID = -1;
            while ((docID = values.NextDoc()) != NO_MORE_DOCS)
            {
                if (!(docID >= 0 && docID < maxDoc))
                    throw new InvalidOperationException();
                if (!(docID > lastDocID))
                    throw new InvalidOperationException();
                lastDocID = docID;
                int ord = values.OrdValue();
                if (!(ord >= 0 && ord < valueCount))
                    throw new InvalidOperationException();
                seenOrds.Set(ord);
            }

            if (!(seenOrds.Cardinality() == valueCount))
                throw new InvalidOperationException();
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

                if (!(values.DocID() > lastDocID))
                    throw new InvalidOperationException();
                lastDocID = values.DocID();
                int count = values.DocValueCount();
                if (!(count > 0))
                    throw new InvalidOperationException();
                long previous = long.MinValue;
                for (int i = 0; i < count; i++)
                {
                    long nextValue = values.NextValue();
                    if (!(nextValue >= previous))
                        throw new InvalidOperationException();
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
                if (!(b != null))
                    throw new InvalidOperationException();
                if (!(b.IsValid()))
                    throw new InvalidOperationException();
                if (i > 0)
                {
                    if (!(b.CompareTo(lastValue) > 0))
                        throw new InvalidOperationException();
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
                    if (!(ord >= 0 && ord < valueCount))
                        throw new InvalidOperationException("ord=" + ord + " is not in bounds 0 .." + (valueCount - 1));
                    if (!(ord > lastOrd))
                        throw new InvalidOperationException("ord=" + ord + ",lastOrd=" + lastOrd);
                    seenOrds.Set(ord);
                    lastOrd = ord;
                }
            }

            if (!(seenOrds.Cardinality() == valueCount))
                throw new InvalidOperationException();
            @in.AddSortedSetField(field, valuesProducer);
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
            this.creationThread = Thread.CurrentThread();
            // do a few simple checks on init
            if (!(ToString() != null))
                throw new InvalidOperationException();
        }

        public override NumericDocValues GetNumeric(FieldInfo field)
        {
            if (!(fieldInfos.FieldInfo(field.name).number == field.number))
                throw new InvalidOperationException();
            if (merging)
            {
                AssertingCodec.AssertThread("DocValuesProducer", creationThread);
            }

            if (!(field.GetDocValuesType() == DocValuesType.NUMERIC))
                throw new InvalidOperationException();
            NumericDocValues values = @in.GetNumeric(field);
            if (!(values != null))
                throw new InvalidOperationException();
            return new AssertingLeafReader.AssertingNumericDocValues(values, maxDoc);
        }

        public override BinaryDocValues GetBinary(FieldInfo field)
        {
            if (!(fieldInfos.FieldInfo(field.name).number == field.number))
                throw new InvalidOperationException();
            if (merging)
            {
                AssertingCodec.AssertThread("DocValuesProducer", creationThread);
            }

            if (!(field.GetDocValuesType() == DocValuesType.BINARY))
                throw new InvalidOperationException();
            BinaryDocValues values = @in.GetBinary(field);
            if (!(values != null))
                throw new InvalidOperationException();
            return new AssertingLeafReader.AssertingBinaryDocValues(values, maxDoc);
        }

        public override SortedDocValues GetSorted(FieldInfo field)
        {
            if (!(fieldInfos.FieldInfo(field.name).number == field.number))
                throw new InvalidOperationException();
            if (merging)
            {
                AssertingCodec.AssertThread("DocValuesProducer", creationThread);
            }

            if (!(field.GetDocValuesType() == DocValuesType.SORTED))
                throw new InvalidOperationException();
            SortedDocValues values = @in.GetSorted(field);
            if (!(values != null))
                throw new InvalidOperationException();
            return new AssertingLeafReader.AssertingSortedDocValues(values, maxDoc);
        }

        public override SortedNumericDocValues GetSortedNumeric(FieldInfo field)
        {
            if (!(fieldInfos.FieldInfo(field.name).number == field.number))
                throw new InvalidOperationException();
            if (merging)
            {
                AssertingCodec.AssertThread("DocValuesProducer", creationThread);
            }

            if (!(field.GetDocValuesType() == DocValuesType.SORTED_NUMERIC))
                throw new InvalidOperationException();
            SortedNumericDocValues values = @in.GetSortedNumeric(field);
            if (!(values != null))
                throw new InvalidOperationException();
            return AssertingLeafReader.AssertingSortedNumericDocValues.Create(values, maxDoc);
        }

        public override SortedSetDocValues GetSortedSet(FieldInfo field)
        {
            if (!(fieldInfos.FieldInfo(field.name).number == field.number))
                throw new InvalidOperationException();
            if (merging)
            {
                AssertingCodec.AssertThread("DocValuesProducer", creationThread);
            }

            if (!(field.GetDocValuesType() == DocValuesType.SORTED_SET))
                throw new InvalidOperationException();
            SortedSetDocValues values = @in.GetSortedSet(field);
            if (!(values != null))
                throw new InvalidOperationException();
            return AssertingLeafReader.AssertingSortedSetDocValues.Create(values, maxDoc);
        }

        public override DocValuesSkipper GetSkipper(FieldInfo field)
        {
            if (!(fieldInfos.FieldInfo(field.name).number == field.number))
                throw new InvalidOperationException();
            if (!(field.DocValuesSkipIndexType() != DocValuesSkipIndexType.NONE))
                throw new InvalidOperationException();
            DocValuesSkipper skipper = @in.GetSkipper(field);
            if (!(skipper != null))
                throw new InvalidOperationException();
            return new AssertingLeafReader.AssertingDocValuesSkipper(skipper);
        }

        public override void Dispose()
        {
            @in.Dispose();
            // close again
            @in.Dispose();
        }

        public override void CheckIntegrity()
        {
            @in.CheckIntegrity();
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