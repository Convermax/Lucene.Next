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
public sealed class NoMergePolicy : MergePolicy
{
    /// <summary>
    /// Singleton instance.
    /// </summary>
    public static readonly MergePolicy INSTANCE = new NoMergePolicy();
    private NoMergePolicy() : base()
    {
    }

    public override Lucene.Index.MergePolicy.MergeSpecification FindMerges(MergeTrigger? mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
    {
        return null;
    }

    public override Lucene.Index.MergePolicy.MergeSpecification FindMerges(params CodecReader[] readers)
    {
        // addIndexes(CodecReader...) now uses MergePolicy and MergeScheduler to add
        // provided readers (LUCENE-10216). We retain the default behavior here to enable
        // addIndexes for consumers like IndexRearranger.
        // This does not merge existing segments, but uses SegmentMerger to add
        // new incoming readers to the index.
        return base.FindMerges(readers);
    }

    public override Lucene.Index.MergePolicy.MergeSpecification FindForcedMerges(SegmentInfos segmentInfos, int maxSegmentCount, IDictionary<SegmentCommitInfo, bool> segmentsToMerge, MergeContext mergeContext)
    {
        return null;
    }

    public override Lucene.Index.MergePolicy.MergeSpecification FindForcedDeletesMerges(SegmentInfos segmentInfos, MergeContext mergeContext)
    {
        return null;
    }

    public override Lucene.Index.MergePolicy.MergeSpecification FindFullFlushMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
    {
        return null;
    }

    protected override long Size(SegmentCommitInfo info, MergeContext context)
    {
        return long.MaxValue;
    }

    public override SizeUnit GetSizeUnit()
    {
        return base.GetSizeUnit();
    }

    public override bool KeepFullyDeletedSegment(IOSupplier<CodecReader> readerIOSupplier)
    {
        return base.KeepFullyDeletedSegment(readerIOSupplier);
    }

    public override int NumDeletesToMerge(SegmentCommitInfo info, int delCount, IOSupplier<CodecReader> readerSupplier)
    {
        return base.NumDeletesToMerge(info, delCount, readerSupplier);
    }

    public override string ToString()
    {
        return "NoMergePolicy";
    }
}