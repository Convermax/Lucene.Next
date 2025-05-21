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

namespace Org.Apache.Lucene.Index;
public class OneMergeWrappingMergePolicy : FilterMergePolicy
{
    private readonly UnaryOperator<Org.Apache.Lucene.Index.MergePolicy.OneMerge> wrapOneMerge;
    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name = "in">- the wrapped merge policy</param>
    /// <param name = "wrapOneMerge">- operator for wrapping OneMerge objects</param>
    public OneMergeWrappingMergePolicy(MergePolicy @in, UnaryOperator<Org.Apache.Lucene.Index.MergePolicy.OneMerge> wrapOneMerge) : base(@in)
    {
        this.wrapOneMerge = wrapOneMerge;
    }

    public override Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
    {
        return WrapSpec(@in.FindMerges(mergeTrigger, segmentInfos, mergeContext));
    }

    public override Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindForcedMerges(SegmentInfos segmentInfos, int maxSegmentCount, Dictionary<SegmentCommitInfo, bool> segmentsToMerge, MergeContext mergeContext)
    {
        return WrapSpec(@in.FindForcedMerges(segmentInfos, maxSegmentCount, segmentsToMerge, mergeContext));
    }

    public override Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindForcedDeletesMerges(SegmentInfos segmentInfos, MergeContext mergeContext)
    {
        return WrapSpec(@in.FindForcedDeletesMerges(segmentInfos, mergeContext));
    }

    public override Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindFullFlushMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
    {
        return WrapSpec(@in.FindFullFlushMerges(mergeTrigger, segmentInfos, mergeContext));
    }

    private Org.Apache.Lucene.Index.MergePolicy.MergeSpecification WrapSpec(Org.Apache.Lucene.Index.MergePolicy.MergeSpecification spec)
    {
        Org.Apache.Lucene.Index.MergePolicy.MergeSpecification wrapped = spec == null ? null : new Org.Apache.Lucene.Index.MergePolicy.MergeSpecification();
        if (wrapped != null)
        {
            foreach (Org.Apache.Lucene.Index.MergePolicy.OneMerge merge in spec.merges)
            {
                wrapped.Add(wrapOneMerge.Apply(merge));
            }
        }

        return wrapped;
    }
}