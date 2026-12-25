namespace Lucene.Index;

/// <summary>
/// A wrapping merge policy that wraps the <c>Lucene.Index.MergePolicy.OneMerge</c>
/// objects returned by the wrapped merge policy.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class OneMergeWrappingMergePolicy : FilterMergePolicy
{
    private readonly Func<MergePolicy.OneMerge, MergePolicy.OneMerge> wrapOneMerge;
    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="in">- the wrapped merge policy</param>
    /// <param name="wrapOneMerge">- operator for wrapping OneMerge objects</param>
    public OneMergeWrappingMergePolicy(MergePolicy @in, Func<MergePolicy.OneMerge, MergePolicy.OneMerge> wrapOneMerge) : base(@in)
    {
        this.wrapOneMerge = wrapOneMerge;
    }

    public override MergePolicy.MergeSpecification FindMerges(MergeTrigger? mergeTrigger, SegmentInfos segmentInfos, IMergeContext mergeContext)
    {
        return WrapSpec(@in.FindMerges(mergeTrigger, segmentInfos, mergeContext));
    }

    public override MergePolicy.MergeSpecification FindForcedMerges(SegmentInfos segmentInfos, int maxSegmentCount, IDictionary<SegmentCommitInfo, bool> segmentsToMerge, IMergeContext mergeContext)
    {
        return WrapSpec(@in.FindForcedMerges(segmentInfos, maxSegmentCount, segmentsToMerge, mergeContext));
    }

    public override MergePolicy.MergeSpecification FindForcedDeletesMerges(SegmentInfos segmentInfos, IMergeContext mergeContext)
    {
        return WrapSpec(@in.FindForcedDeletesMerges(segmentInfos, mergeContext));
    }

    public override MergePolicy.MergeSpecification FindFullFlushMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, IMergeContext mergeContext)
    {
        return WrapSpec(@in.FindFullFlushMerges(mergeTrigger, segmentInfos, mergeContext));
    }

    /// <summary>
    /// Wrapping creates a new <see cref="Lucene.Index.MergePolicy.OneMerge"/>, so any behaviour not forwarded is lost.
    /// Losing partitioning would silently produce a single output instead of several, so it is checked
    /// rather than left to be discovered as missing data. Extend <see cref="Lucene.Index.MergePolicy.FilterOneMerge"/> to
    /// forward automatically.
    /// </summary>
    private static void CheckPreserved(MergePolicy.OneMerge original, MergePolicy.OneMerge wrapped)
    {
        if (original.IsPartitioned && wrapped.IsPartitioned == false)
        {
            throw new InvalidOperationException("wrapping dropped the partitioning of a OneMerge: " + wrapped.GetType().GetName() + " must forward isPartitioned()/getDocRangePartitions(List), " + "e.g. by extending MergePolicy.FilterOneMerge");
        }
    }

    private MergePolicy.MergeSpecification WrapSpec(MergePolicy.MergeSpecification spec)
    {
        MergePolicy.MergeSpecification wrapped = spec == null ? null : new MergePolicy.MergeSpecification();
        if (wrapped != null)
        {
            foreach (MergePolicy.OneMerge merge in spec.Merges)
            {
                MergePolicy.OneMerge w = wrapOneMerge(merge);
                CheckPreserved(merge, w);
                wrapped.Add(w);
            }
        }

        return wrapped;
    }
}
