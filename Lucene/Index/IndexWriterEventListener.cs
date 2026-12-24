namespace Lucene.Index;

public interface IndexWriterEventListener
{
    /// <summary>
    /// A no-op listener that helps to save null checks
    /// </summary>
    internal static IndexWriterEventListener NO_OP_LISTENER = new AnonymousIndexWriterEventListener();
    class AnonymousIndexWriterEventListener : IndexWriterEventListener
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
    /// according to {@link IndexWriterConfig#setMaxFullFlushMergeWaitMillis(long)}
    /// </summary>
    /// <param name = "merge">specification to be tracked</param>
    void EndMergeOnFullFlush(MergePolicy.MergeSpecification merge);
}
