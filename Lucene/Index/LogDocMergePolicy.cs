namespace Lucene.Index;

/// <summary>
/// This is a <see cref="LogMergePolicy"/> that measures size of a segment as the number of documents (not
/// taking deletions into account).
/// </summary>
public class LogDocMergePolicy : LogMergePolicy
{
    /// <summary>
    /// Default minimum segment size. See <c>SetMinMergeDocs</c>.
    /// </summary>
    public static readonly int DEFAULT_MIN_MERGE_DOCS = 1000;
    /// <summary>
    /// Sole constructor, setting all settings to their defaults.
    /// </summary>
    public LogDocMergePolicy()
    {
        minMergeSize = DEFAULT_MIN_MERGE_DOCS;
        // maxMergeSize(ForForcedMerge) are never used by LogDocMergePolicy; set
        // it to long.MaxValue to disable it
        maxMergeSize = long.MaxValue;
        maxMergeSizeForForcedMerge = long.MaxValue;
    }

    protected internal override long Size(SegmentCommitInfo info, IMergeContext mergeContext)
    {
        return SizeDocs(info, mergeContext);
    }

    public override SizeUnit GetSizeUnit()
    {
        return SizeUnit.DOCS;
    }

    /// <summary>
    /// Sets the minimum size for the lowest level segments. Any segments below this size are
    /// candidates for full-flush merges and merged more aggressively in order to avoid having a long
    /// tail of small segments. Large values of this parameter increase the merging cost during
    /// indexing if you flush small segments.
    /// </summary>
    public virtual void SetMinMergeDocs(int minMergeDocs)
    {
        minMergeSize = minMergeDocs;
    }

    /// <summary>
    /// Get the minimum size for a segment to remain un-merged.
    /// </summary>
    /// <seealso cref="SetMinMergeDocs">*</seealso>
    public virtual int GetMinMergeDocs()
    {
        return (int)minMergeSize;
    }
}
