using Lucene.Store;
using Lucene.Util;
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

namespace Lucene.Index;
internal class MultiIndexMergeScheduler : MergeScheduler
{
    private readonly Lucene.Store.Directory directory;
    private readonly CombinedMergeScheduler combinedMergeScheduler;
    private readonly bool manageSingleton;
    /// <summary>
    /// The main MultiIndexMergeScheduler constructor -- use this one.
    /// </summary>
    public MultiIndexMergeScheduler(Lucene.Store.Directory directory)
    {
        this.directory = directory;
        this.combinedMergeScheduler = CombinedMergeScheduler.AcquireSingleton();
        this.manageSingleton = true;
    }

    /// <summary>
    /// Alternate MultiIndexMergeScheduler constructor for unit testing. Does not close() the CMS.
    /// </summary>
    internal MultiIndexMergeScheduler(Lucene.Store.Directory directory, CombinedMergeScheduler combinedMergeScheduler)
    {
        this.directory = directory;
        this.combinedMergeScheduler = combinedMergeScheduler;
        this.manageSingleton = false;
    }

    public virtual Lucene.Store.Directory GetDirectory()
    {
        return directory;
    }

    public virtual CombinedMergeScheduler GetCombinedMergeScheduler()
    {
        return combinedMergeScheduler;
    }

    public override void Merge(MergeSource mergeSource, MergeTrigger trigger)
    {
        var taggedMergeSource = new CombinedMergeScheduler.TaggedMergeSource(mergeSource, this.directory);
        this.combinedMergeScheduler.Merge(taggedMergeSource, trigger);
    }

    public override Lucene.Store.Directory WrapForMerge(MergePolicy.OneMerge merge, Lucene.Store.Directory @in)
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
    /// CombinedMergeScheduler is used internally by MultiIndexMergeScheduler to balance resources
    /// across multiple indices. Normally you don't need to use this.
    /// 
    /// <p>For testing purposes, or if partitioning of tenants into groups is needed for some reason, a
    /// CombinedMergeScheduler can be provided to the MultiIndexMergeScheduler constructor.
    /// 
    /// <p>CombinedMergeScheduler should <b><i>not</i></b> be passed directly to IndexWriter.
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
        internal class TaggedMergeSource : MergeScheduler.MergeSource
        {
            private readonly MergeScheduler.MergeSource @in;
            private readonly Lucene.Store.Directory directory;
            internal TaggedMergeSource(MergeScheduler.MergeSource @in, Lucene.Store.Directory directory)
            {
                this.@in = @in;
                this.directory = directory;
            }

            public virtual Lucene.Store.Directory GetDirectory()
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

        public virtual void Sync(Lucene.Store.Directory directory)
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
                            if (t.IsAlive() && t != Thread.CurrentThread && t.mergeSource is TaggedMergeSource && ((TaggedMergeSource)(t.mergeSource)).GetDirectory().Equals(directory))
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