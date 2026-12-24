using Lucene.Index;

namespace Lucene.Tests.Index;

public sealed class ForceMergePolicy : FilterMergePolicy
{
    /// <summary>
    /// Create a new {@code ForceMergePolicy} around the given {@code MergePolicy}
    /// </summary>
    public ForceMergePolicy(MergePolicy @in) : base(@in)
    {
    }

    public override Lucene.Index.MergePolicy.MergeSpecification FindMerges(MergeTrigger? mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
    {
        return null;
    }
}
