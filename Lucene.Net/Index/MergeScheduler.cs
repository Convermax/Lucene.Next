using static Org.Apache.Lucene.Index.MergePolicy;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Index;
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
    /// Run the merges provided by {@link MergeSource#getNextMerge()}.
    /// </summary>
    /// <param name = "mergeSource">the {@link IndexWriter} to obtain the merges from.</param>
    /// <param name = "trigger">the {@link MergeTrigger} that caused this merge to happen</param>
    public abstract void Merge(MergeSource mergeSource, MergeTrigger trigger);
    /// <summary>
    /// Wraps the incoming {@link Directory} so that we can merge-throttle it using {@link
    /// RateLimitedIndexOutput}.
    /// </summary>
    public virtual Org.Apache.Lucene.Store.Directory WrapForMerge(Org.Apache.Lucene.Index.MergePolicy.OneMerge merge, Org.Apache.Lucene.Store.Directory @in)
    {
        // A no-op by default.
        return @in;
    }

    /// <summary>
    /// Provides an executor for parallelism during a single merge operation. By default, the method
    /// returns a {@link SameThreadExecutorService} where all intra-merge actions occur in their
    /// calling thread.
    /// </summary>
    public virtual Executor GetIntraMergeExecutor(Org.Apache.Lucene.Index.MergePolicy.OneMerge merge)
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
    internal virtual void Initialize(InfoStream infoStream, Org.Apache.Lucene.Store.Directory directory)
    {
        this.infoStream = infoStream;
    }

    /// <summary>
    /// Returns true if infoStream messages are enabled. This method is usually used in conjunction
    /// with {@link #message(String)}:
    /// 
    /// <pre class="prettyprint">
    /// if (verbose()) {
    ///   message(&quot;your message&quot;);
    /// }
    /// </pre>
    /// </summary>
    protected virtual bool Verbose()
    {
        return infoStream != null && infoStream.IsEnabled("MS");
    }

    /// <summary>
    /// Outputs the given message - this method assumes {@link #verbose()} was called and returned
    /// true.
    /// </summary>
    protected virtual void Message(string message)
    {
        infoStream.Message("MS", message);
    }

    /// <summary>
    /// Provides access to new merges and executes the actual merge
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public interface MergeSource
    {
        /// <summary>
        /// The {@link MergeScheduler} calls this method to retrieve the next merge requested by the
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