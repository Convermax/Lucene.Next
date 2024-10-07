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
        return new AssertingDocValuesConsumer(consumer, state.segmentInfo.MaxDoc());
    }

    public override DocValuesProducer FieldsProducer(SegmentReadState state)
    {
        DocValuesProducer producer = @in.FieldsProducer(state);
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
                lastDocID = docID;
                BytesRef value = values.BinaryValue();
            }

            @in.AddBinaryField(field, valuesProducer);
        }

        public override void AddSortedField(FieldInfo field, DocValuesProducer valuesProducer)
        {
            SortedDocValues values = valuesProducer.GetSorted(field);
            int valueCount = values.GetValueCount();
            BytesRef lastValue = null;
            for (int ord = 0; ord < valueCount; ord++)
            {
                BytesRef b = values.LookupOrd(ord);
                if (ord > 0)
                {
                }

                lastValue = BytesRef.DeepCopyOf(b);
            }

            FixedBitSet seenOrds = new FixedBitSet(valueCount);
            int docID;
            int lastDocID = -1;
            while ((docID = values.NextDoc()) != NO_MORE_DOCS)
            {
                lastDocID = docID;
                int ord = values.OrdValue();
                seenOrds.Set(ord);
            }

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

                lastDocID = values.DocID();
                int count = values.DocValueCount();
                long previous = long.MinValue;
                for (int i = 0; i < count; i++)
                {
                    long nextValue = values.NextValue();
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
                if (i > 0)
                {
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
                    seenOrds.Set(ord);
                    lastOrd = ord;
                }
            }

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
        }

        public override NumericDocValues GetNumeric(FieldInfo field)
        {
            if (merging)
            {
                AssertingCodec.AssertThread("DocValuesProducer", creationThread);
            }

            NumericDocValues values = @in.GetNumeric(field);
            return new AssertingLeafReader.AssertingNumericDocValues(values, maxDoc);
        }

        public override BinaryDocValues GetBinary(FieldInfo field)
        {
            if (merging)
            {
                AssertingCodec.AssertThread("DocValuesProducer", creationThread);
            }

            BinaryDocValues values = @in.GetBinary(field);
            return new AssertingLeafReader.AssertingBinaryDocValues(values, maxDoc);
        }

        public override SortedDocValues GetSorted(FieldInfo field)
        {
            if (merging)
            {
                AssertingCodec.AssertThread("DocValuesProducer", creationThread);
            }

            SortedDocValues values = @in.GetSorted(field);
            return new AssertingLeafReader.AssertingSortedDocValues(values, maxDoc);
        }

        public override SortedNumericDocValues GetSortedNumeric(FieldInfo field)
        {
            if (merging)
            {
                AssertingCodec.AssertThread("DocValuesProducer", creationThread);
            }

            SortedNumericDocValues values = @in.GetSortedNumeric(field);
            return AssertingLeafReader.AssertingSortedNumericDocValues.Create(values, maxDoc);
        }

        public override SortedSetDocValues GetSortedSet(FieldInfo field)
        {
            if (merging)
            {
                AssertingCodec.AssertThread("DocValuesProducer", creationThread);
            }

            SortedSetDocValues values = @in.GetSortedSet(field);
            return AssertingLeafReader.AssertingSortedSetDocValues.Create(values, maxDoc);
        }

        public override DocValuesSkipper GetSkipper(FieldInfo field)
        {
            DocValuesSkipper skipper = @in.GetSkipper(field);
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