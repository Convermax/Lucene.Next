namespace Lucene.Index;

/// <summary>
/// MergeTrigger is passed to <c>MergePolicy.FindMerges(MergeTrigger, SegmentInfos, MergeContext)</c> to indicate the event that triggered the merge.
/// </summary>
public enum MergeTrigger
{
    /// <summary>
    /// Merge was triggered by a segment flush.
    /// </summary>
    SEGMENT_FLUSH,
    /// <summary>
    /// Merge was triggered by a full flush. Full flushes can be caused by a commit, NRT reader reopen
    /// or a close call on the index writer.
    /// </summary>
    FULL_FLUSH,
    /// <summary>
    /// Merge has been triggered explicitly by the user.
    /// </summary>
    EXPLICIT,
    /// <summary>
    /// Merge was triggered by a successfully finished merge.
    /// </summary>
    MERGE_FINISHED,
    /// <summary>
    /// Merge was triggered by a closing IndexWriter.
    /// </summary>
    CLOSING,
    /// <summary>
    /// Merge was triggered on commit.
    /// </summary>
    COMMIT,
    /// <summary>
    /// Merge was triggered on opening NRT readers.
    /// </summary>
    GET_READER,
    /// <summary>
    /// Merge was triggered by an <see cref="IndexWriter.AddIndexes(CodecReader[])"/> operation
    /// </summary>
    ADD_INDEXES
}
