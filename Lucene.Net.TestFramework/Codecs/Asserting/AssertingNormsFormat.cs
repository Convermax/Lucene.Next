using static Org.Apache.Lucene.Search.DocIdSetIterator;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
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
public class AssertingNormsFormat : NormsFormat
{
    private readonly NormsFormat @in = TestUtil.GetDefaultCodec().NormsFormat();
    public override NormsConsumer NormsConsumer(SegmentWriteState state)
    {
        NormsConsumer consumer = @in.NormsConsumer(state);
        if (!(consumer != null))
            throw new InvalidOperationException();
        return new AssertingNormsConsumer(consumer, state.segmentInfo.MaxDoc());
    }

    public override NormsProducer NormsProducer(SegmentReadState state)
    {
        if (!(state.fieldInfos.HasNorms()))
            throw new InvalidOperationException();
        NormsProducer producer = @in.NormsProducer(state);
        if (!(producer != null))
            throw new InvalidOperationException();
        return new AssertingNormsProducer(producer, state.segmentInfo.MaxDoc(), false);
    }

    internal class AssertingNormsConsumer : NormsConsumer
    {
        private readonly NormsConsumer @in;
        private readonly int maxDoc;
        internal AssertingNormsConsumer(NormsConsumer @in, int maxDoc)
        {
            this.@in = @in;
            this.maxDoc = maxDoc;
        }

        public override void AddNormsField(FieldInfo field, NormsProducer valuesProducer)
        {
            NumericDocValues values = valuesProducer.GetNorms(field);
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

            @in.AddNormsField(field, valuesProducer);
        }

        public override void Dispose()
        {
            @in.Dispose();
            // close again
            @in.Dispose();
        }
    }

    internal class AssertingNormsProducer : NormsProducer
    {
        private readonly NormsProducer @in;
        private readonly int maxDoc;
        private readonly bool merging;
        private readonly ThreadWrapper creationThread;
        internal AssertingNormsProducer(NormsProducer @in, int maxDoc, bool merging)
        {
            this.@in = @in;
            this.maxDoc = maxDoc;
            this.merging = merging;
            this.creationThread = Thread.CurrentThread();
            // do a few simple checks on init
            if (!(ToString() != null))
                throw new InvalidOperationException();
        }

        public override NumericDocValues GetNorms(FieldInfo field)
        {
            if (merging)
            {
                AssertingCodec.AssertThread("NormsProducer", creationThread);
            }

            if (!(field.HasNorms()))
                throw new InvalidOperationException();
            NumericDocValues values = @in.GetNorms(field);
            if (!(values != null))
                throw new InvalidOperationException();
            return new AssertingLeafReader.AssertingNumericDocValues(values, maxDoc);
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

        public override NormsProducer GetMergeInstance()
        {
            return new AssertingNormsProducer(@in.GetMergeInstance(), maxDoc, true);
        }

        public override string ToString()
        {
            return GetType().GetSimpleName() + "(" + @in.ToString() + ")";
        }
    }
}