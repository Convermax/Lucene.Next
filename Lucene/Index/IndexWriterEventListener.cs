namespace Lucene.Index;

/// <summary>
/// A callback event listener for recording key events happened inside IndexWriter
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public interface IIndexWriterEventListener
{
    /// <summary>
    /// A no-op listener that helps to save null checks
    /// </summary>
    internal static IIndexWriterEventListener NO_OP_LISTENER = new AnonymousIndexWriterEventListener();
    class AnonymousIndexWriterEventListener : IIndexWriterEventListener
    {
        public virtual void BeginMergeOnFullFlush(MergePolicy.MergeSpecification merge) { }
        public virtual void EndMergeOnFullFlush(MergePolicy.MergeSpecification merge) { }
    }

    /// <summary>
    /// Invoked at the start of merge on commit
    /// </summary>
    /// <param name = "merge">specification to be tracked</param>
    void BeginMergeOnFullFlush(MergePolicy.MergeSpecification merge);
    /// <summary>
    /// Invoked at the end of merge on commit, due to either merge completed, or merge timed out
    /// according to <see cref="IndexWriterConfig.SetMaxFullFlushMergeWaitMillis(long)"/>
    /// </summary>
    /// <param name="merge">specification to be tracked</param>
    void EndMergeOnFullFlush(MergePolicy.MergeSpecification merge);
}
