using Lucene.Codecs;
using Lucene.Index;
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

namespace Lucene.Codecs.Simpletext;
public class SimpleTextNormsFormat : NormsFormat
{
    private static readonly string NORMS_SEG_EXTENSION = "len";
    public override NormsConsumer NormsConsumer(SegmentWriteState state)
    {
        return new SimpleTextNormsConsumer(state);
    }

    public override NormsProducer NormsProducer(SegmentReadState state)
    {
        return new SimpleTextNormsProducer(state);
    }

    /// <summary>
    /// Reads plain-text norms.
    /// 
    /// <p><b>FOR RECREATIONAL USE ONLY</b>
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public class SimpleTextNormsProducer : NormsProducer
    {
        private readonly SimpleTextDocValuesReader impl;
        public SimpleTextNormsProducer(SegmentReadState state)
        {
            // All we do is change the extension from .dat -> .len;
            // otherwise this is a normal simple doc values file:
            impl = new SimpleTextDocValuesReader(state, NORMS_SEG_EXTENSION);
        }

        public override NumericDocValues GetNorms(FieldInfo field)
        {
            return impl.GetNumeric(field);
        }

        public override void Dispose()
        {
            impl.Dispose();
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            impl.CheckIntegrity(merge);
        }

        public override string ToString()
        {
            return GetType().GetSimpleName() + "(" + impl + ")";
        }
    }

    /// <summary>
    /// Writes plain-text norms.
    /// 
    /// <p><b>FOR RECREATIONAL USE ONLY</b>
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public class SimpleTextNormsConsumer : NormsConsumer
    {
        private readonly SimpleTextDocValuesWriter impl;
        public SimpleTextNormsConsumer(SegmentWriteState state)
        {
            // All we do is change the extension from .dat -> .len;
            // otherwise this is a normal simple doc values file:
            impl = new SimpleTextDocValuesWriter(state, NORMS_SEG_EXTENSION);
        }

        public override void AddNormsField(FieldInfo field, NormsProducer normsProducer)
        {
            impl.AddNumericField(field, new AnonymousEmptyDocValuesProducer(normsProducer));
        }

        private sealed class AnonymousEmptyDocValuesProducer : EmptyDocValuesProducer
        {
            private NormsProducer normsProducer;

            public AnonymousEmptyDocValuesProducer(NormsProducer normsProducer)
            {
                this.normsProducer = normsProducer;
            }

            public override NumericDocValues GetNumeric(FieldInfo field)
            {
                return normsProducer.GetNorms(field);
            }
        }

        public override void Dispose()
        {
            impl.Dispose();
        }
    }
}