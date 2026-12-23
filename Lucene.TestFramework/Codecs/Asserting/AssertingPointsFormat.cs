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
public sealed class AssertingPointsFormat : PointsFormat
{
    private readonly PointsFormat @in;
    /// <summary>
    /// Create a new AssertingPointsFormat
    /// </summary>
    public AssertingPointsFormat() : this(TestUtil.GetDefaultCodec().PointsFormat())
    {
    }

    /// <summary>
    /// Expert: Create an AssertingPointsFormat. This is only intended to pass special parameters for
    /// testing.
    /// </summary>
     // TODO: can we randomize this a cleaner way? e.g. stored fields and vectors do
    // this with a separate codec...
    public AssertingPointsFormat(PointsFormat @in)
    {
        this.@in = @in;
    }

    public override PointsWriter FieldsWriter(SegmentWriteState state)
    {
        return new AssertingPointsWriter(state, @in.FieldsWriter(state));
    }

    public override PointsReader FieldsReader(SegmentReadState state)
    {
        return new AssertingPointsReader(state.segmentInfo.MaxDoc(), @in.FieldsReader(state), state.fieldInfos, false);
    }

    internal class AssertingPointsReader : PointsReader
    {
        private readonly PointsReader @in;
        private readonly int maxDoc;
        private readonly FieldInfos fis;
        private readonly bool merging;
        private readonly ThreadWrapper creationThread;
        internal AssertingPointsReader(int maxDoc, PointsReader @in, FieldInfos fis, bool merging)
        {
            this.@in = @in;
            this.maxDoc = maxDoc;
            this.fis = fis;
            this.merging = merging;
            this.creationThread = Thread.CurrentThread;
            // do a few simple checks on init
            if (!(ToString() != null))
                throw new InvalidOperationException("ToString()!=null");
        }

        public override void Dispose()
        {
            @in.Dispose();
            // close again
            @in.Dispose();
        }

        public override PointValues GetValues(string field)
        {
            FieldInfo fi = fis.FieldInfo(field);
            if (!(fi != null && fi.GetPointDimensionCount() > 0))
                throw new InvalidOperationException("fi!=null&&fi.GetPointDimensionCount()>0");
            if (merging)
            {
                AssertingCodec.AssertThread("PointsReader", creationThread);
            }

            PointValues values = this.@in.GetValues(field);
            if (values == null)
            {
                return null;
            }

            return new AssertingLeafReader.AssertingPointValues(values, maxDoc);
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            @in.CheckIntegrity(merge);
        }

        public override PointsReader GetMergeInstance()
        {
            return new AssertingPointsReader(maxDoc, @in.GetMergeInstance(), fis, true);
        }

        public override string ToString()
        {
            return GetType().GetSimpleName() + "(" + @in.ToString() + ")";
        }
    }

    internal class AssertingPointsWriter : PointsWriter
    {
        private readonly PointsWriter @in;
        internal AssertingPointsWriter(SegmentWriteState writeState, PointsWriter @in)
        {
            this.@in = @in;
        }

        public override void WriteField(FieldInfo fieldInfo, PointsReader values)
        {
            if (fieldInfo.GetPointDimensionCount() == 0)
            {
                throw new ArgumentException("writing field=\"" + fieldInfo.name + "\" but pointDimensionalCount is 0");
            }

            @in.WriteField(fieldInfo, values);
        }

        public override void Merge(MergeState mergeState)
        {
            @in.Merge(mergeState);
        }

        public override void Finish()
        {
            @in.Finish();
        }

        public override void Dispose()
        {
            @in.Dispose();
            // close again
            @in.Dispose();
        }
    }
}