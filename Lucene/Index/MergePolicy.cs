using System.Text;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// <para>
/// Expert: a MergePolicy determines the sequence of primitive merge operations.
/// </para>
/// <para>
/// Whenever the segments in an index have been altered by <see cref="IndexWriter"/>, either the
/// addition of a newly flushed segment, addition of many segments from addIndexes* calls, or a
/// previous merge that may now need to cascade, <see cref="IndexWriter"/> invokes <c>FindMerges</c> to
/// give the MergePolicy a chance to pick merges that are now required. This method returns a <see cref="Lucene.Index.MergePolicy.MergeSpecification"/> instance describing the set of merges that should be done, or null if no
/// merges are necessary. When IndexWriter.forceMerge is called, it calls <c>FindForcedMerges(SegmentInfos, int, Dictionary, MergeContext)</c> and the MergePolicy should then return
/// the necessary merges.
/// </para>
/// <para>
/// Note that the policy can return more than one merge at a time. In this case, if the writer is
/// using <see cref="SerialMergeScheduler"/>, the merges will be run sequentially but if it is using <see cref="ConcurrentMergeScheduler"/> they will be run concurrently.
/// </para>
/// <para>
/// The default MergePolicy is <see cref="TieredMergePolicy"/>.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class MergePolicy
{
    /// <summary>
    /// Progress and state for an executing merge. This class encapsulates the logic to pause and
    /// resume the merge thread or to abort the merge entirely.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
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
            Stopped,
            /// <summary>
            /// Temporarily paused because of exceeded throughput rate.
            /// </summary>
            Paused,
            /// <summary>
            /// Other reason.
            /// </summary>
            Other
        }

        private readonly System.Threading.Lock pauseLock;
        private readonly Condition pausing;
        /// <summary>
        /// Pause times (in nanoseconds) for each <see cref="PauseReason"/>.
        /// </summary>
        private readonly EnumMap<PauseReason, AtomicInt64> pauseTimesNS;
        private volatile bool aborted;
        /// <summary>
        /// This field is for sanity-check purposes only. Only the same thread that invoked <see cref="Lucene.Index.MergePolicy.OneMerge.MergeInit()"/> is permitted to be calling <see cref="PauseNanos"/>. This is always verified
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
        public virtual bool IsAborted => aborted;

        /// <summary>
        /// <para>
        /// Pauses the calling thread for at least <c>pauseNanos</c> nanoseconds unless the merge
        /// is aborted or the external condition returns <c>false</c>, in which case control
        /// returns immediately.
        /// </para>
        /// <para>
        /// The external condition is required so that other threads can terminate the pausing
        /// immediately, before <c>pauseNanos</c> expires. We can't rely on just <c>Condition.AwaitNanos(long)</c> alone because it can return due to spurious wakeups too.
        /// </para>
        /// </summary>
        /// <param name="condition">The pause condition that should return false if immediate return from this
        ///     method is needed. Other threads can wake up any sleeping thread by calling <see cref="Wakeup"/>, but it'd fall to sleep for the remainder of the requested time if this
        ///     condition</param>
        public virtual void PauseNanos(long pauseNanos, PauseReason reason, Func<bool> condition)
        {
            long start = JavaSystem.NanoTime();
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
                timeUpdate.AddAndGet(JavaSystem.NanoTime() - start);
            }
        }

        /// <summary>
        /// Request a wakeup for any threads stalled in <see cref="PauseNanos"/>.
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
            IEnumerable<KeyValuePair<PauseReason, AtomicInt64>> entries = pauseTimesNS.GetEntrySet();
            return entries.Stream().Collect<Dictionary<PauseReason, long>>(Collectors.ToMap<KeyValuePair<PauseReason, AtomicInt64>, PauseReason, long>(kv => kv.GetKey(), (e) => e.GetValue().Get()));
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
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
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
        // used by IndexWriter
        /// <summary>
        /// Estimated size in bytes of the merged segment.
        /// </summary>
        private /*volatile*/ long _estimatedMergeBytes;
        /// <summary>
        /// Estimated size in bytes of the merged segment.
        /// </summary>
        public long EstimatedMergeBytes { get { return Interlocked.Read(ref _estimatedMergeBytes); } set { Interlocked.Exchange(ref _estimatedMergeBytes, value); } }
        // Sum of sizeInBytes of all SegmentInfos; set by IW.mergeInit
        internal /*volatile*/ long totalMergeBytes;
        // used by IndexWriter
        private IList<MergeReader> mergeReaders;
        /// <summary>
        /// Segments to be merged.
        /// </summary>
        public readonly IList<SegmentCommitInfo> Segments;
        /// <summary>
        /// Control used to pause/stop/resume the merge thread.
        /// </summary>
        private readonly MergePolicy.OneMergeProgress mergeProgress;
        internal /*volatile*/ long mergeStartNS = -1;

        private volatile bool inputsVerified;

        /// <summary>
        /// <para>
        /// Whether this merge has already verified the checksums of every file of every input, so that a
        /// pass over them need only check that the footer is intact.
        /// </para>
        /// <para>
        /// Each codec opens its merge by checksumming the input files it is about to read, which
        /// costs a full read of them; an ordinary merge therefore reads its inputs twice to write them
        /// once. A merge that runs several passes over the same inputs -- one per output of a
        /// partitioned merge -- would pay that once per pass, and a second verification of the same
        /// bytes cannot find anything the first one missed.
        /// </para>
        /// </summary>
        /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
        public virtual bool AreInputsVerified => inputsVerified;

        /// <summary>
        /// Records that every input of this merge has been verified. Only <see cref="IndexWriter"/> sets this,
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
        /// <param name="segments">List of <see cref="SegmentCommitInfo"/>s to be merged.</param>
        public OneMerge(IEnumerable<SegmentCommitInfo> segments)
        {
            if (segments.IsEmpty())
            {
                throw new Exception("segments must include at least one segment");
            }

            // clone the list, as the in list may be based off original SegmentInfos and may be modified
            this.Segments = ListUtils.CopyOf(segments);
            totalMaxDoc = segments.Stream().MapToInt((i) => i.Info.MaxDoc).Sum();
            mergeProgress = new MergePolicy.OneMergeProgress();
            mergeReaders = ListUtils.Of<MergeReader>();
            usesPooledReaders = true;
        }

        /// <summary>
        /// Create a OneMerge directly from CodecReaders. Used to merge incoming readers in <see cref="IndexWriter.AddIndexes(CodecReader[])"/>. This OneMerge works directly on readers and has an
        /// empty segments list.
        /// </summary>
        /// <param name="codecReaders">Codec readers to merge</param>
        public OneMerge(params CodecReader[] codecReaders)
        {
            IList<MergeReader> readers = new List<MergeReader>(codecReaders.Length);
            int totalDocs = 0;
            foreach (CodecReader r in codecReaders)
            {
                readers.Add(new MergeReader(r, r.LiveDocs));
                totalDocs += r.NumDocs;
            }

            mergeReaders = ListUtils.CopyOf(readers);
            Segments = ListUtils.Of<SegmentCommitInfo>();
            totalMaxDoc = totalDocs;
            mergeProgress = new MergePolicy.OneMergeProgress();
            usesPooledReaders = false;
        }

        /// <summary>
        /// Constructor for wrapping.
        /// </summary>
        protected OneMerge(MergePolicy.OneMerge oneMerge)
        {
            this.Segments = oneMerge.Segments;
            this.mergeReaders = oneMerge.mergeReaders;
            this.totalMaxDoc = oneMerge.totalMaxDoc;
            this.mergeProgress = new MergePolicy.OneMergeProgress();
            this.usesPooledReaders = oneMerge.usesPooledReaders;
        }

        /// <summary>
        /// Called by <see cref="IndexWriter"/> after the merge started and from the thread that will be
        /// executing the merge.
        /// </summary>
        public virtual void MergeInit()
        {
            mergeProgress.SetMergeThread(ThreadWrapper.Create(Thread.CurrentThread));
        }

        /// <summary>
        /// Called by <see cref="IndexWriter"/> after the merge is done and all readers have been closed.
        /// </summary>
        /// <param name="success">true iff the merge finished successfully i.e. was committed</param>
        /// <param name="segmentDropped">true iff the merged segment was dropped since it was fully deleted</param>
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
        /// <para>
        /// Wrap a reader prior to merging in order to add/remove fields or documents.
        /// </para>
        /// <para>
        /// <b>NOTE:</b> It is illegal to reorder doc IDs here, use <see cref="Reorder(CodecReader, Directory, Executor)"/> instead.
        /// </para>
        /// </summary>
        public virtual CodecReader WrapForMerge(CodecReader reader)
        {
            return reader;
        }

        /// <summary>
        /// <para>
        /// Extend this method if you wish to renumber doc IDs. This method will be called when index
        /// sorting is disabled on a merged view of the <see cref="Lucene.Index.MergePolicy.OneMerge"/>. A <c>null</c> return value
        /// indicates that doc IDs should not be reordered.
        /// </para>
        /// <para>
        /// <b>NOTE:</b> Returning a non-null value here disables several optimizations and increases
        /// the merging overhead.
        /// </para>
        /// </summary>
        /// <param name="reader">The reader to reorder.</param>
        /// <param name="dir">The <see cref="Directory"/> of the index, which may be used to create temporary files.</param>
        /// <param name="executor">An executor that can be used to parallelize the reordering logic. May be
        ///     <c>null</c> if no concurrency is supported.</param>
        /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
        public virtual Sorter.DocMap Reorder(CodecReader reader, Directory dir, Executor executor)
        {
            return null;
        }

        /// <summary>
        /// <para>
        /// Expert: split this merge into several output segments, each holding a contiguous doc range of
        /// every input.
        /// </para>
        /// <para>
        /// Returns <c>null</c> (the default) for the usual behaviour of producing exactly one
        /// segment. Called once, <b>after</b> merge readers have been opened, so an implementation may
        /// inspect <see cref="MergeReader"/> to place boundaries on real key values rather than on doc
        /// counts.
        /// </para>
        /// <para>
        /// <b>Cost:</b> bytes written are unaffected -- every document is written exactly once, into
        /// whichever output owns it. Reads depend on whether a format can skip by document range. The
        /// inputs are verified once for the whole merge rather than once per output, and doc values seek
        /// to the range an output owns, so those cost about what an ordinary merge costs.
        /// </para>
        /// <para>
        /// Two formats cannot skip, and each output reads them in full: a terms dictionary is ordered
        /// by term, so a term's postings are spread across every output and masking documents saves
        /// nothing; and a block k-d tree is ordered by value, so no leaf can be skipped by document
        /// range. Both are linear in the output count. Stored fields and term vectors are read by random
        /// access per document, so an output touches only the chunks its own range falls in, plus the
        /// two it straddles -- a constant penalty rather than one that grows with the output count.
        /// </para>
        /// <para>
        /// Note that splitting a merge does not reduce the segment count the way an ordinary merge
        /// does, so a policy that partitions also has to choose merges whose inputs belong to the same
        /// part of the key space; otherwise the same data is merged apart and back together repeatedly.
        /// </para>
        /// <para>
        /// Expressing the split as boundaries rather than arbitrary doc sets makes the two properties
        /// <see cref="IndexWriter"/> depends on structural rather than a caller obligation: the outputs are
        /// <b>disjoint</b> and together <b>cover every document</b>. <see cref="DocRangePartitions"/> checks
        /// the shape, and <see cref="IndexWriter"/> checks it against the inputs.
        /// </para>
        /// <para>
        /// <b>Wrapping policies must delegate this method and <see cref="IsPartitioned"/>.</b> Extend
        /// <see cref="Lucene.Index.MergePolicy.FilterOneMerge"/>, which forwards both; a wrapper that forgets them downgrades the merge
        /// to a single output, with no error unless it goes through <see cref="OneMergeWrappingMergePolicy"/>.
        /// </para>
        /// <para>
        /// An index sort is not required, but it is what makes an output mean something: because
        /// every input is then sorted by the same key, a contiguous doc range is a contiguous key range,
        /// so each output holds a range of keys and is itself correctly sorted. Without one the split is
        /// still well defined -- the documents are simply distributed by position.
        /// </para>
        /// </summary>
        /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
        public virtual DocRangePartitions GetDocRangePartitions(IList<CodecReader> readers)
        {
            return null;
        }

        /// <summary>
        /// Whether this merge produces several segments. Must be cheap: <see cref="IndexWriter"/> calls it to
        /// pick a code path, before merge readers exist.
        /// </summary>
        /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
        public virtual bool IsPartitioned => false;

        /// <summary>
        /// Set by IndexWriter once <see cref="GetDocRangePartitions(IList{CodecReader})"/> has been resolved.
        /// </summary>
        internal int outputCount = 1;

        /// <summary>
        /// Number of segments this merge produces; 1 unless it is partitioned.
        /// </summary>
        public int OutputCount => outputCount;

        /// <summary>
        /// Expert: Sets the <see cref="SegmentCommitInfo"/> of the merged segment. Allows sub-classes to e.g.
        /// <see cref="SegmentInfo.AddDiagnostics(IDictionary{string, string})">add diagnostic</see> properties.
        /// </summary>
        public virtual void SetMergeInfo(SegmentCommitInfo info)
        {
            this.info = info;
        }

        /// <summary>
        /// Expert: sets the <see cref="SegmentCommitInfo"/> of one output of a partitioned merge.
        /// </summary>
        /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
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
        /// Returns every <see cref="SegmentCommitInfo"/> this merge produced: a singleton for a normal merge,
        /// one per output for a partitioned merge. Entries may be null before the merge has run.
        /// </summary>
        /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
        public virtual IList<SegmentCommitInfo> MergeInfos => infos != null ? infos : Collections.SingletonList(info);

        /// <summary>
        /// Returns the <see cref="SegmentCommitInfo"/> for the merged segment, or null if it hasn't been set
        /// yet.
        /// </summary>
        public virtual SegmentCommitInfo MergeInfo => info;

        /// <summary>
        /// Retrieve previous exception set by <see cref="Exception"/>.
        /// <para>Record that an exception occurred while executing this merge</para>
        /// </summary>
        internal virtual Exception Exception
        {
            get
            {
                lock (this)
                {
                    return error;
                }
            }
            set
            {
                lock (this)
                {
                    this.error = value;
                }
            }
        }

        /// <summary>
        /// Returns a readable description of the current merge state.
        /// </summary>
        public virtual string SegString()
        {
            StringBuilder b = new StringBuilder();
            int numSegments = Segments.Count;
            for (int i = 0; i < numSegments; i++)
            {
                if (i > 0)
                {
                    b.Append(' ');
                }

                b.Append(Segments[i].ToString());
            }

            if (info != null)
            {
                b.Append(" into ").Append(info.Info.Name);
            }

            if (maxNumSegments != -1)
            {
                b.Append(" [maxNumSegments=").Append(maxNumSegments).Append(']');
            }

            if (IsAborted)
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
        public virtual long TotalBytesSize => Volatile.Read(ref totalMergeBytes);

        /// <summary>
        /// Returns the total number of documents that are included with this merge. Note that this does
        /// not indicate the number of documents after the merge.
        /// </summary>
        public virtual int TotalNumDocs => totalMaxDoc;

        /// <summary>
        /// Return <see cref="MergeInfo"/> describing this merge.
        /// </summary>
        public virtual MergeInfo GetStoreMergeInfo()
        {
            return new MergeInfo(totalMaxDoc, EstimatedMergeBytes, isExternal, maxNumSegments);
        }

        /// <summary>
        /// Returns true if this merge was or should be aborted.
        /// </summary>
        public virtual bool IsAborted => mergeProgress.IsAborted;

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
            if (IsAborted)
            {
                throw new MergePolicy.MergeAbortedException("merge is aborted: " + SegString());
            }
        }

        /// <summary>
        /// Returns a <see cref="Lucene.Index.MergePolicy.OneMergeProgress"/> instance for this merge, which provides statistics of the
        /// merge threads (run time vs. sleep time) if merging is throttled.
        /// </summary>
        public virtual MergePolicy.OneMergeProgress MergeProgress => mergeProgress;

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
            catch (ExecutionException)
            {
                return false;
            }
            catch (TimeoutException)
            {
                return false;
            }
        }

        /// <summary>
        /// Returns true if the merge has finished or false if it's still running or has not been
        /// started. This method will not block.
        /// </summary>
        internal virtual bool HasFinished => mergeCompleted.IsDone;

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
            if (Asserts.Enabled && !mergeReaders.IsEmpty())
                throw new InvalidOperationException("merge readers must be empty");
            if (Asserts.Enabled && !(mergeCompleted.IsDone == false))
                throw new InvalidOperationException("merge is already done");
            List<MergeReader> readers = new List<MergeReader>(Segments.Count);
            try
            {
                foreach (SegmentCommitInfo info in Segments)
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

        internal virtual IList<MergeReader> MergeReader => mergeReaders;
    }

    /// <summary>
    /// <para>
    /// A <see cref="OneMerge"/> that forwards every behavioural method to another merge.
    /// </para>
    /// <para>
    /// Wrapping a merge by hand is error-prone: a wrapper that forgets to forward <see cref="OneMerge.IsPartitioned"/> and <see cref="OneMerge.GetDocRangePartitions(IList{CodecReader})"/> silently turns a
    /// partitioned merge back into a single-output one. Extend this instead of <see cref="OneMerge"/> when
    /// wrapping, and new behaviour is inherited automatically.
    /// </para>
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public class FilterOneMerge : OneMerge
    {
        /// <summary>
        /// The merge being wrapped.
        /// </summary>
        protected readonly OneMerge @in;

        /// <summary>
        /// Wrap <c>in</c>.
        /// </summary>
        public FilterOneMerge(OneMerge @in) : base(@in)
        {
            this.@in = @in;
        }

        public override bool IsPartitioned => @in.IsPartitioned;

        public override DocRangePartitions GetDocRangePartitions(IList<CodecReader> readers)
        {
            return @in.GetDocRangePartitions(readers);
        }

        public override CodecReader WrapForMerge(CodecReader reader)
        {
            return @in.WrapForMerge(reader);
        }

        public override Sorter.DocMap Reorder(CodecReader reader, Directory dir, Executor executor)
        {
            return @in.Reorder(reader, dir, executor);
        }
    }

    /// <summary>
    /// A MergeSpecification instance provides the information necessary to perform multiple merges. It
    /// simply contains a list of <see cref="OneMerge"/> instances.
    /// </summary>
    public class MergeSpecification
    {
        /// <summary>
        /// The subset of segments to be included in the primitive merge.
        /// </summary>
        public readonly IList<MergePolicy.OneMerge> Merges = new List<MergePolicy.OneMerge>();
        /// <summary>
        /// Sole constructor. Use <see cref="Add(MergePolicy.OneMerge)"/> to add merges.
        /// </summary>
        public MergeSpecification()
        {
        }

        /// <summary>
        /// Adds the provided <see cref="Lucene.Index.MergePolicy.OneMerge"/> to this specification.
        /// </summary>
        public virtual void Add(MergePolicy.OneMerge merge)
        {
            Merges.Add(merge);
        }

        public override string ToString()
        {
            StringBuilder b = new StringBuilder();
            b.Append("MergeSpec:");
            int count = Merges.Count;
            for (int i = 0; i < count; i++)
            {
                b.Append("\n  ").Append(1 + i).Append(": ").Append(Merges[i].SegString());
            }

            return b.ToString();
        }

        internal virtual CompletableFuture<JavaVoid> GetMergeCompletedFutures()
        {
            return CompletableFuture<JavaVoid>.AllOf(Merges.Stream().Map((m) => m.mergeCompleted).ToArray());
        }

        /// <summary>
        /// Waits, until interrupted, for all merges to complete.
        /// </summary>
        internal virtual bool Await()
        {
            try
            {
                CompletableFuture<JavaVoid> future = GetMergeCompletedFutures();
                future.Get();
                return true;
            }
            catch (System.Threading.ThreadInterruptedException e)
            {
                throw new Util.ThreadInterruptedException(e);
            }
            catch (ExecutionException)
            {
                return false;
            }
            catch (OperationCanceledException)
            {
                return false;
            }
        }

        /// <summary>
        /// Waits if necessary for at most the given time for all merges.
        /// </summary>
        internal virtual bool Await(TimeSpan timeout)
        {
            try
            {
                CompletableFuture<JavaVoid> future = GetMergeCompletedFutures();
                future.Get(timeout);
                return true;
            }
            catch (System.Threading.ThreadInterruptedException e)
            {
                throw new Util.ThreadInterruptedException(e);
            }
            catch (ExecutionException)
            {
                return false;
            }
            catch (TimeoutException)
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
                CompletableFuture<JavaVoid> future = GetMergeCompletedFutures();
                future.Get(timeout, unit);
                return true;
            }
            catch (System.Threading.ThreadInterruptedException e)
            {
                throw new Util.ThreadInterruptedException(e);
            }
            catch (ExecutionException)
            {
                return false;
            }
            catch (TimeoutException)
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
        /// Create a <c>MergeException</c>.
        /// </summary>
        public MergeException(string message) : base(message)
        {
        }

        /// <summary>
        /// Create a <c>MergeException</c>.
        /// </summary>
        public MergeException(Exception exc) : base(nameof(MergeException), exc)
        {
        }
    }

    /// <summary>
    /// Thrown when a merge was explicitly aborted because <see cref="IndexWriter.AbortMerges"/> was called.
    /// Normally this exception is privately caught and suppressed by <see cref="IndexWriter"/>.
    /// </summary>
    public class MergeAbortedException : IOException
    {
        /// <summary>
        /// Create a <see cref="Lucene.Index.MergePolicy.MergeAbortedException"/>.
        /// </summary>
        public MergeAbortedException() : base("merge is aborted")
        {
        }

        /// <summary>
        /// Create a <see cref="Lucene.Index.MergePolicy.MergeAbortedException"/> with a specified message.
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
    public virtual SizeUnit SizeUnit => SizeUnit.Bytes;

    /// <summary>
    /// Determine what set of merge operations are now necessary on the index. <see cref="IndexWriter"/>
    /// calls this whenever there is a change to the segments. This call is always synchronized on the
    /// <see cref="IndexWriter"/> instance so only one thread at a time will call this method.
    /// </summary>
    /// <param name="mergeTrigger">the event that triggered the merge</param>
    /// <param name="segmentInfos">the total set of segments in the index</param>
    /// <param name="mergeContext">the IndexWriter to find the merges on</param>
    public abstract MergePolicy.MergeSpecification FindMerges(MergeTrigger? mergeTrigger, SegmentInfos segmentInfos, IMergeContext mergeContext);
    /// <summary>
    /// <para>
    /// Define the set of merge operations to perform on provided codec readers in <see cref="IndexWriter.AddIndexes(CodecReader[])"/>.
    /// </para>
    /// <para>
    /// The merge operation is required to convert provided readers into segments that can be added
    /// to the writer. This API can be overridden in custom merge policies to control the concurrency
    /// for addIndexes. Default implementation creates a single merge operation for all provided
    /// readers (lowest concurrency). Creating a merge for each reader, would provide the highest level
    /// of concurrency possible with the configured merge scheduler.
    /// </para>
    /// </summary>
    /// <param name="readers">CodecReader(s) to merge into the main index</param>
    public virtual MergePolicy.MergeSpecification FindMerges(params CodecReader[] readers)
    {
        MergePolicy.MergeSpecification mergeSpec = new MergePolicy.MergeSpecification();
        mergeSpec.Add(new MergePolicy.OneMerge(readers));
        return mergeSpec;
    }

    /// <summary>
    /// Determine what set of merge operations is necessary in order to merge to <c>&lt;=</c> the
    /// specified segment count. <see cref="IndexWriter"/> calls this when its <see cref="IndexWriter.ForceMerge(int)"/>
    /// method is called. This call is always synchronized on the <see cref="IndexWriter"/> instance so only
    /// one thread at a time will call this method.
    /// </summary>
    /// <param name="segmentInfos">the total set of segments in the index</param>
    /// <param name="maxSegmentCount">requested maximum number of segments in the index</param>
    /// <param name="segmentsToMerge">contains the specific SegmentInfo instances that must be merged away.
    ///     This may be a subset of all SegmentInfos. If the value is True for a given SegmentInfo,
    ///     that means this segment was an original segment present in the to-be-merged index; else, it
    ///     was a segment produced by a cascaded merge.</param>
    /// <param name="mergeContext">the MergeContext to find the merges on</param>
    public abstract MergePolicy.MergeSpecification FindForcedMerges(SegmentInfos segmentInfos, int maxSegmentCount, IDictionary<SegmentCommitInfo, bool> segmentsToMerge, IMergeContext mergeContext);
    /// <summary>
    /// Determine what set of merge operations is necessary in order to expunge all deletes from the
    /// index.
    /// </summary>
    /// <param name="segmentInfos">the total set of segments in the index</param>
    /// <param name="mergeContext">the MergeContext to find the merges on</param>
    public abstract MergePolicy.MergeSpecification FindForcedDeletesMerges(SegmentInfos segmentInfos, IMergeContext mergeContext);
    /// <summary>
    /// <para>
    /// Identifies merges that we want to execute (synchronously) on commit. By default, this will
    /// return <see cref="FindMerges(CodecReader[])">natural merges</see> whose segments are all less than the <see cref="MaxFullFlushMergeSize()">max segment size for full flushes</see>.
    /// </para>
    /// <para>
    /// Any merges returned here will make <see cref="IndexWriter.Commit()"/>, <see cref="IndexWriter.PrepareCommit()"/> or <see cref="IndexWriter.GetReader(bool, bool)"/> block until the
    /// merges complete or until <c>IndexWriterConfig.MaxFullFlushMergeWaitMillis</c> has
    /// elapsed. This may be used to merge small segments that have just been flushed, reducing the
    /// number of segments in the point in time snapshot. If a merge does not complete in the allotted
    /// time, it will continue to execute, and eventually finish and apply to future point in time
    /// snapshot, but will not be reflected in the current one.
    /// </para>
    /// <para>
    /// If a <see cref="OneMerge"/> in the returned <see cref="MergeSpecification"/> includes a segment already
    /// included in a registered merge, then <see cref="IndexWriter.Commit()"/> or <see cref="IndexWriter.PrepareCommit()"/> will throw a <see cref="InvalidOperationException"/>. Use <c>MergeContext.MergingSegments</c> to determine which segments are currently registered to
    /// merge.
    /// </para>
    /// </summary>
    /// <param name="mergeTrigger">the event that triggered the merge (COMMIT or GetReader).</param>
    /// <param name="segmentInfos">the total set of segments in the index (while preparing the commit)</param>
    /// <param name="mergeContext">the MergeContext to find the merges on, which should be used to determine
    ///     which segments are already in a registered merge (see <c>MergeContext.MergingSegments</c>).</param>
    public virtual MergePolicy.MergeSpecification FindFullFlushMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, IMergeContext mergeContext)
    {
        // This returns natural merges that contain segments below the minimum size
        MergePolicy.MergeSpecification mergeSpec = FindMerges(mergeTrigger, segmentInfos, mergeContext);
        if (mergeSpec == null)
        {
            return null;
        }

        MergePolicy.MergeSpecification newMergeSpec = null;
        foreach (MergePolicy.OneMerge oneMerge in mergeSpec.Merges)
        {
            bool belowMaxFullFlushSize = true;
            foreach (SegmentCommitInfo sci in oneMerge.Segments)
            {
                if (GetSize(sci, mergeContext) >= MaxFullFlushMergeSize())
                {
                    belowMaxFullFlushSize = false;
                    break;
                }
            }

            if (belowMaxFullFlushSize)
            {
                if (newMergeSpec == null)
                {
                    newMergeSpec = new MergePolicy.MergeSpecification();
                }

                newMergeSpec.Add(oneMerge);
            }
        }

        return newMergeSpec;
    }

    /// <summary>
    /// Return the byte size of the provided <see cref="SegmentCommitInfo"/>, prorated by percentage of
    /// non-deleted documents.
    /// </summary>
    protected internal virtual long GetSize(SegmentCommitInfo info, IMergeContext mergeContext)
    {
        long byteSize = info.SizeInBytes;
        int delCount = mergeContext.GetNumDeletesToMerge(info);
        if (Asserts.Enabled && !AssertDelCount(delCount, info))
            throw new InvalidOperationException("AssertDelCount(delCount,info)");
        double delRatio = info.Info.MaxDoc <= 0 ? 0D : (double)delCount / (double)info.Info.MaxDoc;
        if (Asserts.Enabled && !(delRatio <= 1.0))
            throw new InvalidOperationException("delRatio<=1.0");
        return (info.Info.MaxDoc <= 0 ? byteSize : (long)(byteSize * (1.0 - delRatio)));
    }

    /// <summary>
    /// Return the maximum size of segments to be included in full-flush merges by the default
    /// implementation of <see cref="FindFullFlushMerges"/>.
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
        if (Asserts.Enabled && !(delCount <= info.Info.MaxDoc))
            throw new InvalidOperationException("delCount: " + delCount + " must be leq than maxDoc: " + info.Info.MaxDoc);
        return true;
    }

    /// <summary>
    /// Returns true if this single info is already fully merged (has no pending deletes, is in the
    /// same dir as the writer, and matches the current compound file setting
    /// </summary>
    protected bool IsMerged(SegmentInfos infos, SegmentCommitInfo info, IMergeContext mergeContext)
    {
        if (Asserts.Enabled && !(mergeContext != null))
            throw new InvalidOperationException("mergeContext!=null");
        int delCount = mergeContext.GetNumDeletesToMerge(info);
        if (Asserts.Enabled && !AssertDelCount(delCount, info))
            throw new InvalidOperationException("AssertDelCount(delCount,info)");
        return delCount == 0 && info.Info.Codec.CompoundFormat.UseCompoundFile(GetSize(info, mergeContext), this) == info.Info.UseCompoundFile;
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
    /// <para>
    /// Returns the number of deletes that a merge would claim on the given segment. This method will
    /// by default return the sum of the del count on disk and the pending delete count. Yet,
    /// subclasses that wrap merge readers might modify this to reflect deletes that are carried over
    /// to the target segment in the case of soft deletes.
    /// </para>
    /// <para>
    /// Soft deletes all deletes to survive across merges in order to control when the soft-deleted
    /// data is claimed.
    /// </para>
    /// </summary>
    /// <param name="info">the segment info that identifies the segment</param>
    /// <param name="delCount">the number deleted documents for this segment</param>
    /// <param name="readerSupplier">a supplier that allows to obtain a <see cref="CodecReader"/> for this segment</param>
    /// <remarks>See <c>IndexWriter.SoftUpdateDocument(Term, IEnumerable{IndexableField}, Field[])</c></remarks>
    /// <seealso cref="IndexWriterConfig.SetSoftDeletesField(string)"/>
    public virtual int GetNumDeletesToMerge(SegmentCommitInfo info, int delCount, IOSupplier<CodecReader> readerSupplier)
    {
        return delCount;
    }

    /// <summary>
    /// Builds a String representation of the given SegmentCommitInfo instances
    /// </summary>
    protected string SegString(IMergeContext mergeContext, IEnumerable<SegmentCommitInfo> infos)
    {
        return StreamSupport.Stream(infos.Spliterator(), false).Map((info) => info.ToString(mergeContext.GetNumDeletedDocs(info) - info.DelCount)).Collect(Collectors.Joining(" "));
    }

    /// <summary>
    /// Print a debug message to <see cref="IMergeContext"/>'s <c>infoStream</c>.
    /// </summary>
    protected void Message(string message, IMergeContext mergeContext)
    {
        if (IsVerbose(mergeContext))
        {
            mergeContext.InfoStream.Message("MP", message);
        }
    }

    /// <summary>
    /// Returns <c>true</c> if the info-stream is in verbose mode
    /// </summary>
    /// <seealso cref="Message(string, IMergeContext)"/>
    protected bool IsVerbose(IMergeContext mergeContext)
    {
        return mergeContext.InfoStream.IsEnabled("MP");
    }

    /// <summary>
    /// This interface represents the current context of the merge selection process. It allows to
    /// access real-time information like the currently merging segments or how many deletes a segment
    /// would claim back if merged. This context might be stateful and change during the execution of a
    /// merge policy's selection processes.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public interface IMergeContext
    {
        /// <summary>
        /// Returns the number of deletes a merge would claim back if the given segment is merged.
        /// </summary>
        /// <param name="info">the segment to get the number of deletes for</param>
        /// <seealso cref="MergePolicy.GetNumDeletesToMerge(SegmentCommitInfo, int, IOSupplier{CodecReader})"/>
        int GetNumDeletesToMerge(SegmentCommitInfo info);
        /// <summary>
        /// Returns the number of deleted documents in the given segments.
        /// </summary>
        int GetNumDeletedDocs(SegmentCommitInfo info);
        /// <summary>
        /// Returns the info stream that can be used to log messages
        /// </summary>
        InfoStream InfoStream { get; }
        /// <summary>
        /// Returns an unmodifiable set of segments that are currently merging.
        /// </summary>
        ISet<SegmentCommitInfo> MergingSegments { get; }
    }

    internal sealed class MergeReader
    {
        internal readonly CodecReader codecReader;
        internal readonly SegmentReader reader;
        internal readonly IBits hardLiveDocs;
        internal MergeReader(SegmentReader reader, IBits hardLiveDocs)
        {
            this.codecReader = reader;
            this.reader = reader;
            this.hardLiveDocs = hardLiveDocs;
        }

        internal MergeReader(CodecReader reader, IBits hardLiveDocs)
        {
            if (typeof(SegmentReader).IsAssignableFrom(reader.GetType()))
            {
                this.reader = (SegmentReader)reader;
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
    /// <para>
    /// Observer for merge operations returned by <see cref="IndexWriter.ForceMergeDeletes(bool)"/>.
    /// Provides methods to query merge status and wait for completion.
    /// </para>
    /// <para>
    /// When no merges are needed, <c>NumMerges</c> returns 0. In this case, <c>Await()</c>
    /// returns <c>true</c> immediately since there is nothing to wait for.
    /// </para>
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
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
        public int NumMerges => spec == null ? 0 : spec.Merges.Count;

        /// <summary>
        /// Returns the number of completed merges in this specification. Useful for tracking merge
        /// progress: <c>NumCompletedMerges / NumMerges</c>.
        /// </summary>
        /// <returns>number of completed merges</returns>
        public int NumCompletedMerges
        {
            get
            {
                if (spec == null)
                {
                    return 0;
                }

                int completed = 0;
                foreach (MergePolicy.OneMerge merge in spec.Merges)
                {
                    if (merge.mergeCompleted.IsDone)
                    {
                        completed++;
                    }
                }

                return completed;
            }
        }

        /// <summary>
        /// Waits for all merges in this specification to complete. Returns immediately if no merges were
        /// scheduled.
        /// </summary>
        /// <returns><c>true</c> if all merges completed successfully or no merges were needed, <c>false</c> on error</returns>
        public bool Await()
        {
            return spec == null || spec.Await();
        }

        /// <summary>
        /// Waits for all merges in this specification to complete, with timeout. Returns immediately if
        /// no merges were scheduled.
        /// </summary>
        /// <param name="timeout">maximum time to wait</param>
        /// <returns><c>true</c> if all merges completed within timeout or no merges were needed, <c>false</c> on timeout or error</returns>
        public bool Await(TimeSpan timeout)
        {
            return spec == null || spec.Await(timeout);
        }

        /// <summary>
        /// Returns a <see cref="Task"/> that completes when all merges finish. Returns an
        /// already-completed task if no merges were scheduled.
        /// </summary>
        /// <returns>task that completes when merges finish</returns>
        public Task AwaitAsync()
        {
            return spec == null ? Task.CompletedTask : spec.GetMergeCompletedFutures().AsTask();
        }

        public override string ToString()
        {
            if (spec == null)
            {
                return "MergeObserver: no merges";
            }

            return String.Format(Locale.Root, "MergeObserver: {0} merges\n{1}", NumMerges, spec.ToString());
        }
    }
}

/// <summary>
/// Enum representing the unit of measurement used by a merge policy for segment size.
/// </summary>
public enum SizeUnit
{
    /// <summary>
    /// Size measured in bytes
    /// </summary>
    Bytes,
    /// <summary>
    /// Size measured in document count
    /// </summary>
    Docs
}
