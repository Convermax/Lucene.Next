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
    public static readonly int DefaultMinMergeDocs = 1000;
    /// <summary>
    /// Sole constructor, setting all settings to their defaults.
    /// </summary>
    public LogDocMergePolicy()
    {
        minMergeSize = DefaultMinMergeDocs;
        // maxMergeSize(ForForcedMerge) are never used by LogDocMergePolicy; set
        // it to long.MaxValue to disable it
        maxMergeSize = long.MaxValue;
        maxMergeSizeForForcedMerge = long.MaxValue;
    }

    protected internal override long GetSize(SegmentCommitInfo info, IMergeContext mergeContext)
    {
        return GetSizeDocs(info, mergeContext);
    }

    public override SizeUnit SizeUnit => SizeUnit.Docs;

    /// <summary>
    /// Gets or sets the minimum size for the lowest level segments. Any segments below this size are
    /// candidates for full-flush merges and merged more aggressively in order to avoid having a long
    /// tail of small segments. Large values of this parameter increase the merging cost during
    /// indexing if you flush small segments.
    /// </summary>
    /// <seealso cref="MinMergeDocs">*</seealso>
    public virtual int MinMergeDocs
    {
        get => (int)minMergeSize;
        set => minMergeSize = value;
    }
}
