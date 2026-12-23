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
public class OneMergeWrappingMergePolicy : FilterMergePolicy
{
    private readonly UnaryOperator<Lucene.Index.MergePolicy.OneMerge> wrapOneMerge;
    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name = "in">- the wrapped merge policy</param>
    /// <param name = "wrapOneMerge">- operator for wrapping OneMerge objects</param>
    public OneMergeWrappingMergePolicy(MergePolicy @in, UnaryOperator<Lucene.Index.MergePolicy.OneMerge> wrapOneMerge) : base(@in)
    {
        this.wrapOneMerge = wrapOneMerge;
    }

    public override Lucene.Index.MergePolicy.MergeSpecification FindMerges(MergeTrigger? mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
    {
        return WrapSpec(@in.FindMerges(mergeTrigger, segmentInfos, mergeContext));
    }

    public override Lucene.Index.MergePolicy.MergeSpecification FindForcedMerges(SegmentInfos segmentInfos, int maxSegmentCount, IDictionary<SegmentCommitInfo, bool> segmentsToMerge, MergeContext mergeContext)
    {
        return WrapSpec(@in.FindForcedMerges(segmentInfos, maxSegmentCount, segmentsToMerge, mergeContext));
    }

    public override Lucene.Index.MergePolicy.MergeSpecification FindForcedDeletesMerges(SegmentInfos segmentInfos, MergeContext mergeContext)
    {
        return WrapSpec(@in.FindForcedDeletesMerges(segmentInfos, mergeContext));
    }

    public override Lucene.Index.MergePolicy.MergeSpecification FindFullFlushMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
    {
        return WrapSpec(@in.FindFullFlushMerges(mergeTrigger, segmentInfos, mergeContext));
    }

    /// <summary>
    /// Wrapping creates a new {@link MergePolicy.OneMerge}, so any behaviour not forwarded is lost.
    /// Losing partitioning would silently produce a single output instead of several, so it is checked
    /// rather than left to be discovered as missing data. Extend {@link MergePolicy.FilterOneMerge} to
    /// forward automatically.
    /// </summary>
    private static void CheckPreserved(Lucene.Index.MergePolicy.OneMerge original, Lucene.Index.MergePolicy.OneMerge wrapped)
    {
        if (original.IsPartitioned() && wrapped.IsPartitioned() == false)
        {
            throw new InvalidOperationException("wrapping dropped the partitioning of a OneMerge: " + wrapped.GetType().GetName() + " must forward isPartitioned()/getDocRangePartitions(List), " + "e.g. by extending MergePolicy.FilterOneMerge");
        }
    }

    private Lucene.Index.MergePolicy.MergeSpecification WrapSpec(Lucene.Index.MergePolicy.MergeSpecification spec)
    {
        Lucene.Index.MergePolicy.MergeSpecification wrapped = spec == null ? null : new Lucene.Index.MergePolicy.MergeSpecification();
        if (wrapped != null)
        {
            foreach (Lucene.Index.MergePolicy.OneMerge merge in spec.merges)
            {
                Lucene.Index.MergePolicy.OneMerge w = wrapOneMerge(merge);
                CheckPreserved(merge, w);
                wrapped.Add(w);
            }
        }

        return wrapped;
    }
}