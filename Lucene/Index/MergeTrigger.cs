namespace Lucene.Index;

/// <summary>
/// MergeTrigger is passed to <c>MergePolicy.FindMerges(MergeTrigger, SegmentInfos, MergeContext)</c> to indicate the event that triggered the merge.
/// </summary>
public enum MergeTrigger
{
    /// <summary>
    /// Merge was triggered by a segment flush.
    /// </summary>
    SegmentFlush,
    /// <summary>
    /// Merge was triggered by a full flush. Full flushes can be caused by a commit, NRT reader reopen
    /// or a close call on the index writer.
    /// </summary>
    FullFlush,
    /// <summary>
    /// Merge has been triggered explicitly by the user.
    /// </summary>
    Explicit,
    /// <summary>
    /// Merge was triggered by a successfully finished merge.
    /// </summary>
    MergeFinished,
    /// <summary>
    /// Merge was triggered by a closing IndexWriter.
    /// </summary>
    Closing,
    /// <summary>
    /// Merge was triggered on commit.
    /// </summary>
    Commit,
    /// <summary>
    /// Merge was triggered on opening NRT readers.
    /// </summary>
    GetReader,
    /// <summary>
    /// Merge was triggered by an <see cref="IndexWriter.AddIndexes(CodecReader[])"/> operation
    /// </summary>
    AddIndexes
}
