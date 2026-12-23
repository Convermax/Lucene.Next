using Lucene.Document;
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
public abstract class MergePolicy
{
    /// <summary>
    /// Enum representing the unit of measurement used by a merge policy for segment size.
    /// </summary>
    public enum SizeUnit
    {
        /// <summary>
        /// Size measured in bytes
        /// </summary>
        BYTES,
        /// <summary>
        /// Size measured in document count
        /// </summary>
        DOCS
    }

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

        private readonly System.Threading.Lock pauseLock;
        private readonly Condition pausing;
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
            pauseLock = new System.Threading.Lock();
            pausing = pauseLock.NewCondition();
            // Place all the pause reasons in there immediately so that we can simply update values.
            pauseTimesNS = new EnumMap<PauseReason, AtomicInt64>(typeof(PauseReason));
            foreach (PauseReason p in Enum.GetValues<PauseReason>())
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
        public virtual void PauseNanos(long pauseNanos, PauseReason reason, Func<bool> condition)
        {
            long start = DummySystem.NanoTime();
            AtomicInt64 timeUpdate = pauseTimesNS[reason];
            pauseLock.Lock();
            try
            {
                while (pauseNanos > 0 && !aborted && condition())
                {
                    pauseNanos = pausing.AwaitNanos(pauseNanos);
                }
            }
            finally
            {
                pauseLock.Unlock();
                timeUpdate.AddAndGet(DummySystem.NanoTime() - start);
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
            IEnumerable<KeyValuePair<PauseReason, AtomicInt64>> entries = pauseTimesNS.EntrySet();
            return entries.Stream().Collect<Dictionary<PauseReason, long>>(Collectors.ToMap<KeyValuePair<PauseReason, AtomicInt64>, PauseReason, long>(kv=>kv.GetKey(), ((e) => e.GetValue().Get())));
        }

        internal void SetMergeThread(ThreadWrapper owner)
        {
            if (Asserts.Enabled && !(this.owner == null))
                throw new InvalidOperationException("this.owner==null");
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
        internal readonly CompletableFuture<bool> mergeCompleted = new CompletableFuture<bool>();
        // used by IndexWriter; the sole output of a normal merge
        internal SegmentCommitInfo info;
        // Non-null only for a partitioned merge (getDocRangePartitions() != null), in
        // which case it holds one SegmentCommitInfo per output. `info` stays null.
        // used by IndexWriter
        internal IList<SegmentCommitInfo> infos;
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
        private /*volatile*/ long _estimatedMergeBytes;
        public long estimatedMergeBytes { get { return Interlocked.Read(ref _estimatedMergeBytes); } set { Interlocked.Exchange(ref _estimatedMergeBytes, value); } }
        // Sum of sizeInBytes of all SegmentInfos; set by IW.mergeInit
        internal /*volatile*/ long totalMergeBytes;
        // used by IndexWriter
        private IList<MergeReader> mergeReaders;
        /// <summary>
        /// Segments to be merged.
        /// </summary>
        public readonly IList<SegmentCommitInfo> segments;
        /// <summary>
        /// Control used to pause/stop/resume the merge thread.
        /// </summary>
        private readonly Lucene.Index.MergePolicy.OneMergeProgress mergeProgress;
        internal /*volatile*/ long mergeStartNS = -1;

        private volatile bool inputsVerified;

        /// <summary>
        /// Whether this merge has already verified the checksums of every file of every input, so that a
        /// pass over them need only check that the footer is intact.
        ///
        /// <p>Each codec opens its merge by checksumming the input files it is about to read, which
        /// costs a full read of them; an ordinary merge therefore reads its inputs twice to write them
        /// once. A merge that runs several passes over the same inputs -- one per output of a
        /// partitioned merge -- would pay that once per pass, and a second verification of the same
        /// bytes cannot find anything the first one missed.
        /// </summary>
        /// <remarks>@lucene.internal</remarks>
        public virtual bool AreInputsVerified()
        {
            return inputsVerified;
        }

        /// <summary>
        /// Records that every input of this merge has been verified. Only {@link IndexWriter} sets this,
        /// and only after verifying all of them, so it can never suppress a check that has not happened.
        /// </summary>
        internal virtual void MarkInputsVerified()
        {
            inputsVerified = true;
        }

        /// <summary>
        /// Total number of documents in segments to be merged, not accounting for deletions.
        /// </summary>
        internal readonly int totalMaxDoc;
        internal Exception error;
        /// <summary>
        /// Sole constructor.
        /// </summary>
        /// <param name = "segments">List of {@link SegmentCommitInfo}s to be merged.</param>
        public OneMerge(IEnumerable<SegmentCommitInfo> segments)
        {
            if (segments.IsEmpty())
            {
                throw new Exception("segments must include at least one segment");
            }

            // clone the list, as the in list may be based off original SegmentInfos and may be modified
            this.segments = ListUtils.CopyOf(segments);
            totalMaxDoc = segments.Stream().MapToInt(((i) => i.info.MaxDoc())).Sum();
            mergeProgress = new Lucene.Index.MergePolicy.OneMergeProgress();
            mergeReaders = ListUtils.Of<MergeReader>();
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
            IList<MergeReader> readers = new List<MergeReader>(codecReaders.Length);
            int totalDocs = 0;
            foreach (CodecReader r in codecReaders)
            {
                readers.Add(new MergeReader(r, r.GetLiveDocs()));
                totalDocs += r.NumDocs();
            }

            mergeReaders = ListUtils.CopyOf(readers);
            segments = ListUtils.Of<SegmentCommitInfo>();
            totalMaxDoc = totalDocs;
            mergeProgress = new Lucene.Index.MergePolicy.OneMergeProgress();
            usesPooledReaders = false;
        }

        /// <summary>
        /// Constructor for wrapping.
        /// </summary>
        protected OneMerge(Lucene.Index.MergePolicy.OneMerge oneMerge)
        {
            this.segments = oneMerge.segments;
            this.mergeReaders = oneMerge.mergeReaders;
            this.totalMaxDoc = oneMerge.totalMaxDoc;
            this.mergeProgress = new Lucene.Index.MergePolicy.OneMergeProgress();
            this.usesPooledReaders = oneMerge.usesPooledReaders;
        }

        /// <summary>
        /// Called by {@link IndexWriter} after the merge started and from the thread that will be
        /// executing the merge.
        /// </summary>
        public virtual void MergeInit()
        {
            mergeProgress.SetMergeThread(ThreadWrapper.Create(Thread.CurrentThread));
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
                mergeReaders = ListUtils.Of<MergeReader>();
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
        public virtual Lucene.Index.Sorter.DocMap Reorder(CodecReader reader, Lucene.Store.Directory dir, Executor executor)
        {
            return null;
        }

        /// <summary>
        /// Expert: split this merge into several output segments, each holding a contiguous doc range of
        /// every input.
        ///
        /// <p>Returns {@code null} (the default) for the usual behaviour of producing exactly one
        /// segment. Called once, <b>after</b> merge readers have been opened, so an implementation may
        /// inspect {@link #getMergeReader()} to place boundaries on real key values rather than on doc
        /// counts.
        ///
        /// <p><b>Cost:</b> bytes written are unaffected -- every document is written exactly once, into
        /// whichever output owns it. Reads depend on whether a format can skip by document range. The
        /// inputs are verified once for the whole merge rather than once per output, and doc values seek
        /// to the range an output owns, so those cost about what an ordinary merge costs.
        ///
        /// <p>Two formats cannot skip, and each output reads them in full: a terms dictionary is ordered
        /// by term, so a term's postings are spread across every output and masking documents saves
        /// nothing; and a block k-d tree is ordered by value, so no leaf can be skipped by document
        /// range. Both are linear in the output count. Stored fields and term vectors are read by random
        /// access per document, so an output touches only the chunks its own range falls in, plus the
        /// two it straddles -- a constant penalty rather than one that grows with the output count.
        ///
        /// <p>Note that splitting a merge does not reduce the segment count the way an ordinary merge
        /// does, so a policy that partitions also has to choose merges whose inputs belong to the same
        /// part of the key space; otherwise the same data is merged apart and back together repeatedly.
        ///
        /// <p>Expressing the split as boundaries rather than arbitrary doc sets makes the two properties
        /// {@link IndexWriter} depends on structural rather than a caller obligation: the outputs are
        /// <b>disjoint</b> and together <b>cover every document</b>. {@link DocRangePartitions} checks
        /// the shape, and {@link IndexWriter} checks it against the inputs.
        ///
        /// <p><b>Wrapping policies must delegate this method and {@link #isPartitioned()}.</b> Extend
        /// {@link FilterOneMerge}, which forwards both; a wrapper that forgets them downgrades the merge
        /// to a single output, with no error unless it goes through {@link OneMergeWrappingMergePolicy}.
        ///
        /// <p>An index sort is not required, but it is what makes an output mean something: because
        /// every input is then sorted by the same key, a contiguous doc range is a contiguous key range,
        /// so each output holds a range of keys and is itself correctly sorted. Without one the split is
        /// still well defined -- the documents are simply distributed by position.
        /// </summary>
        /// <remarks>@lucene.experimental</remarks>
        public virtual DocRangePartitions GetDocRangePartitions(IList<CodecReader> readers)
        {
            return null;
        }

        /// <summary>
        /// Whether this merge produces several segments. Must be cheap: {@link IndexWriter} calls it to
        /// pick a code path, before merge readers exist.
        /// </summary>
        /// <remarks>@lucene.experimental</remarks>
        public virtual bool IsPartitioned()
        {
            return false;
        }

        /// <summary>
        /// Set by IndexWriter once {@link #getDocRangePartitions(List)} has been resolved.
        /// </summary>
        internal int outputCount = 1;

        /// <summary>
        /// Number of segments this merge produces; 1 unless it is partitioned.
        /// </summary>
        public int GetOutputCount()
        {
            return outputCount;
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
        /// Expert: sets the {@link SegmentCommitInfo} of one output of a partitioned merge.
        /// </summary>
        /// <remarks>@lucene.experimental</remarks>
        public virtual void SetMergeInfo(int output, SegmentCommitInfo info)
        {
            if (infos == null)
            {
                infos = new List<SegmentCommitInfo>();
            }
            while (infos.Count <= output)
            {
                infos.Add(null);
            }

            infos[output] = info;
        }

        /// <summary>
        /// Returns every {@link SegmentCommitInfo} this merge produced: a singleton for a normal merge,
        /// one per output for a partitioned merge. Entries may be null before the merge has run.
        /// </summary>
        /// <remarks>@lucene.experimental</remarks>
        public virtual IList<SegmentCommitInfo> GetMergeInfos()
        {
            return infos != null ? infos : Collections.SingletonList(info);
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
        public virtual Lucene.Index.MergePolicy.OneMergeProgress GetMergeProgress()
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
            catch (System.Threading.ThreadInterruptedException e)
            {
                throw new Util.ThreadInterruptedException(e);
            }
            catch (ExecutionException _)
            {
                return false;
            }
            catch (TimeoutException _)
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
            return Optional<bool>.OfNullable(mergeCompleted.GetNow((bool?)null));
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
            if (Asserts.Enabled && !(mergeReaders.IsEmpty()))
                throw new InvalidOperationException("merge readers must be empty");
            if (Asserts.Enabled && !(mergeCompleted.IsDone() == false))
                throw new InvalidOperationException("merge is already done");
            List<MergeReader> readers = new List<MergeReader>(segments.Count);
            try
            {
                foreach (SegmentCommitInfo info in segments)
                {
                    // Hold onto the "live" reader; we will use this to
                    // commit merged deletes
                    readers.Add(readerFactory(info));
                }
            }
            finally
            {
                // ensure we assign this to close them in the case of an exception
                // we do a copy here to ensure that mergeReaders are an immutable list
                this.mergeReaders = ListUtils.CopyOf(readers);
            }
        }

        internal virtual IList<MergeReader> GetMergeReader()
        {
            return mergeReaders;
        }
    }

    /// <summary>
    /// A {@link OneMerge} that forwards every behavioural method to another merge.
    ///
    /// <p>Wrapping a merge by hand is error-prone: a wrapper that forgets to forward {@link
    /// OneMerge#isPartitioned()} and {@link OneMerge#getDocRangePartitions(List)} silently turns a
    /// partitioned merge back into a single-output one. Extend this instead of {@link OneMerge} when
    /// wrapping, and new behaviour is inherited automatically.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public class FilterOneMerge : OneMerge
    {
        /// <summary>
        /// The merge being wrapped.
        /// </summary>
        protected readonly OneMerge @in;

        /// <summary>
        /// Wrap {@code in}.
        /// </summary>
        public FilterOneMerge(OneMerge @in) : base(@in)
        {
            this.@in = @in;
        }

        public override bool IsPartitioned()
        {
            return @in.IsPartitioned();
        }

        public override DocRangePartitions GetDocRangePartitions(IList<CodecReader> readers)
        {
            return @in.GetDocRangePartitions(readers);
        }

        public override CodecReader WrapForMerge(CodecReader reader)
        {
            return @in.WrapForMerge(reader);
        }

        public override Sorter.DocMap Reorder(CodecReader reader, Lucene.Store.Directory dir, Executor executor)
        {
            return @in.Reorder(reader, dir, executor);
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
        public readonly IList<Lucene.Index.MergePolicy.OneMerge> merges = new List<Lucene.Index.MergePolicy.OneMerge>();
        /// <summary>
        /// Sole constructor. Use {@link #add(MergePolicy.OneMerge)} to add merges.
        /// </summary>
        public MergeSpecification()
        {
        }

        /// <summary>
        /// Adds the provided {@link OneMerge} to this specification.
        /// </summary>
        public virtual void Add(Lucene.Index.MergePolicy.OneMerge merge)
        {
            merges.Add(merge);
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
            return CompletableFuture<DummyVoid>.AllOf(merges.Stream().Map(((m) => m.mergeCompleted)).ToArray());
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
            catch (System.Threading.ThreadInterruptedException e)
            {
                throw new Util.ThreadInterruptedException(e);
            }
            catch (ExecutionException _)
            {
                return false;
            }
            catch (OperationCanceledException _)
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
            catch (System.Threading.ThreadInterruptedException e)
            {
                throw new Util.ThreadInterruptedException(e);
            }
            catch (ExecutionException _)
            {
                return false;
            }
            catch (TimeoutException _)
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
        public MergeException(Exception exc) : base(nameof(MergeException), exc)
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
    /// Creates a new merge policy instance.
    /// </summary>
    protected MergePolicy()
    {
    }

    /// <summary>
    /// Returns the unit of measurement used by this merge policy for segment size. This is used to
    /// determine which threshold to apply when deciding whether to use compound files.
    /// </summary>
    /// <returns>the size unit (BYTES or DOCS)</returns>
    public virtual SizeUnit GetSizeUnit()
    {
        return SizeUnit.BYTES;
    }

    /// <summary>
    /// Determine what set of merge operations are now necessary on the index. {@link IndexWriter}
    /// calls this whenever there is a change to the segments. This call is always synchronized on the
    /// {@link IndexWriter} instance so only one thread at a time will call this method.
    /// </summary>
    /// <param name = "mergeTrigger">the event that triggered the merge</param>
    /// <param name = "segmentInfos">the total set of segments in the index</param>
    /// <param name = "mergeContext">the IndexWriter to find the merges on</param>
    public abstract Lucene.Index.MergePolicy.MergeSpecification FindMerges(MergeTrigger? mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext);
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
    public virtual Lucene.Index.MergePolicy.MergeSpecification FindMerges(params CodecReader[] readers)
    {
        Lucene.Index.MergePolicy.MergeSpecification mergeSpec = new Lucene.Index.MergePolicy.MergeSpecification();
        mergeSpec.Add(new Lucene.Index.MergePolicy.OneMerge(readers));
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
    public abstract Lucene.Index.MergePolicy.MergeSpecification FindForcedMerges(SegmentInfos segmentInfos, int maxSegmentCount, IDictionary<SegmentCommitInfo, bool> segmentsToMerge, MergeContext mergeContext);
    /// <summary>
    /// Determine what set of merge operations is necessary in order to expunge all deletes from the
    /// index.
    /// </summary>
    /// <param name = "segmentInfos">the total set of segments in the index</param>
    /// <param name = "mergeContext">the MergeContext to find the merges on</param>
    public abstract Lucene.Index.MergePolicy.MergeSpecification FindForcedDeletesMerges(SegmentInfos segmentInfos, MergeContext mergeContext);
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
    public virtual Lucene.Index.MergePolicy.MergeSpecification FindFullFlushMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
    {
        // This returns natural merges that contain segments below the minimum size
        Lucene.Index.MergePolicy.MergeSpecification mergeSpec = FindMerges(mergeTrigger, segmentInfos, mergeContext);
        if (mergeSpec == null)
        {
            return null;
        }

        Lucene.Index.MergePolicy.MergeSpecification newMergeSpec = null;
        foreach (Lucene.Index.MergePolicy.OneMerge oneMerge in mergeSpec.merges)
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
                    newMergeSpec = new Lucene.Index.MergePolicy.MergeSpecification();
                }

                newMergeSpec.Add(oneMerge);
            }
        }

        return newMergeSpec;
    }

    /// <summary>
    /// Return the byte size of the provided {@link SegmentCommitInfo}, prorated by percentage of
    /// non-deleted documents.
    /// </summary>
    public virtual long Size(SegmentCommitInfo info, MergeContext mergeContext)
    {
        long byteSize = info.SizeInBytes();
        int delCount = mergeContext.NumDeletesToMerge(info);
        if (Asserts.Enabled && !(AssertDelCount(delCount, info)))
            throw new InvalidOperationException("AssertDelCount(delCount,info)");
        double delRatio = info.info.MaxDoc() <= 0 ? 0D : (double)(delCount) / (double)(info.info.MaxDoc());
        if (Asserts.Enabled && !(delRatio <= 1.0))
            throw new InvalidOperationException("delRatio<=1.0");
        return (info.info.MaxDoc() <= 0 ? byteSize : (long)((byteSize * (1.0 - delRatio))));
    }

    /// <summary>
    /// Return the maximum size of segments to be included in full-flush merges by the default
    /// implementation of {@link #findFullFlushMerges}.
    /// </summary>
    internal virtual long MaxFullFlushMergeSize()
    {
        return 0L;
    }

    /// <summary>
    /// Asserts that the delCount for this SegmentCommitInfo is valid
    /// </summary>
    protected bool AssertDelCount(int delCount, SegmentCommitInfo info)
    {
        if (Asserts.Enabled && !(delCount >= 0))
            throw new InvalidOperationException("delCount must be positive: " + delCount);
        if (Asserts.Enabled && !(delCount <= info.info.MaxDoc()))
            throw new InvalidOperationException("delCount: " + delCount + " must be leq than maxDoc: " + info.info.MaxDoc());
        return true;
    }

    /// <summary>
    /// Returns true if this single info is already fully merged (has no pending deletes, is in the
    /// same dir as the writer, and matches the current compound file setting
    /// </summary>
    protected bool IsMerged(SegmentInfos infos, SegmentCommitInfo info, MergeContext mergeContext)
    {
        if (Asserts.Enabled && !(mergeContext != null))
            throw new InvalidOperationException("mergeContext!=null");
        int delCount = mergeContext.NumDeletesToMerge(info);
        if (Asserts.Enabled && !(AssertDelCount(delCount, info)))
            throw new InvalidOperationException("AssertDelCount(delCount,info)");
        return delCount == 0 && info.info.GetCodec().CompoundFormat().UseCompoundFile(Size(info, mergeContext), this) == info.info.GetUseCompoundFile();
    }

    /// <summary>
    /// Returns true if the segment represented by the given CodecReader should be kept even if it's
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
        /// <remarks>@seeMergePolicy#numDeletesToMerge(SegmentCommitInfo, int, lucene.util.IOSupplier)</remarks>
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
        ISet<SegmentCommitInfo> GetMergingSegments();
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

    /// <summary>
    /// Observer for merge operations returned by {@link IndexWriter#forceMergeDeletes(boolean)}.
    /// Provides methods to query merge status and wait for completion.
    /// 
    /// <p>When no merges are needed, {@link #numMerges()} returns 0. In this case, {@link #await()}
    /// returns {@code true} immediately since there is nothing to wait for.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public sealed class MergeObserver
    {
        private readonly MergePolicy.MergeSpecification spec;
        internal MergeObserver(MergePolicy.MergeSpecification spec)
        {
            this.spec = spec;
        }

        /// <summary>
        /// Returns the number of merges in this specification.
        /// </summary>
        /// <returns>number of merges, or 0 if no merges were scheduled</returns>
        public int NumMerges()
        {
            return spec == null ? 0 : spec.merges.Count;
        }

        /// <summary>
        /// Returns the number of completed merges in this specification. Useful for tracking merge
        /// progress: {@code numCompletedMerges() / numMerges()}.
        /// </summary>
        /// <returns>number of completed merges</returns>
        public int NumCompletedMerges()
        {
            if (spec == null)
            {
                return 0;
            }

            int completed = 0;
            foreach (Lucene.Index.MergePolicy.OneMerge merge in spec.merges)
            {
                if (merge.mergeCompleted.IsDone())
                {
                    completed++;
                }
            }

            return completed;
        }

        /// <summary>
        /// Waits for all merges in this specification to complete. Returns immediately if no merges were
        /// scheduled.
        /// </summary>
        /// <returns>{@code true} if all merges completed successfully or no merges were needed, {@code
        ///     false} on error</returns>
        public bool Await()
        {
            return spec == null || spec.Await();
        }

        /// <summary>
        /// Waits for all merges in this specification to complete, with timeout. Returns immediately if
        /// no merges were scheduled.
        /// </summary>
        /// <param name = "timeout">maximum time to wait</param>
        /// <param name = "unit">time unit for timeout</param>
        /// <returns>{@code true} if all merges completed within timeout or no merges were needed, {@code
        ///     false} on timeout or error</returns>
        public bool Await(long timeout, TimeUnit unit)
        {
            return spec == null || spec.Await(timeout, unit);
        }

        /// <summary>
        /// Returns a {@link CompletableFuture} that completes when all merges finish. Returns an
        /// already-completed future if no merges were scheduled.
        /// </summary>
        /// <returns>future that completes when merges finish</returns>
        public CompletableFuture<DummyVoid> AwaitAsync()
        {
            return spec == null ? CompletableFuture<DummyVoid>.CompletedFuture(null) : spec.GetMergeCompletedFutures();
        }

        public override string ToString()
        {
            if (spec == null)
            {
                return "MergeObserver: no merges";
            }

            return String.Format(Locale.ROOT, "MergeObserver: {0} merges\n{1}", NumMerges(), spec.ToString());
        }
    }
}