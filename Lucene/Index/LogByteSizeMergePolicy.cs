namespace Lucene.Index;

/// <summary>
/// This is a <see cref="LogMergePolicy"/> that measures size of a segment as the total byte size of the
/// segment's files.
/// </summary>
public class LogByteSizeMergePolicy : LogMergePolicy
{
    /// <summary>
    /// Default minimum segment size. See <c>SetMinMergeMB</c>.
    /// </summary>
    public static readonly double DefaultMinMergeMb = 16;
    /// <summary>
    /// Default maximum segment size. A segment of this size or larger will never be merged. See
    /// <c>SetMaxMergeMB</c>.
    /// </summary>
    public static readonly double DefaultMaxMergeMb = 2048;
    /// <summary>
    /// Default maximum segment size. A segment of this size or larger will never be merged during
    /// forceMerge. See <c>SetMaxMergeMBForForceMerge</c>.
    /// </summary>
    public static readonly double DefaultMaxMergeMbForForcedMerge = long.MaxValue;
    /// <summary>
    /// Sole constructor, setting all settings to their defaults.
    /// </summary>
    public LogByteSizeMergePolicy()
    {
        minMergeSize = (long)(DefaultMinMergeMb * 1024 * 1024);
        maxMergeSize = (long)(DefaultMaxMergeMb * 1024 * 1024);
        // NOTE: in Java, if you cast a too-large double to long, as we are doing here, then it becomes
        // long.MaxValue
        maxMergeSizeForForcedMerge = (long)(DefaultMaxMergeMbForForcedMerge * 1024 * 1024);
    }

    protected internal override long GetSize(SegmentCommitInfo info, IMergeContext mergeContext)
    {
        return GetSizeBytes(info, mergeContext);
    }

    /// <summary>
    /// <para>
    /// Determines the largest segment (measured by total byte size of the segment's files, in MB) that
    /// may be merged with other segments. Small values (e.g., less than 50 MB) are best for
    /// interactive indexing, as this limits the length of pauses while indexing to a few seconds.
    /// Larger values are best for batched indexing and speedier searches.
    /// </para>
    /// <para>
    /// Note that <c>SetMaxMergeDocs</c> is also used to check whether a segment is too large for
    /// merging (it's either or).
    /// </para>
    /// </summary>
    public virtual double MaxMergeMB
    {
        get => ((double)maxMergeSize) / 1024 / 1024;
        set => maxMergeSize = (long)(value * 1024 * 1024);
    }

    /// <summary>
    /// Determines the largest segment (measured by total byte size of the segment's files, in MB) that
    /// may be merged with other segments during forceMerge. Setting it low will leave the index with
    /// more than 1 segment, even if <see cref="IndexWriter.ForceMerge(int)"/> is called.
    /// </summary>
    public virtual double MaxMergeMBForForcedMerge
    {
        get => ((double)maxMergeSizeForForcedMerge) / 1024 / 1024;
        set => maxMergeSizeForForcedMerge = (long)(value * 1024 * 1024);
    }

    /// <summary>
    /// Gets or sets the minimum size for the lowest level segments. Any segments below this size are
    /// candidates for full-flush merges and be merged more aggressively in order to avoid having a
    /// long tail of small segments. Large values of this parameter increase the merging cost during
    /// indexing if you flush small segments.
    /// </summary>
    /// <seealso cref="MinMergeMB">*</seealso>
    public virtual double MinMergeMB
    {
        get => ((double)minMergeSize) / 1024 / 1024;
        set => minMergeSize = (long)(value * 1024 * 1024);
    }
}
