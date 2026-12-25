using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// A <see cref="MergePolicy"/> which never returns merges to execute. Use it if you want to prevent
/// segment merges.
/// </summary>
public sealed class NoMergePolicy : MergePolicy
{
    /// <summary>
    /// Singleton instance.
    /// </summary>
    public static readonly MergePolicy Instance = new NoMergePolicy();
    private NoMergePolicy() : base()
    {
    }

    public override MergePolicy.MergeSpecification FindMerges(MergeTrigger? mergeTrigger, SegmentInfos segmentInfos, IMergeContext mergeContext)
    {
        return null;
    }

    public override MergePolicy.MergeSpecification FindMerges(params CodecReader[] readers)
    {
        // addIndexes(CodecReader...) now uses MergePolicy and MergeScheduler to add
        // provided readers (LUCENE-10216). We retain the default behavior here to enable
        // addIndexes for consumers like IndexRearranger.
        // This does not merge existing segments, but uses SegmentMerger to add
        // new incoming readers to the index.
        return base.FindMerges(readers);
    }

    public override MergePolicy.MergeSpecification FindForcedMerges(SegmentInfos segmentInfos, int maxSegmentCount, IDictionary<SegmentCommitInfo, bool> segmentsToMerge, IMergeContext mergeContext)
    {
        return null;
    }

    public override MergePolicy.MergeSpecification FindForcedDeletesMerges(SegmentInfos segmentInfos, IMergeContext mergeContext)
    {
        return null;
    }

    public override MergePolicy.MergeSpecification FindFullFlushMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, IMergeContext mergeContext)
    {
        return null;
    }

    protected internal override long Size(SegmentCommitInfo info, IMergeContext context)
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
