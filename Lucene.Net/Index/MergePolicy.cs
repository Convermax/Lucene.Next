using Org.Apache.Lucene.Document;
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
public abstract class MergePolicy
{
    /// <summary>
    /// Progress and state for an executing merge. This class encapsulates the logic to pause and
    /// resume the merge thread or to abort the merge entirely.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public class OneMergeProgress
    {
        /// <summary>
        /// Reason for pausing the merge thread.
        /// </summary>
        public enum PauseReason
        {
            /// <summary>
            /// Stopped (because of throughput rate set to 0, typically).
            /// </summary>
            STOPPED,
            /// <summary>
            /// Temporarily paused because of exceeded throughput rate.
            /// </summary>
            PAUSED,
            /// <summary>
            /// Other reason.
            /// </summary>
            OTHER
        }

        private readonly ReentrantLock pauseLock = new ReentrantLock();
        private readonly Condition pausing = pauseLock.NewCondition();
        /// <summary>
        /// Pause times (in nanoseconds) for each {@link PauseReason}.
        /// </summary>
        private readonly EnumMap<PauseReason, AtomicInt64> pauseTimesNS;
        private volatile bool aborted;
        /// <summary>
        /// This field is for sanity-check purposes only. Only the same thread that invoked {@link
        /// OneMerge#mergeInit()} is permitted to be calling {@link #pauseNanos}. This is always verified
        /// at runtime.
        /// </summary>
        private ThreadWrapper owner;
        /// <summary>
        /// Creates a new merge progress info.
        /// </summary>
        public OneMergeProgress()
        {
            // Place all the pause reasons in there immediately so that we can simply update values.
            pauseTimesNS = new EnumMap(typeof(PauseReason));
            foreach (PauseReason p in PauseReason.Values())
            {
                pauseTimesNS.Put(p, new AtomicInt64());
            }
        }

        /// <summary>
        /// Abort the merge this progress tracks at the next possible moment.
        /// </summary>
        public virtual void Abort()
        {
            aborted = true;
            // wakeup any paused merge thread.
            Wakeup();
        }

        /// <summary>
        /// Return the aborted state of this merge.
        /// </summary>
        public virtual bool IsAborted()
        {
            return aborted;
        }

        /// <summary>
        /// Pauses the calling thread for at least <code>pauseNanos</code> nanoseconds unless the merge
        /// is aborted or the external condition returns <code>false</code>, in which case control
        /// returns immediately.
        /// 
        /// <p>The external condition is required so that other threads can terminate the pausing
        /// immediately, before <code>pauseNanos</code> expires. We can't rely on just {@link
        /// Condition#awaitNanos(long)} alone because it can return due to spurious wakeups too.
        /// </summary>
        /// <param name = "condition">The pause condition that should return false if immediate return from this
        ///     method is needed. Other threads can wake up any sleeping thread by calling {@link
        ///     #wakeup}, but it'd fall to sleep for the remainder of the requested time if this
        ///     condition</param>
        public virtual void PauseNanos(long pauseNanos, PauseReason reason, Func<boolean> condition)
        {
            long start = System.NanoTime();
            AtomicInt64 timeUpdate = pauseTimesNS[reason];
            pauseLock.Lock();
            try
            {
                while (pauseNanos > 0 && !aborted && condition.GetAsBoolean())
                {
                    pauseNanos = pausing.AwaitNanos(pauseNanos);
                }
            }
            finally
            {
                pauseLock.Unlock();
                timeUpdate.AddAndGet(System.NanoTime() - start);
            }
        }

        /// <summary>
        /// Request a wakeup for any threads stalled in {@link #pauseNanos}.
        /// </summary>
        public virtual void Wakeup()
        {
            pauseLock.Lock();
            try
            {
                pausing.SignalAll();
            }
            finally
            {
                pauseLock.Unlock();
            }
        }

        /// <summary>
        /// Returns pause reasons and associated times in nanoseconds.
        /// </summary>
        public virtual Dictionary<PauseReason, long> GetPauseTimes()
        {
            HashSet<Entry<PauseReason, AtomicInt64>> entries = pauseTimesNS.EntrySet();
            return entries.Stream().Collect(Collectors.ToMap(Entry.GetKey(), ((e) => e.GetValue().Get())));
        }

        internal void SetMergeThread(ThreadWrapper owner)
        {
            if (!(this.owner == null))
                Debug.Fail("this.owner==null");
            this.owner = owner;
        }
    }

    /// <summary>
    /// OneMerge provides the information necessary to perform an individual primitive merge operation,
    /// resulting in a single new segment. The merge spec includes the subset of segments to be merged
    /// as well as whether the new segment should use the compound file format.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public class OneMerge
    {
        private readonly CompletableFuture<bool> mergeCompleted = new CompletableFuture();
        // used by IndexWriter
        internal SegmentCommitInfo info;
        // used by IndexWriter
        internal bool registerDone;
        // used by IndexWriter
        internal long mergeGen;
        // used by IndexWriter
        internal bool isExternal;
        // used by IndexWriter
        internal int maxNumSegments = -1;
        // used by IndexWriter to drop readers while closing
        internal bool usesPooledReaders;
        /// <summary>
        /// Estimated size in bytes of the merged segment.
        /// </summary>
         // used by IndexWriter
        public volatile long estimatedMergeBytes;
        // Sum of sizeInBytes of all SegmentInfos; set by IW.mergeInit
        internal volatile long totalMergeBytes;
        // used by IndexWriter
        private IList<MergeReader> mergeReaders;
        /// <summary>
        /// Segments to be merged.
        /// </summary>
        public readonly IList<SegmentCommitInfo> segments;
        /// <summary>
        /// Control used to pause/stop/resume the merge thread.
        /// </summary>
        private readonly Org.Apache.Lucene.Index.MergePolicy.OneMergeProgress mergeProgress;
        internal volatile long mergeStartNS = -1;
        /// <summary>
        /// Total number of documents in segments to be merged, not accounting for deletions.
        /// </summary>
        internal readonly int totalMaxDoc;
        internal Exception error;
        /// <summary>
        /// Sole constructor.
        /// </summary>
        /// <param name = "segments">List of {@link SegmentCommitInfo}s to be merged.</param>
        public OneMerge(IList<SegmentCommitInfo> segments)
        {
            if (segments.IsEmpty())
            {
                throw new Exception("segments must include at least one segment");
            }

            // clone the list, as the in list may be based off original SegmentInfos and may be modified
            this.segments = List.CopyOf(segments);
            totalMaxDoc = segments.Stream().MapToInt(((i) => i.info.MaxDoc())).Sum();
            mergeProgress = new Org.Apache.Lucene.Index.MergePolicy.OneMergeProgress();
            mergeReaders = List.Of();
            usesPooledReaders = true;
        }

        /// <summary>
        /// Create a OneMerge directly from CodecReaders. Used to merge incoming readers in {@link
        /// IndexWriter#addIndexes(CodecReader...)}. This OneMerge works directly on readers and has an
        /// empty segments list.
        /// </summary>
        /// <param name = "codecReaders">Codec readers to merge</param>
        public OneMerge(params CodecReader[] codecReaders)
        {
            IList<MergeReader> readers = new List(codecReaders.Length);
            int totalDocs = 0;
            foreach (CodecReader r in codecReaders)
            {
                readers.Add(new MergeReader(r, r.GetLiveDocs()));
                totalDocs += r.NumDocs();
            }

            mergeReaders = List.CopyOf(readers);
            segments = List.Of();
            totalMaxDoc = totalDocs;
            mergeProgress = new Org.Apache.Lucene.Index.MergePolicy.OneMergeProgress();
            usesPooledReaders = false;
        }

        /// <summary>
        /// Constructor for wrapping.
        /// </summary>
        protected OneMerge(Org.Apache.Lucene.Index.MergePolicy.OneMerge oneMerge)
        {
            this.segments = oneMerge.segments;
            this.mergeReaders = oneMerge.mergeReaders;
            this.totalMaxDoc = oneMerge.totalMaxDoc;
            this.mergeProgress = new Org.Apache.Lucene.Index.MergePolicy.OneMergeProgress();
            this.usesPooledReaders = oneMerge.usesPooledReaders;
        }

        /// <summary>
        /// Called by {@link IndexWriter} after the merge started and from the thread that will be
        /// executing the merge.
        /// </summary>
        public virtual void MergeInit()
        {
            mergeProgress.SetMergeThread(Thread.CurrentThread());
        }

        /// <summary>
        /// Called by {@link IndexWriter} after the merge is done and all readers have been closed.
        /// </summary>
        /// <param name = "success">true iff the merge finished successfully i.e. was committed</param>
        /// <param name = "segmentDropped">true iff the merged segment was dropped since it was fully deleted</param>
        public virtual void MergeFinished(bool success, bool segmentDropped)
        {
        }

        /// <summary>
        /// Closes this merge and releases all merge readers
        /// </summary>
        internal void Dispose(bool success, bool segmentDropped, IOConsumer<MergeReader> readerConsumer)
        {
            // this method is final to ensure we never miss a super call to clean up and finish the merge
            if (mergeCompleted.Complete(success) == false)
            {
                throw new InvalidOperationException("merge has already finished");
            }

            try
            {
                MergeFinished(success, segmentDropped);
            }
            finally
            {
                IList<MergeReader> readers = mergeReaders;
                mergeReaders = List.Of();
                IOUtils.ApplyToAll(readers, readerConsumer);
            }
        }

        /// <summary>
        /// Wrap a reader prior to merging in order to add/remove fields or documents.
        /// 
        /// <p><b>NOTE:</b> It is illegal to reorder doc IDs here, use {@link
        /// #reorder(CodecReader,Directory,Executor)} instead.
        /// </summary>
        public virtual CodecReader WrapForMerge(CodecReader reader)
        {
            return reader;
        }

        /// <summary>
        /// Extend this method if you wish to renumber doc IDs. This method will be called when index
        /// sorting is disabled on a merged view of the {@link OneMerge}. A {@code null} return value
        /// indicates that doc IDs should not be reordered.
        /// 
        /// <p><b>NOTE:</b> Returning a non-null value here disables several optimizations and increases
        /// the merging overhead.
        /// </summary>
        /// <param name = "reader">The reader to reorder.</param>
        /// <param name = "dir">The {@link Directory} of the index, which may be used to create temporary files.</param>
        /// <param name = "executor">An executor that can be used to parallelize the reordering logic. May be
        ///     {@code null} if no concurrency is supported.</param>
        /// <remarks>@lucene.experimental</remarks>
        public virtual Org.Apache.Lucene.Index.Sorter.DocMap Reorder(CodecReader reader, Org.Apache.Lucene.Store.Directory dir, Executor executor)
        {
            return null;
        }

        /// <summary>
        /// Expert: Sets the {@link SegmentCommitInfo} of the merged segment. Allows sub-classes to e.g.
        /// {@link SegmentInfo#addDiagnostics(Map) add diagnostic} properties.
        /// </summary>
        public virtual void SetMergeInfo(SegmentCommitInfo info)
        {
            this.info = info;
        }

        /// <summary>
        /// Returns the {@link SegmentCommitInfo} for the merged segment, or null if it hasn't been set
        /// yet.
        /// </summary>
        public virtual SegmentCommitInfo GetMergeInfo()
        {
            return info;
        }

        /// <summary>
        /// Record that an exception occurred while executing this merge
        /// </summary>
        internal virtual void SetException(Exception error)
        {
            lock (this)
            {
                this.error = error;
            }
        }

        /// <summary>
        /// Retrieve previous exception set by {@link #setException}.
        /// </summary>
        internal virtual Exception GetException()
        {
            lock (this)
            {
                return error;
            }
        }

        /// <summary>
        /// Returns a readable description of the current merge state.
        /// </summary>
        public virtual string SegString()
        {
            StringBuilder b = new StringBuilder();
            int numSegments = segments.Count;
            for (int i = 0; i < numSegments; i++)
            {
                if (i > 0)
                {
                    b.Append(' ');
                }

                b.Append(segments[i].ToString());
            }

            if (info != null)
            {
                b.Append(" into ").Append(info.info.name);
            }

            if (maxNumSegments != -1)
            {
                b.Append(" [maxNumSegments=").Append(maxNumSegments).Append(']');
            }

            if (IsAborted())
            {
                b.Append(" [ABORTED]");
            }

            return b.ToString();
        }

        /// <summary>
        /// Returns the total size in bytes of this merge. Note that this does not indicate the size of
        /// the merged segment, but the input total size. This is only set once the merge is initialized
        /// by IndexWriter.
        /// </summary>
        public virtual long TotalBytesSize()
        {
            return totalMergeBytes;
        }

        /// <summary>
        /// Returns the total number of documents that are included with this merge. Note that this does
        /// not indicate the number of documents after the merge.
        /// </summary>
        public virtual int TotalNumDocs()
        {
            return totalMaxDoc;
        }

        /// <summary>
        /// Return {@link MergeInfo} describing this merge.
        /// </summary>
        public virtual MergeInfo GetStoreMergeInfo()
        {
            return new MergeInfo(totalMaxDoc, estimatedMergeBytes, isExternal, maxNumSegments);
        }

        /// <summary>
        /// Returns true if this merge was or should be aborted.
        /// </summary>
        public virtual bool IsAborted()
        {
            return mergeProgress.IsAborted();
        }

        /// <summary>
        /// Marks this merge as aborted. The merge thread should terminate at the soonest possible
        /// moment.
        /// </summary>
        public virtual void SetAborted()
        {
            this.mergeProgress.Abort();
        }

        /// <summary>
        /// Checks if merge has been aborted and throws a merge exception if so.
        /// </summary>
        public virtual void CheckAborted()
        {
            if (IsAborted())
            {
                throw new MergePolicy.MergeAbortedException("merge is aborted: " + SegString());
            }
        }

        /// <summary>
        /// Returns a {@link OneMergeProgress} instance for this merge, which provides statistics of the
        /// merge threads (run time vs. sleep time) if merging is throttled.
        /// </summary>
        public virtual Org.Apache.Lucene.Index.MergePolicy.OneMergeProgress GetMergeProgress()
        {
            return mergeProgress;
        }

        /// <summary>
        /// Waits for this merge to be completed
        /// </summary>
        /// <returns>true if the merge finished within the specified timeout</returns>
        internal virtual bool Await(long timeout, TimeUnit timeUnit)
        {
            try
            {
                mergeCompleted.Get(timeout, timeUnit);
                return true;
            }
            catch (InterruptedException e)
            {
                throw new ThreadInterruptedException(e);
            }
            catch (ExecutionException e)
            {
                return false;
            }
            catch (TimeoutException e)
            {
                return false;
            }
        }

        /// <summary>
        /// Returns true if the merge has finished or false if it's still running or has not been
        /// started. This method will not block.
        /// </summary>
        internal virtual bool HasFinished()
        {
            return mergeCompleted.IsDone();
        }

        /// <summary>
        /// Returns true iff the merge completed successfully or false if the merge succeeded with a
        /// failure. This method will not block and return an empty Optional if the merge has not
        /// finished yet
        /// </summary>
        internal virtual Optional<bool> HasCompletedSuccessfully()
        {
            return Optional.OfNullable(mergeCompleted.GetNow(null));
        }

        /// <summary>
        /// Called just before the merge is applied to IndexWriter's SegmentInfos
        /// </summary>
        internal virtual void OnMergeComplete()
        {
        }

        /// <summary>
        /// Sets the merge readers for this merge.
        /// </summary>
        internal virtual void InitMergeReaders(IOFunction<SegmentCommitInfo, MergeReader> readerFactory)
        {
            if (!(mergeReaders.IsEmpty()))
                Debug.Fail("merge readers must be empty");
            if (!(mergeCompleted.IsDone() == false))
                Debug.Fail("merge is already done");
            List<MergeReader> readers = new List(segments.Count);
            try
            {
                foreach (SegmentCommitInfo info in segments)
                {
                    // Hold onto the "live" reader; we will use this to
                    // commit merged deletes
                    readers.Add(readerFactory.Apply(info));
                }
            }
            finally
            {
                // ensure we assign this to close them in the case of an exception
                // we do a copy here to ensure that mergeReaders are an immutable list
                this.mergeReaders = List.CopyOf(readers);
            }
        }

        /// <summary>
        /// Returns the merge readers or an empty list if the readers were not initialized yet.
        /// </summary>
        internal virtual IList<MergeReader> GetMergeReader()
        {
            return mergeReaders;
        }
    }

    /// <summary>
    /// A MergeSpecification instance provides the information necessary to perform multiple merges. It
    /// simply contains a list of {@link OneMerge} instances.
    /// </summary>
    public class MergeSpecification
    {
        /// <summary>
        /// The subset of segments to be included in the primitive merge.
        /// </summary>
        public readonly IList<Org.Apache.Lucene.Index.MergePolicy.OneMerge> merges = new List();
        /// <summary>
        /// Sole constructor. Use {@link #add(MergePolicy.OneMerge)} to add merges.
        /// </summary>
        public MergeSpecification()
        {
        }

        /// <summary>
        /// Adds the provided {@link OneMerge} to this specification.
        /// </summary>
        public virtual void Add(Org.Apache.Lucene.Index.MergePolicy.OneMerge merge)
        {
            merges.Add(merge);
        }

        // TODO: deprecate me (dir is never used!  and is sometimes difficult to provide!)
        /// <summary>
        /// Returns a description of the merges in this specification.
        /// </summary>
        public virtual string SegString(Org.Apache.Lucene.Store.Directory dir)
        {
            StringBuilder b = new StringBuilder();
            b.Append("MergeSpec:\n");
            int count = merges.Count;
            for (int i = 0; i < count; i++)
            {
                b.Append("  ").Append(1 + i).Append(": ").Append(merges[i].SegString());
            }

            return b.ToString();
        }

        public override string ToString()
        {
            StringBuilder b = new StringBuilder();
            b.Append("MergeSpec:");
            int count = merges.Count;
            for (int i = 0; i < count; i++)
            {
                b.Append("\n  ").Append(1 + i).Append(": ").Append(merges[i].SegString());
            }

            return b.ToString();
        }

        internal virtual CompletableFuture<DummyVoid> GetMergeCompletedFutures()
        {
            return CompletableFuture.AllOf(merges.Stream().Map(((m) => m.mergeCompleted)).ToArray<CompletableFuture<object>[]>());
        }

        /// <summary>
        /// Waits, until interrupted, for all merges to complete.
        /// </summary>
        internal virtual bool Await()
        {
            try
            {
                CompletableFuture<DummyVoid> future = GetMergeCompletedFutures();
                future.Get();
                return true;
            }
            catch (InterruptedException e)
            {
                throw new ThreadInterruptedException(e);
            }
            catch (ExecutionException e)
            {
                return false;
            }
            catch (OperationCanceledException e)
            {
                return false;
            }
        }

        /// <summary>
        /// Waits if necessary for at most the given time for all merges.
        /// </summary>
        internal virtual bool Await(long timeout, TimeUnit unit)
        {
            try
            {
                CompletableFuture<DummyVoid> future = GetMergeCompletedFutures();
                future.Get(timeout, unit);
                return true;
            }
            catch (InterruptedException e)
            {
                throw new ThreadInterruptedException(e);
            }
            catch (ExecutionException e)
            {
                return false;
            }
            catch (TimeoutException e)
            {
                return false;
            }
        }
    }

    /// <summary>
    /// Exception thrown if there are any problems while executing a merge.
    /// </summary>
    public class MergeException : Exception
    {
        /// <summary>
        /// Create a {@code MergeException}.
        /// </summary>
        public MergeException(string message) : base(message)
        {
        }

        /// <summary>
        /// Create a {@code MergeException}.
        /// </summary>
        public MergeException(Exception exc) : base(exc)
        {
        }
    }

    /// <summary>
    /// Thrown when a merge was explicitly aborted because {@link IndexWriter#abortMerges} was called.
    /// Normally this exception is privately caught and suppressed by {@link IndexWriter}.
    /// </summary>
    public class MergeAbortedException : System.IO.IOException
    {
        /// <summary>
        /// Create a {@link MergeAbortedException}.
        /// </summary>
        public MergeAbortedException() : base("merge is aborted")
        {
        }

        /// <summary>
        /// Create a {@link MergeAbortedException} with a specified message.
        /// </summary>
        public MergeAbortedException(string message) : base(message)
        {
        }
    }

    /// <summary>
    /// Default ratio for compound file system usage. Set to <code>1.0</code>, always use compound file
    /// system.
    /// </summary>
    protected static readonly double DEFAULT_NO_CFS_RATIO = 1.0;
    /// <summary>
    /// Default max segment size in order to use compound file system. Set to {@link Long#MAX_VALUE}.
    /// </summary>
    protected static readonly long DEFAULT_MAX_CFS_SEGMENT_SIZE = long.MaxValue;
    /// <summary>
    /// If the size of the merge segment exceeds this ratio of the total index size then it will remain
    /// in non-compound format
    /// </summary>
    protected double noCFSRatio;
    /// <summary>
    /// If the size of the merged segment exceeds this value then it will not use compound file format.
    /// </summary>
    protected long maxCFSSegmentSize;
    /// <summary>
    /// Creates a new merge policy instance.
    /// </summary>
    protected MergePolicy() : this(DEFAULT_NO_CFS_RATIO, DEFAULT_MAX_CFS_SEGMENT_SIZE)
    {
    }

    /// <summary>
    /// Creates a new merge policy instance with default settings for noCFSRatio and maxCFSSegmentSize.
    /// This ctor should be used by subclasses using different defaults than the {@link MergePolicy}
    /// </summary>
    protected MergePolicy(double defaultNoCFSRatio, long defaultMaxCFSSegmentSize)
    {
        this.noCFSRatio = defaultNoCFSRatio;
        this.maxCFSSegmentSize = defaultMaxCFSSegmentSize;
    }

    /// <summary>
    /// Determine what set of merge operations are now necessary on the index. {@link IndexWriter}
    /// calls this whenever there is a change to the segments. This call is always synchronized on the
    /// {@link IndexWriter} instance so only one thread at a time will call this method.
    /// </summary>
    /// <param name = "mergeTrigger">the event that triggered the merge</param>
    /// <param name = "segmentInfos">the total set of segments in the index</param>
    /// <param name = "mergeContext">the IndexWriter to find the merges on</param>
    public abstract Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext);
    /// <summary>
    /// Define the set of merge operations to perform on provided codec readers in {@link
    /// IndexWriter#addIndexes(CodecReader...)}.
    /// 
    /// <p>The merge operation is required to convert provided readers into segments that can be added
    /// to the writer. This API can be overridden in custom merge policies to control the concurrency
    /// for addIndexes. Default implementation creates a single merge operation for all provided
    /// readers (lowest concurrency). Creating a merge for each reader, would provide the highest level
    /// of concurrency possible with the configured merge scheduler.
    /// </summary>
    /// <param name = "readers">CodecReader(s) to merge into the main index</param>
    public virtual Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindMerges(params CodecReader[] readers)
    {
        Org.Apache.Lucene.Index.MergePolicy.MergeSpecification mergeSpec = new Org.Apache.Lucene.Index.MergePolicy.MergeSpecification();
        mergeSpec.Add(new Org.Apache.Lucene.Index.MergePolicy.OneMerge(readers));
        return mergeSpec;
    }

    /// <summary>
    /// Determine what set of merge operations is necessary in order to merge to {@code <  =  } the  ///specified  segment  count. { @ link  IndexWriter } calls  this  when  its { @ link  IndexWriter # forceMerge } ///method  is  called.  This  call  is  always  synchronized  on  the { @ link  IndexWriter } instance  so  only  ///one  thread  at  a  time  will  call  this  method. 
    /// </summary>
    /// <param name = "segmentInfos">the total set of segments in the index</param>
    /// <param name = "maxSegmentCount">requested maximum number of segments in the index</param>
    /// <param name = "segmentsToMerge">contains the specific SegmentInfo instances that must be merged away.
    ///     This may be a subset of all SegmentInfos. If the value is True for a given SegmentInfo,
    ///     that means this segment was an original segment present in the to-be-merged index; else, it
    ///     was a segment produced by a cascaded merge.</param>
    /// <param name = "mergeContext">the MergeContext to find the merges on</param>
    public abstract Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindForcedMerges(SegmentInfos segmentInfos, int maxSegmentCount, Dictionary<SegmentCommitInfo, bool> segmentsToMerge, MergeContext mergeContext);
    /// <summary>
    /// Determine what set of merge operations is necessary in order to expunge all deletes from the
    /// index.
    /// </summary>
    /// <param name = "segmentInfos">the total set of segments in the index</param>
    /// <param name = "mergeContext">the MergeContext to find the merges on</param>
    public abstract Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindForcedDeletesMerges(SegmentInfos segmentInfos, MergeContext mergeContext);
    /// <summary>
    /// Identifies merges that we want to execute (synchronously) on commit. By default, this will
    /// return {@link #findMerges natural merges} whose segments are all less than the {@link
    /// #maxFullFlushMergeSize() max segment size for full flushes}.
    /// 
    /// <p>Any merges returned here will make {@link IndexWriter#commit()}, {@link
    /// IndexWriter#prepareCommit()} or {@link IndexWriter#getReader(boolean, boolean)} block until the
    /// merges complete or until {@link IndexWriterConfig#getMaxFullFlushMergeWaitMillis()} has
    /// elapsed. This may be used to merge small segments that have just been flushed, reducing the
    /// number of segments in the point in time snapshot. If a merge does not complete in the allotted
    /// time, it will continue to execute, and eventually finish and apply to future point in time
    /// snapshot, but will not be reflected in the current one.
    /// 
    /// <p>If a {@link OneMerge} in the returned {@link MergeSpecification} includes a segment already
    /// included in a registered merge, then {@link IndexWriter#commit()} or {@link
    /// IndexWriter#prepareCommit()} will throw a {@link IllegalStateException}. Use {@link
    /// MergeContext#getMergingSegments()} to determine which segments are currently registered to
    /// merge.
    /// </summary>
    /// <param name = "mergeTrigger">the event that triggered the merge (COMMIT or GET_READER).</param>
    /// <param name = "segmentInfos">the total set of segments in the index (while preparing the commit)</param>
    /// <param name = "mergeContext">the MergeContext to find the merges on, which should be used to determine
    ///     which segments are already in a registered merge (see {@link
    ///     MergeContext#getMergingSegments()}).</param>
    public virtual Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindFullFlushMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
    {
        // This returns natural merges that contain segments below the minimum size
        Org.Apache.Lucene.Index.MergePolicy.MergeSpecification mergeSpec = FindMerges(mergeTrigger, segmentInfos, mergeContext);
        if (mergeSpec == null)
        {
            return null;
        }

        Org.Apache.Lucene.Index.MergePolicy.MergeSpecification newMergeSpec = null;
        foreach (Org.Apache.Lucene.Index.MergePolicy.OneMerge oneMerge in mergeSpec.merges)
        {
            bool belowMaxFullFlushSize = true;
            foreach (SegmentCommitInfo sci in oneMerge.segments)
            {
                if (Size(sci, mergeContext) >= MaxFullFlushMergeSize())
                {
                    belowMaxFullFlushSize = false;
                    break;
                }
            }

            if (belowMaxFullFlushSize)
            {
                if (newMergeSpec == null)
                {
                    newMergeSpec = new Org.Apache.Lucene.Index.MergePolicy.MergeSpecification();
                }

                newMergeSpec.Add(oneMerge);
            }
        }

        return newMergeSpec;
    }

    /// <summary>
    /// Returns true if a new segment (regardless of its origin) should use the compound file format.
    /// The default implementation returns <code>true</code> iff the size of the given mergedInfo is
    /// less or equal to {@link #getMaxCFSSegmentSizeMB()} and the size is less or equal to the
    /// TotalIndexSize * {@link #getNoCFSRatio()} otherwise <code>false</code>.
    /// </summary>
    public virtual bool UseCompoundFile(SegmentInfos infos, SegmentCommitInfo mergedInfo, MergeContext mergeContext)
    {
        if (GetNoCFSRatio() == 0.0)
        {
            return false;
        }

        long mergedInfoSize = Size(mergedInfo, mergeContext);
        if (mergedInfoSize > maxCFSSegmentSize)
        {
            return false;
        }

        if (GetNoCFSRatio() >= 1.0)
        {
            return true;
        }

        long totalSize = 0;
        foreach (SegmentCommitInfo info in infos)
        {
            totalSize += Size(info, mergeContext);
        }

        return mergedInfoSize <= GetNoCFSRatio() * totalSize;
    }

    /// <summary>
    /// Return the byte size of the provided {@link SegmentCommitInfo}, prorated by percentage of
    /// non-deleted documents is set.
    /// </summary>
    protected virtual long Size(SegmentCommitInfo info, MergeContext mergeContext)
    {
        long byteSize = info.SizeInBytes();
        int delCount = mergeContext.NumDeletesToMerge(info);
        if (!(AssertDelCount(delCount, info)))
            Debug.Fail("AssertDelCount(delCount,info)");
        double delRatio = info.info.MaxDoc() <= 0 ? 0D : (double)(delCount) / (double)(info.info.MaxDoc());
        if (!(delRatio <= 1.0))
            Debug.Fail("delRatio<=1.0");
        return (info.info.MaxDoc() <= 0 ? byteSize : (long)((byteSize * (1.0 - delRatio))));
    }

    /// <summary>
    /// Return the maximum size of segments to be included in full-flush merges by the default
    /// implementation of {@link #findFullFlushMerges}.
    /// </summary>
    protected virtual long MaxFullFlushMergeSize()
    {
        return 0L;
    }

    /// <summary>
    /// Asserts that the delCount for this SegmentCommitInfo is valid
    /// </summary>
    protected bool AssertDelCount(int delCount, SegmentCommitInfo info)
    {
        if (!(delCount >= 0))
            Debug.Fail("delCount must be positive: " + delCount);
        if (!(delCount <= info.info.MaxDoc()))
            Debug.Fail("delCount: " + delCount + " must be leq than maxDoc: " + info.info.MaxDoc());
        return true;
    }

    /// <summary>
    /// Returns true if this single info is already fully merged (has no pending deletes, is in the
    /// same dir as the writer, and matches the current compound file setting
    /// </summary>
    protected bool IsMerged(SegmentInfos infos, SegmentCommitInfo info, MergeContext mergeContext)
    {
        if (!(mergeContext != null))
            Debug.Fail("mergeContext!=null");
        int delCount = mergeContext.NumDeletesToMerge(info);
        if (!(AssertDelCount(delCount, info)))
            Debug.Fail("AssertDelCount(delCount,info)");
        return delCount == 0 && UseCompoundFile(infos, info, mergeContext) == info.info.GetUseCompoundFile();
    }

    /// <summary>
    /// Returns current {@code noCFSRatio}.
    /// </summary>
    /// <remarks>@see#setNoCFSRatio</remarks>
    public virtual double GetNoCFSRatio()
    {
        return noCFSRatio;
    }

    /// <summary>
    /// If a merged segment will be more than this percentage of the total size of the index, leave the
    /// segment as non-compound file even if compound file is enabled. Set to 1.0 to always use CFS
    /// regardless of merge size.
    /// </summary>
    public virtual void SetNoCFSRatio(double noCFSRatio)
    {
        if (noCFSRatio < 0.0 || noCFSRatio > 1.0)
        {
            throw new ArgumentException("noCFSRatio must be 0.0 to 1.0 inclusive; got " + noCFSRatio);
        }

        this.noCFSRatio = noCFSRatio;
    }

    /// <summary>
    /// Returns the largest size allowed for a compound file segment
    /// </summary>
    public virtual double GetMaxCFSSegmentSizeMB()
    {
        return maxCFSSegmentSize / 1024. / 1024.;
    }

    /// <summary>
    /// If a merged segment will be more than this value, leave the segment as non-compound file even
    /// if compound file is enabled. Set this to Double.POSITIVE_INFINITY (default) and noCFSRatio to
    /// 1.0 to always use CFS regardless of merge size.
    /// </summary>
    public virtual void SetMaxCFSSegmentSizeMB(double v)
    {
        if (v < 0.0)
        {
            throw new ArgumentException("maxCFSSegmentSizeMB must be >=0 (got " + v + ")");
        }

        v *= 1024 * 1024;
        this.maxCFSSegmentSize = v > long.MaxValue ? long.MaxValue : (long)(v);
    }

    /// <summary>
    /// Returns true if the segment represented by the given CodecReader should be keep even if it's
    /// fully deleted. This is useful for testing of for instance if the merge policy implements
    /// retention policies for soft deletes.
    /// </summary>
    public virtual bool KeepFullyDeletedSegment(IOSupplier<CodecReader> readerIOSupplier)
    {
        return false;
    }

    /// <summary>
    /// Returns the number of deletes that a merge would claim on the given segment. This method will
    /// by default return the sum of the del count on disk and the pending delete count. Yet,
    /// subclasses that wrap merge readers might modify this to reflect deletes that are carried over
    /// to the target segment in the case of soft deletes.
    /// 
    /// <p>Soft deletes all deletes to survive across merges in order to control when the soft-deleted
    /// data is claimed.
    /// </summary>
    /// <param name = "info">the segment info that identifies the segment</param>
    /// <param name = "delCount">the number deleted documents for this segment</param>
    /// <param name = "readerSupplier">a supplier that allows to obtain a {@link CodecReader} for this segment</param>
    /// <remarks>
    /// @seeIndexWriter#softUpdateDocument(Term, Iterable, Field...)
    /// @seeIndexWriterConfig#setSoftDeletesField(String)
    /// </remarks>
    public virtual int NumDeletesToMerge(SegmentCommitInfo info, int delCount, IOSupplier<CodecReader> readerSupplier)
    {
        return delCount;
    }

    /// <summary>
    /// Builds a String representation of the given SegmentCommitInfo instances
    /// </summary>
    protected string SegString(MergeContext mergeContext, IEnumerable<SegmentCommitInfo> infos)
    {
        return StreamSupport.Stream(infos.Spliterator(), false).Map(((info) => info.ToString(mergeContext.NumDeletedDocs(info) - info.GetDelCount()))).Collect(Collectors.Joining(" "));
    }

    /// <summary>
    /// Print a debug message to {@link MergeContext}'s {@code infoStream}.
    /// </summary>
    protected void Message(string message, MergeContext mergeContext)
    {
        if (Verbose(mergeContext))
        {
            mergeContext.GetInfoStream().Message("MP", message);
        }
    }

    /// <summary>
    /// Returns <code>true</code> if the info-stream is in verbose mode
    /// </summary>
    /// <remarks>@see#message(String, MergeContext)</remarks>
    protected bool Verbose(MergeContext mergeContext)
    {
        return mergeContext.GetInfoStream().IsEnabled("MP");
    }

    /// <summary>
    /// This interface represents the current context of the merge selection process. It allows to
    /// access real-time information like the currently merging segments or how many deletes a segment
    /// would claim back if merged. This context might be stateful and change during the execution of a
    /// merge policy's selection processes.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public interface MergeContext
    {
        /// <summary>
        /// Returns the number of deletes a merge would claim back if the given segment is merged.
        /// </summary>
        /// <param name = "info">the segment to get the number of deletes for</param>
        /// <remarks>@seeMergePolicy#numDeletesToMerge(SegmentCommitInfo, int, org.apache.lucene.util.IOSupplier)</remarks>
        int NumDeletesToMerge(SegmentCommitInfo info);
        /// <summary>
        /// Returns the number of deleted documents in the given segments.
        /// </summary>
        int NumDeletedDocs(SegmentCommitInfo info);
        /// <summary>
        /// Returns the info stream that can be used to log messages
        /// </summary>
        InfoStream GetInfoStream();
        /// <summary>
        /// Returns an unmodifiable set of segments that are currently merging.
        /// </summary>
        HashSet<SegmentCommitInfo> GetMergingSegments();
    }

    internal sealed class MergeReader
    {
        internal readonly CodecReader codecReader;
        internal readonly SegmentReader reader;
        internal readonly Bits hardLiveDocs;
        internal MergeReader(SegmentReader reader, Bits hardLiveDocs)
        {
            this.codecReader = reader;
            this.reader = reader;
            this.hardLiveDocs = hardLiveDocs;
        }

        internal MergeReader(CodecReader reader, Bits hardLiveDocs)
        {
            if (typeof(SegmentReader).IsAssignableFrom(reader.GetType()))
            {
                this.reader = (SegmentReader)(reader);
            }
            else
            {
                this.reader = null;
            }

            this.codecReader = reader;
            this.hardLiveDocs = hardLiveDocs;
        }
    }
}