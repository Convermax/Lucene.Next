using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// A wrapper for <see cref="MergePolicy"/> instances.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class FilterMergePolicy : MergePolicy, IUnwrappable<MergePolicy>
{
    /// <summary>
    /// The wrapped <see cref="MergePolicy"/>.
    /// </summary>
    protected readonly MergePolicy @in;
    /// <summary>
    /// Creates a new filter merge policy instance wrapping another.
    /// </summary>
    /// <param name="in">the wrapped <see cref="MergePolicy"/></param>
    public FilterMergePolicy(MergePolicy @in)
    {
        this.@in = @in;
    }

    public override MergePolicy.MergeSpecification FindMerges(MergeTrigger? mergeTrigger, SegmentInfos segmentInfos, IMergeContext mergeContext)
    {
        return @in.FindMerges(mergeTrigger, segmentInfos, mergeContext);
    }

    public override MergePolicy.MergeSpecification FindMerges(params CodecReader[] readers)
    {
        return @in.FindMerges(readers);
    }

    public override MergePolicy.MergeSpecification FindForcedMerges(SegmentInfos segmentInfos, int maxSegmentCount, IDictionary<SegmentCommitInfo, bool> segmentsToMerge, IMergeContext mergeContext)
    {
        return @in.FindForcedMerges(segmentInfos, maxSegmentCount, segmentsToMerge, mergeContext);
    }

    public override MergePolicy.MergeSpecification FindForcedDeletesMerges(SegmentInfos segmentInfos, IMergeContext mergeContext)
    {
        return @in.FindForcedDeletesMerges(segmentInfos, mergeContext);
    }

    public override MergePolicy.MergeSpecification FindFullFlushMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, IMergeContext mergeContext)
    {
        return @in.FindFullFlushMerges(mergeTrigger, segmentInfos, mergeContext);
    }

    protected internal override long Size(SegmentCommitInfo info, IMergeContext context)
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
