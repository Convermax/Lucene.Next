using static Lucene.Search.DocIdSetIterator;
using Lucene.Codecs;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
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
public class AssertingNormsFormat : NormsFormat
{
    private readonly NormsFormat @delegate;
    public AssertingNormsFormat() : this(TestUtil.GetDefaultCodec().NormsFormat())
    {
    }

    public AssertingNormsFormat(NormsFormat @delegate)
    {
        this.@delegate = @delegate;
    }

    public override NormsConsumer NormsConsumer(SegmentWriteState state)
    {
        NormsConsumer consumer = @delegate.NormsConsumer(state);
        if (Asserts.Enabled && !(consumer != null))
            throw new InvalidOperationException("consumer!=null");
        return new AssertingNormsConsumer(consumer, state.segmentInfo.MaxDoc());
    }

    public override NormsProducer NormsProducer(SegmentReadState state)
    {
        if (Asserts.Enabled && !(state.fieldInfos.HasNorms()))
            throw new InvalidOperationException("state.fieldInfos.HasNorms()");
        NormsProducer producer = @delegate.NormsProducer(state);
        if (Asserts.Enabled && !(producer != null))
            throw new InvalidOperationException("producer!=null");
        return new AssertingNormsProducer(producer, state.segmentInfo.MaxDoc(), false);
    }

    public override string ToString()
    {
        return "AssertingNormsFormat{" + "delegate=" + @delegate + "}";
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
                if (Asserts.Enabled && !(docID >= 0 && docID < maxDoc))
                    throw new InvalidOperationException("docID>=0&&docID<maxDoc");
                if (Asserts.Enabled && !(docID > lastDocID))
                    throw new InvalidOperationException("docID>lastDocID");
                lastDocID = docID;
                values.LongValue();
            }

            @in.AddNormsField(field, valuesProducer);
        }

        public override void Merge(MergeState mergeState)
        {
            NormsProducer[] producers = mergeState.normsProducers;
            for (int i = 0; i < producers.Length; i++)
            {
                if (producers[i] != null && producers[i] is AssertingNormsProducer == false)
                {
                    producers[i] = new AssertingNormsProducer(producers[i], mergeState.maxDocs[i], true);
                }
            }

            @in.Merge(mergeState);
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
            this.creationThread = Thread.CurrentThread;
            // do a few simple checks on init
            if (Asserts.Enabled && !(ToString() != null))
                throw new InvalidOperationException("ToString()!=null");
        }

        public override NumericDocValues GetNorms(FieldInfo field)
        {
            if (merging)
            {
                AssertingCodec.AssertThread("NormsProducer", creationThread);
            }

            if (Asserts.Enabled && !(field.HasNorms()))
                throw new InvalidOperationException("field.HasNorms()");
            NumericDocValues values = @in.GetNorms(field);
            if (Asserts.Enabled && !(values != null))
                throw new InvalidOperationException("values!=null");
            return new AssertingLeafReader.AssertingNumericDocValues(values, maxDoc);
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