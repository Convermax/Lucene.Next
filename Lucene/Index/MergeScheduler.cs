using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// Expert: <see cref="IndexWriter"/> uses an instance implementing this interface to execute the merges
/// selected by a <see cref="MergePolicy"/>. The default MergeScheduler is <see cref="ConcurrentMergeScheduler"/>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class MergeScheduler : IDisposable
{
    private readonly ExecutorService executor = new SameThreadExecutorService();
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected MergeScheduler()
    {
    }

    /// <summary>
    /// Run the merges provided by <c>MergeSource.GetNextMerge()</c>.
    /// </summary>
    /// <param name="mergeSource">the <see cref="IndexWriter"/> to obtain the merges from.</param>
    /// <param name="trigger">the <see cref="MergeTrigger"/> that caused this merge to happen</param>
    public abstract void Merge(IMergeSource mergeSource, MergeTrigger trigger);
    /// <summary>
    /// Wraps the incoming <see cref="Lucene.Store.Directory"/> so that we can merge-throttle it using <see cref="Lucene.Store.RateLimitedIndexOutput"/>.
    /// </summary>
    public virtual Directory WrapForMerge(MergePolicy.OneMerge merge, Directory @in)
    {
        // A no-op by default.
        return @in;
    }

    /// <summary>
    /// Provides an executor for parallelism during a single merge operation. By default, the method
    /// returns a <see cref="SameThreadExecutorService"/> where all intra-merge actions occur in their
    /// calling thread.
    /// </summary>
    public virtual Executor GetIntraMergeExecutor(MergePolicy.OneMerge merge)
    {
        return executor;
    }

    /// <summary>
    /// Close this MergeScheduler.
    /// </summary>
    public virtual void Dispose()
    {
        executor.Shutdown();
    }

    /// <summary>
    /// For messages about merge scheduling
    /// </summary>
    protected InfoStream infoStream;
    /// <summary>
    /// IndexWriter calls this on init.
    /// </summary>
    internal virtual void Initialize(InfoStream infoStream, Directory directory)
    {
        this.infoStream = infoStream;
    }

    /// <summary>
    /// Returns true if infoStream messages are enabled. This method is usually used in conjunction
    /// with <see cref="Message(string)"/>:
    ///
    /// <code>
    /// if (verbose()) {
    ///   message(&quot;your message&quot;);
    /// }
    /// </code>
    /// </summary>
    internal virtual bool Verbose()
    {
        return infoStream != null && infoStream.IsEnabled("MS");
    }

    /// <summary>
    /// Outputs the given message - this method assumes <see cref="Verbose()"/> was called and returned
    /// true.
    /// </summary>
    internal virtual void Message(string message)
    {
        infoStream.Message("MS", message);
    }

    /// <summary>
    /// Provides access to new merges and executes the actual merge
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public interface IMergeSource
    {
        /// <summary>
        /// The <see cref="MergeScheduler"/> calls this method to retrieve the next merge requested by the
        /// MergePolicy
        /// </summary>
        MergePolicy.OneMerge GetNextMerge();
        /// <summary>
        /// Does finishing for a merge.
        /// </summary>
        void OnMergeFinished(MergePolicy.OneMerge merge);
        /// <summary>
        /// Expert: returns true if there are merges waiting to be scheduled.
        /// </summary>
        bool HasPendingMerges();
        /// <summary>
        /// Merges the indicated segments, replacing them in the stack with a single segment.
        /// </summary>
        void Merge(MergePolicy.OneMerge merge);
    }
}
