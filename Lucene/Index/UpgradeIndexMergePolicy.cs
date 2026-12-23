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
public class UpgradeIndexMergePolicy : FilterMergePolicy
{
    /// <summary>
    /// Wrap the given {@link MergePolicy} and intercept forceMerge requests to only upgrade segments
    /// written with previous Lucene versions.
    /// </summary>
    public UpgradeIndexMergePolicy(MergePolicy @in) : base(@in)
    {
    }

    /// <summary>
    /// Returns if the given segment should be upgraded. The default implementation will return {@code
    /// !Version.LATEST.equals(si.info.getVersion())}, so all segments created with a different version
    /// number than this Lucene version will get upgraded.
    /// </summary>
    protected virtual bool ShouldUpgradeSegment(SegmentCommitInfo si)
    {
        return !Util.Version.LATEST.Equals(si.info.GetVersion());
    }

    public override Lucene.Index.MergePolicy.MergeSpecification FindMerges(MergeTrigger? mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
    {
        return @in.FindMerges(null, segmentInfos, mergeContext);
    }

    public override Lucene.Index.MergePolicy.MergeSpecification FindForcedMerges(SegmentInfos segmentInfos, int maxSegmentCount, IDictionary<SegmentCommitInfo, bool> segmentsToMerge, MergeContext mergeContext)
    {
        // first find all old segments
        Dictionary<SegmentCommitInfo, bool> oldSegments = new Dictionary<SegmentCommitInfo, bool>();
        foreach (SegmentCommitInfo si in segmentInfos)
        {
            bool? v = segmentsToMerge.GetValueOrDefaultNullable(si);
            if (v != null && ShouldUpgradeSegment(si))
            {
                oldSegments.Put(si, v.Value);
            }
        }

        if (Verbose(mergeContext))
        {
            Message("findForcedMerges: segmentsToUpgrade=" + oldSegments, mergeContext);
        }

        if (oldSegments.IsEmpty())
            return null;
        Lucene.Index.MergePolicy.MergeSpecification spec = @in.FindForcedMerges(segmentInfos, maxSegmentCount, oldSegments, mergeContext);
        if (spec != null)
        {
            // remove all segments that are in merge specification from oldSegments,
            // the resulting set contains all segments that are left over
            // and will be merged to one additional segment:
            foreach (Lucene.Index.MergePolicy.OneMerge om in spec.merges)
            {
                // om.segments.forEach(::remove) is used here instead of oldSegments.keySet().removeAll()
                // for performance reasons; when om.segments.size() == oldSegments.size()
                // the AbstractSet#removeAll() implementation will iterate the set elements
                // calling list.contains() for each of them, resulting in O(n^2) performance
                om.segments.ForEach(v=>oldSegments.Remove(v));
            }
        }

        if (!oldSegments.IsEmpty())
        {
            if (Verbose(mergeContext))
            {
                Message("findForcedMerges: " + @in.GetType().GetSimpleName() + " does not want to merge all old segments, merge remaining ones into new segment: " + oldSegments, mergeContext);
            }

            IList<SegmentCommitInfo> newInfos = new List<SegmentCommitInfo>();
            foreach (SegmentCommitInfo si in segmentInfos)
            {
                if (oldSegments.ContainsKey(si))
                {
                    newInfos.Add(si);
                }
            }

            // add the final merge
            if (spec == null)
            {
                spec = new Lucene.Index.MergePolicy.MergeSpecification();
            }

            spec.Add(new Lucene.Index.MergePolicy.OneMerge(newInfos));
        }

        return spec;
    }
}