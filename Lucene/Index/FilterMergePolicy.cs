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

namespace Lucene.Index;
public class FilterMergePolicy : MergePolicy, Unwrappable<MergePolicy>
{
    /// <summary>
    /// The wrapped {@link MergePolicy}.
    /// </summary>
    protected readonly MergePolicy @in;
    /// <summary>
    /// Creates a new filter merge policy instance wrapping another.
    /// </summary>
    /// <param name = "in">the wrapped {@link MergePolicy}</param>
    public FilterMergePolicy(MergePolicy @in)
    {
        this.@in = @in;
    }

    public override Lucene.Index.MergePolicy.MergeSpecification FindMerges(MergeTrigger? mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
    {
        return @in.FindMerges(mergeTrigger, segmentInfos, mergeContext);
    }

    public override Lucene.Index.MergePolicy.MergeSpecification FindMerges(params CodecReader[] readers)
    {
        return @in.FindMerges(readers);
    }

    public override Lucene.Index.MergePolicy.MergeSpecification FindForcedMerges(SegmentInfos segmentInfos, int maxSegmentCount, IDictionary<SegmentCommitInfo, bool> segmentsToMerge, MergeContext mergeContext)
    {
        return @in.FindForcedMerges(segmentInfos, maxSegmentCount, segmentsToMerge, mergeContext);
    }

    public override Lucene.Index.MergePolicy.MergeSpecification FindForcedDeletesMerges(SegmentInfos segmentInfos, MergeContext mergeContext)
    {
        return @in.FindForcedDeletesMerges(segmentInfos, mergeContext);
    }

    public override Lucene.Index.MergePolicy.MergeSpecification FindFullFlushMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
    {
        return @in.FindFullFlushMerges(mergeTrigger, segmentInfos, mergeContext);
    }

    protected override long Size(SegmentCommitInfo info, MergeContext context)
    {
        return @in.Size(info, context);
    }

    public override SizeUnit GetSizeUnit()
    {
        return base.GetSizeUnit();
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(" + @in + ")";
    }

    public override bool KeepFullyDeletedSegment(IOSupplier<CodecReader> readerIOSupplier)
    {
        return @in.KeepFullyDeletedSegment(readerIOSupplier);
    }

    public override int NumDeletesToMerge(SegmentCommitInfo info, int delCount, IOSupplier<CodecReader> readerSupplier)
    {
        return @in.NumDeletesToMerge(info, delCount, readerSupplier);
    }

    public virtual MergePolicy Unwrap()
    {
        return @in;
    }

    internal override long MaxFullFlushMergeSize()
    {
        return @in.MaxFullFlushMergeSize();
    }
}