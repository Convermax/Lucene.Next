using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// <para>
/// Multi-index or multi-tenant merge scheduling.
/// </para>
/// <para>
/// MultiIndexMergeScheduler builds on existing functionality in ConcurrentMergeScheduler by
/// automatically tracking merge sources and merge threads and the index Directory that each applies
/// to, and then shunting all of them into a single ConcurrentMergeScheduler instance.
/// </para>
/// <para>
/// The multi-tenant merge scheduling can be used easily by creating a MultiIndexMergeScheduler
/// instance for each index and then using each instance normally, the same way you would use a lone
/// ConcurrentMergeScheduler.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
internal class MultiIndexMergeScheduler : MergeScheduler
{
    private readonly Directory directory;
    private readonly CombinedMergeScheduler combinedMergeScheduler;
    private readonly bool manageSingleton;
    /// <summary>
    /// The main MultiIndexMergeScheduler constructor -- use this one.
    /// </summary>
    public MultiIndexMergeScheduler(Directory directory)
    {
        this.directory = directory;
        this.combinedMergeScheduler = CombinedMergeScheduler.AcquireSingleton();
        this.manageSingleton = true;
    }

    /// <summary>
    /// Alternate MultiIndexMergeScheduler constructor for unit testing. Does not close() the CMS.
    /// </summary>
    internal MultiIndexMergeScheduler(Directory directory, CombinedMergeScheduler combinedMergeScheduler)
    {
        this.directory = directory;
        this.combinedMergeScheduler = combinedMergeScheduler;
        this.manageSingleton = false;
    }

    public virtual Directory GetDirectory()
    {
        return directory;
    }

    public virtual CombinedMergeScheduler GetCombinedMergeScheduler()
    {
        return combinedMergeScheduler;
    }

    public override void Merge(IMergeSource mergeSource, MergeTrigger trigger)
    {
        var taggedMergeSource = new CombinedMergeScheduler.TaggedMergeSource(mergeSource, this.directory);
        this.combinedMergeScheduler.Merge(taggedMergeSource, trigger);
    }

    public override Directory WrapForMerge(MergePolicy.OneMerge merge, Directory @in)
    {
        return this.combinedMergeScheduler.WrapForMerge(merge, @in);
    }

    /// <summary>
    /// Close this scheduler for one directory/index. Called automatically by IndexWriter.
    /// </summary>
    public override void Dispose()
    {
        this.combinedMergeScheduler.Sync(this.directory);
        if (this.manageSingleton)
        {
            CombinedMergeScheduler.ReleaseSingleton();
        }
    }

    // We created this method because we cannot easily override the initialize() method
    // in ConcurrentMergeScheduler. We don't need the initDynamicDefaults() part in the
    // initialize() method, and only need the setInfoStream().
    public virtual void SetInfoStream(InfoStream infoStream)
    {
        this.combinedMergeScheduler.SetInfoStream(infoStream);
    }

    /// <summary>
    /// <para>
    /// CombinedMergeScheduler is used internally by MultiIndexMergeScheduler to balance resources
    /// across multiple indices. Normally you don't need to use this.
    /// </para>
    /// <para>
    /// For testing purposes, or if partitioning of tenants into groups is needed for some reason, a
    /// CombinedMergeScheduler can be provided to the MultiIndexMergeScheduler constructor.
    /// </para>
    /// <para>
    /// CombinedMergeScheduler should <b><i>not</i></b> be passed directly to IndexWriter.
    /// </para>
    /// </summary>
    internal class CombinedMergeScheduler : ConcurrentMergeScheduler
    {
        private static CombinedMergeScheduler singleton = null;
        private static int singletonRefCount = 0;
        internal static CombinedMergeScheduler AcquireSingleton()
        {
            lock (typeof(CombinedMergeScheduler))
            {
                if (singleton == null)
                {
                    singleton = new CombinedMergeScheduler();
                }

                singletonRefCount++;
                return singleton;
            }
        }

        internal static void ReleaseSingleton()
        {
            lock (typeof(CombinedMergeScheduler))
            {
                if (singletonRefCount < 1)
                {
                    throw new InvalidOperationException("decrementSingletonReference() called too many times");
                }

                singletonRefCount--;
                if (singletonRefCount == 0)
                {
                    singleton.Dispose();
                    singleton = null;
                }
            }
        }

        public static CombinedMergeScheduler PeekSingleton()
        {
            lock (typeof(CombinedMergeScheduler))
            {
                return singleton;
            }
        }

        // A filter pattern
        internal class TaggedMergeSource : MergeScheduler.IMergeSource
        {
            private readonly MergeScheduler.IMergeSource @in;
            private readonly Directory directory;
            internal TaggedMergeSource(MergeScheduler.IMergeSource @in, Directory directory)
            {
                this.@in = @in;
                this.directory = directory;
            }

            public virtual Directory GetDirectory()
            {
                return this.directory;
            }

            public virtual MergePolicy.OneMerge GetNextMerge()
            {
                return this.@in.GetNextMerge();
            }

            public virtual void OnMergeFinished(MergePolicy.OneMerge merge)
            {
                this.@in.OnMergeFinished(merge);
            }

            public virtual bool HasPendingMerges()
            {
                return this.@in.HasPendingMerges();
            }

            public virtual void Merge(MergePolicy.OneMerge merge)
            {
                this.@in.Merge(merge);
            }
        }

        public virtual void SetInfoStream(InfoStream infoStream)
        {
            this.infoStream = infoStream;
        }

        public virtual void Sync(Directory directory)
        {
            bool interrupted = false;
            try
            {
                while (true)
                {
                    MergeThread toSync = null;
                    lock (this)
                    {
                        foreach (MergeThread t in this.mergeThreads)
                        {
                            // In case a merge thread is calling us, don't try to sync on
                            // itself, since that will never finish!
                            if (t.IsAlive() && t != Thread.CurrentThread && t.mergeSource is TaggedMergeSource && ((TaggedMergeSource)t.mergeSource).GetDirectory().Equals(directory))
                            {
                                toSync = t;
                                break;
                            }
                        }
                    }

                    if (toSync != null)
                    {
                        try
                        {
                            toSync.Join();
                        }
                        catch (System.Threading.ThreadInterruptedException)
                        {
                            // ignore this Exception, we will retry until all threads are dead
                            interrupted = true;
                        }
                    }
                    else
                    {
                        break;
                    }
                }
            }
            finally
            {
                // finally, restore interrupt status:
                if (interrupted)
                {
                    Thread.CurrentThread.Interrupt();
                }
            }
        }
    }
}
