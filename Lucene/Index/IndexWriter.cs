using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using Lucene.Analysis;
using Lucene.Codecs;
using Lucene.Documents;
using Lucene.Documents.Columns;
using Lucene.Internal.Hppc;
using Lucene.Internal.Tests;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;
using static Lucene.Index.IndexWriterConfig;
using static Lucene.Index.MergePolicy;
using static Lucene.Index.Sorter;
using static Lucene.Search.DocIdSetIterator;
using static Lucene.Util.ByteBlockPool;

namespace Lucene.Index;

/// <summary>
/// <para>
/// An <c>IndexWriter</c> creates and maintains an index.
/// </para>
/// <para>
/// The <see cref="OpenMode"/> option on <see cref="IndexWriterConfig.SetOpenMode(IndexWriterConfig.OpenMode)"/> determines
/// whether a new index is created, or whether an existing index is opened. Note that you can open an
/// index with <c>OpenMode.CREATE</c> even while readers are using the index. The old readers will
/// continue to search the "point in time" snapshot they had opened, and won't see the newly created
/// index until they re-open. If <c>OpenMode.CREATE_OR_APPEND</c> is used IndexWriter will create a
/// new index if there is not already an index at the provided path and otherwise open the existing
/// index.
/// </para>
/// <para>
/// In either case, documents are added with addDocument and
/// removed with <c>DeleteDocuments(Term[])</c> or <c>DeleteDocuments(Query[])</c>. A document
/// can be updated with updateDocument (which just deletes
/// and then adds the entire document). When finished adding, deleting and updating documents, close should be called. 
/// </para>
/// <para>
/// Each method that changes the index returns a <c>long</c> sequence number, which expresses the
/// effective order in which each change was applied. <c>Commit</c> also returns a sequence number,
/// describing which changes are in the commit point and which are not. Sequence numbers are
/// transient (not saved into the index in any way) and only valid within a single <c>IndexWriter</c> instance. 
/// </para>
/// <para>
/// These changes are buffered in memory and periodically flushed to the <see cref="Directory"/> (during
/// the above method calls). A flush is triggered when there are enough added documents since the
/// last flush. Flushing is triggered either by RAM usage of the documents (see <see cref="IndexWriterConfig.SetRAMBufferSizeMB"/>) or the number of added documents (see <see cref="IndexWriterConfig.SetMaxBufferedDocs(int)"/>). The default is to flush when RAM usage hits <see cref="IndexWriterConfig.DEFAULT_RAM_BUFFER_SIZE_MB"/> MB. For best indexing speed you should flush by RAM
/// usage with a large RAM buffer. In contrast to the other flush options <see cref="IndexWriterConfig.SetRAMBufferSizeMB"/> and <see cref="IndexWriterConfig.SetMaxBufferedDocs(int)"/>,
/// deleted terms won't trigger a segment flush. Note that flushing just moves the internal buffered
/// state in IndexWriter into the index, but these changes are not visible to IndexReader until
/// either <c>Commit()</c> or <c>Dispose</c> is called. A flush may also trigger one or more
/// segment merges, which by default run within a background thread so as not to block the
/// addDocument calls (see below for changing the <see cref="MergeScheduler"/>).
/// </para>
/// <para>
/// Opening an <c>IndexWriter</c> creates a lock file for the directory in use. Trying to
/// open another <c>IndexWriter</c> on the same directory will lead to a <see cref="LockObtainFailedException"/>. 
/// </para>
/// <para>
/// Expert: <c>IndexWriter</c> allows an optional <see cref="IndexDeletionPolicy"/> implementation
/// to be specified. You can use this to control when prior commits are deleted from the index. The
/// default policy is <see cref="KeepOnlyLastCommitDeletionPolicy"/> which removes all prior commits as
/// soon as a new commit is done. Creating your own policy can allow you to explicitly keep previous
/// "point in time" commits alive in the index for some time, either because this is useful for your
/// application, or to give readers enough time to refresh to the new commit without having the old
/// commit deleted out from under them. The latter is necessary when multiple computers take turns
/// opening their own <c>IndexWriter</c> and <c>IndexReader</c>s against a single shared index
/// mounted via remote filesystems like NFS which do not support "delete on last close" semantics. A
/// single computer accessing an index via NFS is fine with the default deletion policy since NFS
/// clients emulate "delete on last close" locally. That said, accessing an index via NFS will likely
/// result in poor performance compared to a local IO device. 
/// </para>
/// <para>
/// Expert: <c>IndexWriter</c> allows you to separately change the <see cref="MergePolicy"/> and
/// the <see cref="MergeScheduler"/>. The <see cref="MergePolicy"/> is invoked whenever there are changes to the
/// segments in the index. Its role is to select which merges to do, if any, and return a <see cref="MergePolicy.MergeSpecification"/> describing the merges. The default is <see cref="LogByteSizeMergePolicy"/>. Then, the <see cref="MergeScheduler"/> is invoked with the requested merges
/// and it decides when and how to run the merges. The default is <see cref="ConcurrentMergeScheduler"/>.
/// </para>
/// <para>
/// <b>NOTE</b>: if you hit an Error, or disaster strikes during a checkpoint then IndexWriter
/// will close itself. This is a defensive measure in case any internal state (buffered documents,
/// deletions, reference counts) were corrupted. Any subsequent calls will throw an
/// AlreadyClosedException. 
/// </para>
/// <para>
/// <b>NOTE</b>: <see cref="IndexWriter"/> instances are completely thread safe, meaning multiple
/// threads can call any of its methods, concurrently. If your application requires external
/// synchronization, you should <b>not</b> synchronize on the <c>IndexWriter</c> instance as
/// this may cause deadlock; use your own (non-Lucene) objects instead.
/// </para>
/// <para>
/// <b>NOTE</b>: If you call <c>Thread.interrupt()</c> on a thread that's within
/// IndexWriter, IndexWriter will try to catch this (eg, if it's in a wait() or Thread.sleep()), and
/// will then throw the unchecked exception <see cref="ThreadInterruptedException"/> and <b>clear</b> the
/// interrupt status on the thread.
/// </para>
/// </summary>
public class IndexWriter : IDisposable, TwoPhaseCommit, Accountable, MergePolicy.MergeContext
{
    // We defensively subtract 128 to be well below the lowest
    // ArrayUtil.MAX_ARRAY_LENGTH on "typical" JVMs.  We don't just use
    // ArrayUtil.MAX_ARRAY_LENGTH here because this can vary across JVMs:
    /// <summary>
    /// Hard limit on the maximum number of documents that may be added to the index. If you try to add
    /// more than this you'll hit <c>IllegalArgumentException</c>.
    /// </summary>
    public static readonly int MAX_DOCS = int.MaxValue - 128;
    /// <summary>
    /// Maximum value of the token position in an indexed field.
    /// </summary>
    public static readonly int MAX_POSITION = int.MaxValue - 128;
    // Use package-private instance var to enforce the limit so testing
    // can use less electricity:
    private static int actualMaxDocs = MAX_DOCS;
    /// <summary>
    /// Used only for testing.
    /// </summary>
    internal static void SetMaxDocs(int maxDocs)
    {
        if (maxDocs > MAX_DOCS)
        {
            // Cannot go higher than the hard max:
            throw new ArgumentException("maxDocs must be <= IndexWriter.MAX_DOCS=" + MAX_DOCS + "; got: " + maxDocs);
        }

        IndexWriter.actualMaxDocs = maxDocs;
    }

    internal static int GetActualMaxDocs()
    {
        return IndexWriter.actualMaxDocs;
    }

    /// <summary>
    /// Used only for testing.
    /// </summary>
    private readonly bool enableTestPoints;
    private static readonly int UNBOUNDED_MAX_MERGE_SEGMENTS = -1;
    /// <summary>
    /// Name of the write lock in the index.
    /// </summary>
    public static readonly string WRITE_LOCK_NAME = "write.lock";
    /// <summary>
    /// Key for the source of a segment in the <see cref="SegmentInfo.GetDiagnostics()">diagnostics</see>.
    /// </summary>
    public static readonly string SOURCE = "source";
    /// <summary>
    /// Source of a segment which results from a merge of other segments.
    /// </summary>
    public const string SOURCE_MERGE = "merge";
    /// <summary>
    /// Source of a segment which results from a flush.
    /// </summary>
    public const string SOURCE_FLUSH = "flush";
    /// <summary>
    /// Source of a segment which results from a call to <see cref="AddIndexes(CodecReader[])"/>.
    /// </summary>
    public static readonly string SOURCE_ADDINDEXES_READERS = "addIndexes(CodecReader...)";
    /// <summary>
    /// Absolute hard maximum length for a term, in bytes once encoded as UTF8. If a term arrives from
    /// the analyzer longer than this length, an <c>IllegalArgumentException</c> is thrown and a
    /// message is printed to infoStream, if set (see <see cref="IndexWriterConfig.SetInfoStream(InfoStream)"/>).
    /// </summary>
    public static readonly int MAX_TERM_LENGTH = BYTE_BLOCK_SIZE - 2;
    /// <summary>
    /// Maximum length string for a stored field.
    /// </summary>
    public static readonly int MAX_STORED_STRING_LENGTH = ArrayUtil.MAX_ARRAY_LENGTH / UnicodeUtil.MAX_UTF8_BYTES_PER_CHAR;
    // when unrecoverable disaster strikes, we populate this with the reason why we had to close the
    // IndexWriter
    private readonly AtomicReference<Exception> tragedy = new AtomicReference<Exception>(null);
    // original user directory
    private readonly Directory directoryOrig;
    // wrapped with additional checks
    private readonly Directory directory;
    // increments every time a change is completed
    private readonly AtomicInt64 changeCount = new AtomicInt64();
    // last changeCount that was committed
    private /*volatile*/ long lastCommitChangeCount;
    // list of segmentInfo we will fallback to if the commit fails
    private IList<SegmentCommitInfo> rollbackSegments;
    // set when a commit is pending (after prepareCommit() & before commit())
    private volatile SegmentInfos pendingCommit;
    private /*volatile*/ long pendingSeqNo;
    private /*volatile*/ long pendingCommitChangeCount;
    private ICollection<string> filesToCommit;
    private readonly SegmentInfos segmentInfos;
    internal readonly FieldInfos.FieldNumbers globalFieldNumberMap;

    // Ahead of Java: #16810, updates of a field that existing segments are sorted by are refused, not only
    // of one in the configured index sort, which may be another or none
    private readonly ConcurrentDictionary<string, Sort> segmentIndexSorts = new();

    internal readonly DocumentsWriter docWriter;
    private readonly EventQueue eventQueue;
    private readonly MergeScheduler.MergeSource mergeSource;
    private readonly AddIndexesMergeSource addIndexesMergeSource;
    private readonly System.Threading.Lock writeDocValuesLock = new System.Threading.Lock();

    /// <summary>
    /// Queue for internal atomic events. See <see cref="DocumentsWriter"/> for details. Events are executed
    /// concurrently and no order is guaranteed. Each event should only rely on the serializability
    /// within its process method. All actions that must happen before or after a certain action must
    /// be encoded inside the <c>IOConsumer.Accept</c> implementation.
    /// </summary>
    internal sealed class EventQueue : IDisposable
    {
        private volatile bool closed;
        // we use a semaphore here instead of simply synced methods to allow
        // events to be processed concurrently by multiple threads such that all events
        // for a certain thread are processed once the thread returns from IW
        private readonly Support.Semaphore permits = new Support.Semaphore(int.MaxValue);
        private readonly ConcurrentQueue<IOConsumer<IndexWriter>> queue = new ConcurrentQueue<IOConsumer<IndexWriter>>();
        private readonly IndexWriter writer;
        internal EventQueue(IndexWriter writer)
        {
            this.writer = writer;
        }

        private void Acquire()
        {
            if (permits.TryAcquire() == false)
            {
                throw new ObjectDisposedException("queue is closed");
            }

            if (closed)
            {
                permits.Release();
                throw new ObjectDisposedException("queue is closed");
            }
        }

        internal bool Add(IOConsumer<IndexWriter> @event)
        {
            Acquire();
            try
            {
                return queue.Add(@event);
            }
            finally
            {
                permits.Release();
            }
        }

        internal void ProcessEvents()
        {
            Acquire();
            try
            {
                ProcessEventsInternal();
            }
            finally
            {
                permits.Release();
            }
        }

        private void ProcessEventsInternal()
        {
            if (Asserts.Enabled && !(int.MaxValue - permits.AvailablePermits() > 0))
                throw new InvalidOperationException("must acquire a permit before processing events");
            IOConsumer<IndexWriter> @event;
            while ((@event = queue.Poll()) != null)
            {
                @event(writer);
            }
        }

        public void Dispose()
        {
            lock (this)
            {
                // synced to prevent double closing
                if (Asserts.Enabled && !(closed == false))
                    throw new InvalidOperationException("we should never close this twice");
                closed = true;
                // it's possible that we close this queue while we are in a processEvents call
                if (writer.GetTragicException() != null)
                {
                    // we are already handling a tragic exception let's drop it all on the floor and return
                    queue.Clear();
                }
                else
                {
                    // now we acquire all the permits to ensure we are the only one processing the queue
                    try
                    {
                        permits.Acquire(int.MaxValue);
                    }
                    catch (System.Threading.ThreadInterruptedException e)
                    {
                        throw new Util.ThreadInterruptedException(e);
                    }

                    try
                    {
                        ProcessEventsInternal();
                    }
                    finally
                    {
                        permits.Release(int.MaxValue);
                    }
                }
            }
        }
    }

    private readonly IndexFileDeleter deleter;
    // used by forceMerge to note those needing merging
    private readonly Dictionary<SegmentCommitInfo, bool> segmentsToMerge = new Dictionary<SegmentCommitInfo, bool>();
    private int mergeMaxNumSegments;
    private Lucene.Store.Lock writeLock;
    private volatile bool closed;
    private volatile bool closing;
    private readonly AtomicBoolean maybeMerge = new AtomicBoolean();
    private IEnumerable<KeyValuePair<string, string>> commitUserData;
    // Holds all SegmentInfo instances currently involved in
    // merges
    private readonly HashSet<SegmentCommitInfo> mergingSegments = new HashSet<SegmentCommitInfo>();
    private readonly MergeScheduler mergeScheduler;
    private readonly HashSet<SegmentMerger> runningAddIndexesMerges = new HashSet<SegmentMerger>();
    private readonly ArrayDeque<MergePolicy.OneMerge> pendingMerges = new ArrayDeque<MergePolicy.OneMerge>();
    private readonly HashSet<MergePolicy.OneMerge> runningMerges = new HashSet<MergePolicy.OneMerge>();
    private readonly IList<MergePolicy.OneMerge> mergeExceptions = new List<MergePolicy.OneMerge>();
    private readonly Merges merges;
    private long mergeGen;
    private bool didMessageState;
    private readonly AtomicInt32 flushCount = new AtomicInt32();
    private readonly AtomicInt32 flushDeletesCount = new AtomicInt32();
    private readonly ReaderPool readerPool;
    private readonly BufferedUpdatesStream bufferedUpdatesStream;
    private readonly IndexWriterEventListener eventListener;
    /// <summary>
    /// Counts how many merges have completed; this is used by <see cref="ForceApply(FrozenBufferedUpdates)"/> to handle concurrently apply deletes/updates with merges
    /// completing.
    /// </summary>
    private readonly AtomicInt64 mergeFinishedGen = new AtomicInt64();
    // The instance that was passed to the constructor. It is saved only in order
    // to allow users to query IndexWriter settings.
    private readonly LiveIndexWriterConfig config;
    /// <summary>
    /// System.nanoTime() when commit started; used to write an infoStream message about how long the
    /// commit took.
    /// </summary>
    private long startCommitTime;
    /// <summary>
    /// How many documents are in the index, or are in the process of being added (reserved). E.g.,
    /// operations like addIndexes will first reserve the right to add N docs, before they actually
    /// change the index, much like how hotels place an "authorization hold" on your credit card to
    /// make sure they can later charge you when you check out.
    /// </summary>
    private readonly AtomicInt64 pendingNumDocs = new AtomicInt64();
    private readonly bool softDeletesEnabled;
    private readonly DocumentsWriter.FlushNotifications flushNotifications;
    private sealed class AnonymousFlushNotifications : DocumentsWriter.FlushNotifications
    {
        public void DeleteUnusedFiles(ICollection<string> files)
        {
            this.pclass.eventQueue.Add((w) => w.DeleteNewFiles(files));
        }

        public void FlushFailed(SegmentInfo info)
        {
            this.pclass.eventQueue.Add((w) => w.FlushFailed(info));
        }

        public void AfterSegmentsFlushed()
        {
            this.pclass.PublishFlushedSegments(false);
        }

        public void OnTragicEvent(Exception @event, string message)
        {
            this.pclass.OnTragicEvent(@event, message);
        }

        public void OnDeletesApplied()
        {
            this.pclass.eventQueue.Add((w) =>
            {
                try
                {
                    w.PublishFlushedSegments(true);
                }
                finally
                {
                    this.pclass.flushCount.IncrementAndGet();
                }
            });
        }

        public void OnTicketBacklog()
        {
            this.pclass.eventQueue.Add((w) => w.PublishFlushedSegments(true));
        }

        private readonly IndexWriter pclass;
        public AnonymousFlushNotifications(IndexWriter pclass)
        {
            this.pclass = pclass;
        }
    }

    /// <summary>
    /// <para>
    /// Expert: returns a readonly reader, covering all committed as well as un-committed changes to
    /// the index. This provides "near real-time" searching, in that changes made during an IndexWriter
    /// session can be quickly made available for searching without closing the writer nor calling
    /// <see cref="Commit"/>.
    /// </para>
    /// <para>
    /// Note that this is functionally equivalent to calling <see cref="Commit"/> and then opening a new
    /// reader. But the turnaround time of this method should be faster since it avoids the potentially
    /// costly <see cref="Commit"/>.
    /// </para>
    /// <para>
    /// You must close the <see cref="IndexReader"/> returned by this method once you are done using it.
    /// </para>
    /// <para>
    /// It's <i>near</i> real-time because there is no hard guarantee on how quickly you can get a
    /// new reader after making changes with IndexWriter. You'll have to experiment in your situation
    /// to determine if it's fast enough. As this is a new and experimental feature, please report back
    /// on your findings so we can learn, improve and iterate.
    /// </para>
    /// <para>
    /// The resulting reader supports <see cref="DirectoryReader.OpenIfChanged(DirectoryReader)"/>, but that call will
    /// simply forward back to this method (though this may change in the future).
    /// </para>
    /// <para>
    /// The very first time this method is called, this writer instance will make every effort to
    /// pool the readers that it opens for doing merges, applying deletes, etc. This means additional
    /// resources (RAM, file descriptors, CPU time) will be consumed.
    /// </para>
    /// <para>
    /// For lower latency on reopening a reader, you should call <see cref="IndexWriterConfig.SetMergedSegmentWarmer"/> to pre-warm a newly merged segment before it's
    /// committed to the index. This is important for minimizing index-to-search delay after a large
    /// merge.
    /// </para>
    /// <para>
    /// If an addIndexes* call is running in another thread, then this reader will only search those
    /// segments from the foreign index that have been successfully copied over, so far.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: Once the writer is closed, any outstanding readers may continue to be used.
    /// However, if you attempt to reopen any of those readers, you'll hit an <see cref="ObjectDisposedException"/>.
    /// </para>
    /// </summary>
    /// <returns>IndexReader that covers the entire index plus all changes made so far by this
    ///     IndexWriter instance</returns>
    /// <exception cref="IOException">If there is a low-level I/O error</exception>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    internal virtual DirectoryReader GetReader(bool applyAllDeletes, bool writeAllDeletes)
    {
        EnsureOpen();
        if (writeAllDeletes && applyAllDeletes == false)
        {
            throw new ArgumentException("applyAllDeletes must be true when writeAllDeletes=true");
        }

        long tStart = JavaSystem.CurrentTimeMillis();
        if (infoStream.IsEnabled("IW"))
        {
            infoStream.Message("IW", "flush at getReader");
        }

        // Do this up front before flushing so that the readers
        // obtained during this flush are pooled, the first time
        // this method is called:
        readerPool.EnableReaderPooling();
        StandardDirectoryReader r = null;
        DoBeforeFlush();
        bool anyChanges;
        long maxFullFlushMergeWaitMillis = config.GetMaxFullFlushMergeWaitMillis();
        /*
         * for releasing a NRT reader we must ensure that
         * DW doesn't add any segments or deletes until we are
         * done with creating the NRT DirectoryReader.
         * We release the two stage full flush after we are done opening the
         * directory reader!
         */
        MergePolicy.MergeSpecification onGetReaderMerges = null;
        AtomicBoolean stopCollectingMergedReaders = new AtomicBoolean(false);
        Dictionary<string, SegmentReader> mergedReaders = new Dictionary<string, SegmentReader>();
        Dictionary<string, SegmentReader> openedReadOnlyClones = new Dictionary<string, SegmentReader>();
        // this function is used to control which SR are opened in order to keep track of them
        // and to reuse them in the case we wait for merges in this getReader call.
        IOFunction<SegmentCommitInfo, SegmentReader> readerFactory = (sci) =>
        {
            ReadersAndUpdates rld = GetPooledInstance(sci, true);
            try
            {
                if (Asserts.Enabled && !ThreadingUtils.HoldsLock(this))
                    throw new InvalidOperationException("Thread.HoldsLock(this)");
                SegmentReader segmentReader = rld.GetReadOnlyClone(IOContext.DEFAULT);
                // only track this if we actually do fullFlush merges
                if (maxFullFlushMergeWaitMillis > 0)
                {
                    openedReadOnlyClones.Put(sci.info.name, segmentReader);
                }

                return segmentReader;
            }
            finally
            {
                Release(rld);
            }
        };
        IDisposable onGetReaderMergeResources = WrapperUtils.Create(() =>
        {
        });
        SegmentInfos openingSegmentInfos = null;
        try
        {
            /* This is the essential part of the getReader method. We need to take care of the following things:
             *  - flush all currently in-memory DWPTs to disk
             *  - apply all deletes & updates to new and to the existing DWPTs
             *  - prevent flushes and applying deletes of concurrently indexing DWPTs to be applied
             *  - open an SDR on the updated SIS
             *
             * in order to prevent concurrent flushes we call DocumentsWriter#flushAllThreads that swaps out the deleteQueue
             *  (this enforces a happens before relationship between this and the subsequent full flush) and informs the
             * FlushControl (#markForFullFlush()) that it should prevent any new DWPTs from flushing until we are \
             * done (DocumentsWriter#finishFullFlush(boolean)). All this is guarded by the fullFlushLock to prevent multiple
             * full flushes from happening concurrently. Once the DocWriter has initiated a full flush we can sequentially flush
             * and apply deletes & updates to the written segments without worrying about concurrently indexing DWPTs. The important
             * aspect is that it all happens between DocumentsWriter#flushAllThread() and DocumentsWriter#finishFullFlush(boolean)
             * since once the flush is marked as done deletes start to be applied to the segments on disk without guarantees that
             * the corresponding added documents (in the update case) are flushed and visible when opening an SDR.
             */
            lock (fullFlushLock)
            {
                try
                {
                    // TODO: should we somehow make the seqNo available in the returned NRT reader?
                    anyChanges = docWriter.FlushAllThreads() < 0;
                    if (anyChanges == false)
                    {
                        // prevent double increment since docWriter#doFlush increments the flushcount
                        // if we flushed anything.
                        flushCount.IncrementAndGet();
                    }

                    PublishFlushedSegments(true);
                    ProcessEvents(false);
                    if (applyAllDeletes)
                    {
                        ApplyAllDeletesAndUpdates();
                    }

                    lock (this)
                    {
                        // NOTE: we cannot carry doc values updates in memory yet, so we always must write them
                        // through to disk and re-open each
                        // SegmentReader:
                        // TODO: we could instead just clone SIS and pull/incref readers in sync'd block, and
                        // then do this w/o IW's lock?
                        // Must do this sync'd on IW to prevent a merge from completing at the last second and
                        // failing to write its DV updates:
                        WriteReaderPool(writeAllDeletes);
                        // Prevent segmentInfos from changing while opening the
                        // reader; in theory we could instead do similar retry logic,
                        // just like we do when loading segments_N
                        r = StandardDirectoryReader.Open(this, readerFactory, segmentInfos, applyAllDeletes, writeAllDeletes);
                        if (infoStream.IsEnabled("IW"))
                        {
                            infoStream.Message("IW", "return reader version=" + r.GetVersion() + " reader=" + r);
                        }

                        if (maxFullFlushMergeWaitMillis > 0)
                        {
                            // we take the SIS from the reader which has already pruned away fully deleted readers
                            // this makes pulling the readers below after the merge simpler since we can be safe
                            // that
                            // they are not closed. Every segment has a corresponding SR in the SDR we opened if
                            // we use
                            // this SIS
                            // we need to do this rather complicated management of SRs and infos since we can't
                            // wait for merges
                            // while we hold the fullFlushLock since the merge might hit a tragic event and that
                            // must not be reported
                            // while holding that lock. Merging outside of the lock ie. after calling
                            // docWriter.finishFullFlush(boolean) would
                            // yield wrong results because deletes might sneak in during the merge
                            openingSegmentInfos = r.GetSegmentInfos().Clone();
                            onGetReaderMerges = PreparePointInTimeMerge(openingSegmentInfos, stopCollectingMergedReaders.Get, MergeTrigger.GET_READER, (sci) =>
                            {
                                if (Asserts.Enabled && !(stopCollectingMergedReaders.Get() == false))
                                    throw new InvalidOperationException("illegal state  merge reader must be not pulled since we already stopped waiting for merges");
                                SegmentReader apply = readerFactory(sci);
                                mergedReaders.Put(sci.info.name, apply);
                                // we need to incRef the files of the opened SR otherwise it's possible that
                                // another merge
                                // removes the segment before we pass it on to the SDR
                                deleter.IncRef(sci.Files());
                            });
                            onGetReaderMergeResources = WrapperUtils.Create(() =>
                            {
                                // this needs to be closed once after we are done. In the case of an exception
                                // it releases
                                // all resources, closes the merged readers and decrements the files references.
                                // this only happens for readers that haven't been removed from the
                                // mergedReaders and release elsewhere
                                lock (this)
                                {
                                    stopCollectingMergedReaders.Set(true);
                                    IOUtils.Dispose(mergedReaders.Values().Stream().FlatMap((sr) => Stream<IDisposable>.Of(WrapperUtils.Create(() => deleter.DecRef(sr.GetSegmentInfo().Files())), sr)).ToList());
                                }
                            });
                        }
                    }
                }
                catch (Exception t)
                {
                    // Uh oh, tidy up then rethrow
                    docWriter.FinishFullFlush(false);
                    if (infoStream.IsEnabled("IW"))
                    {
                        infoStream.Message("IW", "hit exception during NRT reader: " + t);
                    }

                    throw;
                }

                // Done: finish the full flush!
                if (Asserts.Enabled && !ThreadingUtils.HoldsLock(fullFlushLock))
                    throw new InvalidOperationException("Thread.HoldsLock(fullFlushLock)");
                docWriter.FinishFullFlush(true);
                ProcessEvents(false);
                DoAfterFlush();
            }

            if (onGetReaderMerges != null)
            {
                // only relevant if we do merge on getReader
                StandardDirectoryReader mergedReader = FinishGetReaderMerge(stopCollectingMergedReaders, mergedReaders, openedReadOnlyClones, openingSegmentInfos, applyAllDeletes, writeAllDeletes, onGetReaderMerges, maxFullFlushMergeWaitMillis);
                if (mergedReader != null)
                {
                    try
                    {
                        r.Dispose();
                    }
                    finally
                    {
                        r = mergedReader;
                    }
                }
            }

            anyChanges |= maybeMerge.GetAndSet(false);
            if (anyChanges)
            {
                MaybeMerge(config.GetMergePolicy(), MergeTrigger.FULL_FLUSH, UNBOUNDED_MAX_MERGE_SEGMENTS);
            }

            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "getReader took " + (JavaSystem.CurrentTimeMillis() - tStart) + " ms");
            }
        }
        catch (Exception t)
        {
            if (t.IsBad())
            {
                OnTragicEvent(t, "getReader");
            }

            try
            {
                IOUtils.CloseWhileSuppressingExceptions(t, r, onGetReaderMergeResources);
            }
            finally
            {
                // do the rollback, even if an Error is thrown during close above
                MaybeCloseOnTragicEvent();
            }

            throw;
        }

        onGetReaderMergeResources.Dispose();
        return r;
    }

    private StandardDirectoryReader FinishGetReaderMerge(AtomicBoolean stopCollectingMergedReaders, Dictionary<string, SegmentReader> mergedReaders, Dictionary<string, SegmentReader> openedReadOnlyClones, SegmentInfos openingSegmentInfos, bool applyAllDeletes, bool writeAllDeletes, MergePolicy.MergeSpecification pointInTimeMerges, long maxCommitMergeWaitMillis)
    {
        if (Asserts.Enabled && !(openingSegmentInfos != null))
            throw new InvalidOperationException("openingSegmentInfos!=null");
        mergeScheduler.Merge(mergeSource, MergeTrigger.GET_READER);
        pointInTimeMerges.Await(maxCommitMergeWaitMillis, TimeUnit.MILLISECONDS);
        lock (this)
        {
            stopCollectingMergedReaders.Set(true);
            StandardDirectoryReader reader = MaybeReopenMergedNRTReader(mergedReaders, openedReadOnlyClones, openingSegmentInfos, applyAllDeletes, writeAllDeletes);
            IOUtils.Dispose(mergedReaders.Values());
            mergedReaders.Clear();
            return reader;
        }
    }

    private StandardDirectoryReader MaybeReopenMergedNRTReader(Dictionary<string, SegmentReader> mergedReaders, Dictionary<string, SegmentReader> openedReadOnlyClones, SegmentInfos openingSegmentInfos, bool applyAllDeletes, bool writeAllDeletes)
    {
        if (Asserts.Enabled && !ThreadingUtils.HoldsLock(this))
            throw new InvalidOperationException("Thread.HoldsLock(this)");
        if (mergedReaders.IsEmpty() == false)
        {
            ICollection<string> files = new List<string>();
            try
            {
                return StandardDirectoryReader.Open(this, (IOFunction<SegmentCommitInfo, SegmentReader>)((sci) =>
                {
                    // as soon as we remove the reader and return it the StandardDirectoryReader#open
                    // will take care of closing it. We only need to handle the readers that remain in the
                    // mergedReaders map and close them.
                    SegmentReader remove = mergedReaders.RemoveAt(sci.info.name);
                    if (remove == null)
                    {
                        remove = openedReadOnlyClones.RemoveAt(sci.info.name);
                        if (Asserts.Enabled && !(remove != null))
                            throw new InvalidOperationException("remove!=null");
                        // each of the readers we reuse from the previous reader needs to be incRef'd
                        // since we reuse them but don't have an implicit incRef in the SDR:open call
                        remove.IncRef();
                    }
                    else
                    {
                        files.AddAll((IEnumerable<string>)remove.GetSegmentInfo().Files());
                    }

                    return remove;
                }), openingSegmentInfos, applyAllDeletes, writeAllDeletes);
            }
            finally
            {
                // now the SDR#open call has incRef'd the files so we can let them go
                deleter.DecRef(files);
            }
        }

        return null;
    }

    public long RamBytesUsed()
    {
        EnsureOpen();
        return docWriter.RamBytesUsed();
    }

    /// <summary>
    /// Returns the number of bytes currently being flushed
    /// </summary>
    public long GetFlushingBytes()
    {
        EnsureOpen();
        return docWriter.GetFlushingBytes();
    }

    internal void WriteSomeDocValuesUpdates()
    {
        if (writeDocValuesLock.TryLock())
        {
            try
            {
                double ramBufferSizeMB = config.GetRAMBufferSizeMB();
                // If the reader pool is > 50% of our IW buffer, then write the updates:
                if (ramBufferSizeMB != IndexWriterConfig.DISABLE_AUTO_FLUSH)
                {
                    long startNS = JavaSystem.NanoTime();
                    long ramBytesUsed = readerPool.RamBytesUsed();
                    if (ramBytesUsed > 0.5 * ramBufferSizeMB * 1024 * 1024)
                    {
                        if (infoStream.IsEnabled("BD"))
                        {
                            infoStream.Message("BD", String.Format(Locale.ROOT, "now write some pending DV updates: {0:F2} MB used vs IWC Buffer {1:F2} MB", ramBytesUsed / 1024.0 / 1024.0, ramBufferSizeMB));
                        }

                        // Sort by largest ramBytesUsed:
                        IList<ReadersAndUpdates> list = readerPool.GetReadersByRam();
                        int count = 0;
                        foreach (ReadersAndUpdates rld in list)
                        {
                            if (ramBytesUsed <= 0.5 * ramBufferSizeMB * 1024 * 1024)
                            {
                                break;
                            }

                            // We need to do before/after because not all RAM in this RAU is used by DV updates,
                            // and
                            // not all of those bytes can be written here:
                            long bytesUsedBefore = rld.ramBytesUsed.Get();
                            if (bytesUsedBefore == 0)
                            {
                                // nothing to do here - lets not acquire the lock
                                continue;
                            }

                            // Only acquire IW lock on each write, since this is a time-consuming operation.  This
                            // way other threads get a chance to run in between our writes.
                            lock (this)
                            {
                                // It's possible that the segment of a reader returned by readerPool#getReadersByRam
                                // is dropped before being processed here. If it happens, we need to skip that
                                // reader.
                                // this is also best effort to free ram, there might be some other thread writing
                                // this rld concurrently
                                // which wins and then if readerPooling is off this rld will be dropped.
                                if (readerPool.Get(rld.info, false) == null)
                                {
                                    continue;
                                }

                                if (rld.WriteFieldUpdates(directory, globalFieldNumberMap, bufferedUpdatesStream.GetCompletedDelGen(), infoStream))
                                {
                                    CheckpointNoSIS();
                                }
                            }

                            long bytesUsedAfter = rld.ramBytesUsed.Get();
                            ramBytesUsed -= bytesUsedBefore - bytesUsedAfter;
                            count++;
                        }

                        if (infoStream.IsEnabled("BD"))
                        {
                            infoStream.Message("BD", String.Format(Locale.ROOT, "done write some DV updates for {0} segments: now {1:F2} MB used vs IWC Buffer {2:F2} MB; took {3:F2} sec", count, readerPool.RamBytesUsed() / 1024.0 / 1024.0, ramBufferSizeMB, (JavaSystem.NanoTime() - startNS) / (double)TimeUnit.SECONDS.ToNanos(1)));
                        }
                    }
                }
            }
            finally
            {
                writeDocValuesLock.Unlock();
            }
        }
    }

    /// <summary>
    /// Obtain the number of deleted docs for a pooled reader. If the reader isn't being pooled, the
    /// segmentInfo's delCount is returned.
    /// </summary>
    public virtual int NumDeletedDocs(SegmentCommitInfo info)
    {
        EnsureOpen(false);
        Validate(info);
        ReadersAndUpdates rld = GetPooledInstance(info, false);
        if (rld != null)
        {
            // get the full count from here since SCI might change concurrently
            return rld.GetDelCount();
        }
        else
        {
            int delCount = info.GetDelCount(softDeletesEnabled);
            if (Asserts.Enabled && !(delCount <= info.info.MaxDoc()))
                throw new InvalidOperationException("delCount: " + delCount + " maxDoc: " + info.info.MaxDoc());
            return delCount;
        }
    }

    /// <summary>
    /// Used internally to throw an <see cref="ObjectDisposedException"/> if this IndexWriter has been closed
    /// or is in the process of closing.
    /// </summary>
    /// <param name="failIfClosing">if true, also fail when <c>IndexWriter</c> is in the process of closing
    ///     (<c>closing=true</c>) but not yet done closing ( <c>closed=false</c>)</param>
    /// <exception cref="ObjectDisposedException">if this IndexWriter is closed or in the process of closing</exception>
    internal void EnsureOpen(bool failIfClosing)
    {
        if (closed || (failIfClosing && closing))
        {
            throw new ObjectDisposedException("this IndexWriter is closed", tragedy.Get());
        }
    }

    /// <summary>
    /// <para>
    /// Used internally to throw an <see cref="ObjectDisposedException"/> if this IndexWriter has been closed
    /// (<c>closed=true</c>) or is in the process of closing (<c>closing=true</c>).
    /// </para>
    /// <para>
    /// Calls <see cref="EnsureOpen(bool)">ensureOpen(true)</see>.
    /// </para>
    /// </summary>
    /// <exception cref="ObjectDisposedException">if this IndexWriter is closed</exception>
    internal void EnsureOpen()
    {
        EnsureOpen(true);
    }

    /// <summary>
    /// <para>
    /// Constructs a new IndexWriter per the settings given in <c>conf</c>. If you want to make
    /// "live" changes to this writer instance, use <see cref="GetConfig()"/>.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> after ths writer is created, the given configuration instance cannot be passed
    /// to another writer.
    /// </para>
    /// </summary>
    /// <param name="d">the index directory. The index is either created or appended according <c>conf.getOpenMode()</c>.</param>
    /// <param name="conf">the configuration settings according to which IndexWriter should be initialized.</param>
    /// <exception cref="IOException">if the directory cannot be read/written to, or if it does not exist and
    ///     <c>conf.getOpenMode()</c> is <c>OpenMode.APPEND</c> or if there is any other
    ///     low-level IO error</exception>
    public IndexWriter(Directory d, IndexWriterConfig conf)
    {
        merges = new Merges(this);
        eventQueue = new EventQueue(this);
        mergeSource = new IndexWriterMergeSource(this);
        addIndexesMergeSource = new AddIndexesMergeSource(this);
        flushNotifications = new AnonymousFlushNotifications(this);
        enableTestPoints = IsEnableTestPoints();
        // prevent reuse by other instances
        conf.SetIndexWriter(this);
        config = conf;
        infoStream = config.GetInfoStream();
        softDeletesEnabled = config.GetSoftDeletesField() != null;
        eventListener = config.GetIndexWriterEventListener();
        // obtain the write.lock. If the user configured a timeout,
        // we wrap with a sleeper and this might take some time.
        writeLock = d.ObtainLock(WRITE_LOCK_NAME);
        try
        {
            directoryOrig = d;
            directory = new LockValidatingDirectoryWrapper(d, writeLock);
            mergeScheduler = config.GetMergeScheduler();
            mergeScheduler.Initialize(infoStream, directoryOrig);
            IndexWriterConfig.OpenMode mode = config.GetOpenMode();
            bool indexExists;
            bool create;
            if (mode == OpenMode.CREATE)
            {
                indexExists = DirectoryReader.IndexExists(directory);
                create = true;
            }
            else if (mode == OpenMode.APPEND)
            {
                indexExists = true;
                create = false;
            }
            else
            {
                // CREATE_OR_APPEND - create only if an index does not exist
                indexExists = DirectoryReader.IndexExists(directory);
                create = !indexExists;
            }

            string[] files = directory.ListAll();
            // Set up our initial SegmentInfos:
            IndexCommit commit = config.GetIndexCommit();
            // Set up our initial SegmentInfos:
            StandardDirectoryReader reader;
            if (commit == null)
            {
                reader = null;
            }
            else
            {
                reader = commit.GetReader();
            }

            if (create)
            {
                if (config.GetIndexCommit() != null)
                {
                    // We cannot both open from a commit point and create:
                    if (mode == OpenMode.CREATE)
                    {
                        throw new ArgumentException("cannot use IndexWriterConfig.setIndexCommit() with OpenMode.CREATE");
                    }
                    else
                    {
                        throw new ArgumentException("cannot use IndexWriterConfig.setIndexCommit() when index has no commit");
                    }
                }

                // Try to read first.  This is to allow create
                // against an index that's currently open for
                // searching.  In this case we write the next
                // segments_N file with no segments:
                SegmentInfos sis = new SegmentInfos(config.GetIndexCreatedVersionMajor());
                if (indexExists)
                {
                    SegmentInfos previous = SegmentInfos.ReadLatestCommit(directory);
                    sis.UpdateGenerationVersionAndCounter(previous);
                }

                segmentInfos = sis;
                rollbackSegments = segmentInfos.CreateBackupSegmentInfos();
                // Record that we have a change (zero out all
                // segments) pending:
                Changed();
            }
            else if (reader != null)
            {
                if (reader.segmentInfos.GetIndexCreatedVersionMajor() < Version.MIN_SUPPORTED_MAJOR)
                {
                    // second line of defence in the case somebody tries to trick us.
                    throw new ArgumentException("createdVersionMajor must be >= " + Version.MIN_SUPPORTED_MAJOR + ", got: " + reader.segmentInfos.GetIndexCreatedVersionMajor());
                }

                if (reader.Directory() != commit.GetDirectory())
                {
                    throw new ArgumentException("IndexCommit's reader must have the same directory as the IndexCommit");
                }

                if (reader.Directory() != directoryOrig)
                {
                    throw new ArgumentException("IndexCommit's reader must have the same directory passed to IndexWriter");
                }

                if (reader.segmentInfos.GetLastGeneration() == 0)
                {
                    // TODO: maybe we could allow this?  It's tricky...
                    throw new ArgumentException("index must already have an initial commit to open from reader");
                }

                // Must clone because we don't want the incoming NRT reader to "see" any changes this writer
                // now makes:
                segmentInfos = reader.segmentInfos.Clone();
                SegmentInfos lastCommit;
                try
                {
                    lastCommit = SegmentInfos.ReadCommit(directoryOrig, segmentInfos.GetSegmentsFileName());
                }
                catch (IOException ioe)
                {
                    throw new ArgumentException("the provided reader is stale: its prior commit file \"" + segmentInfos.GetSegmentsFileName() + "\" is missing from index", ioe);
                }

                if (reader.writer != null)
                {
                    // The old writer better be closed (we have the write lock now!):
                    if (Asserts.Enabled && !reader.writer.closed)
                        throw new InvalidOperationException("reader.writer.closed");
                    // In case the old writer wrote further segments (which we are now dropping),
                    // update SIS metadata so we remain write-once:
                    segmentInfos.UpdateGenerationVersionAndCounter(reader.writer.segmentInfos);
                    lastCommit.UpdateGenerationVersionAndCounter(reader.writer.segmentInfos);
                }

                rollbackSegments = lastCommit.CreateBackupSegmentInfos();
            }
            else
            {
                string lastSegmentsFile = SegmentInfos.GetLastCommitSegmentsFileName(files);
                if (lastSegmentsFile == null)
                {
                    throw new IndexNotFoundException("no segments* file found in " + directory + ": files: " + Arrays.ToString(files));
                }

                // Do not use SegmentInfos.read(Directory) since the spooky
                // retrying it does is not necessary here (we hold the write lock):
                segmentInfos = SegmentInfos.ReadCommit(directoryOrig, lastSegmentsFile);
                if (commit != null)
                {
                    // Swap out all segments, but keep metadata in
                    // SegmentInfos, like version & generation, to
                    // preserve write-once.  This is important if
                    // readers are open against the future commit
                    // points.
                    if (commit.GetDirectory() != directoryOrig)
                    {
                        throw new ArgumentException("IndexCommit's directory doesn't match my directory, expected=" + directoryOrig + ", got=" + commit.GetDirectory());
                    }

                    SegmentInfos oldInfos = SegmentInfos.ReadCommit(directoryOrig, commit.GetSegmentsFileName());
                    segmentInfos.Replace(oldInfos);
                    Changed();
                    if (infoStream.IsEnabled("IW"))
                    {
                        infoStream.Message("IW", "init: loaded commit \"" + commit.GetSegmentsFileName() + "\"");
                    }
                }

                rollbackSegments = segmentInfos.CreateBackupSegmentInfos();
            }

            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "init " + segmentInfos.ToStringVerbose());
            }

            commitUserData = new Dictionary<string, string>(segmentInfos.GetUserData()).EntrySet();
            pendingNumDocs.Set(segmentInfos.TotalMaxDoc());
            // start with previous field numbers, but new FieldInfos
            // NOTE: this is correct even for an NRT reader because we'll pull FieldInfos even for the
            // un-committed segments:
            globalFieldNumberMap = GetFieldNumberMap();
            if (create == false && conf.GetParentField() != null && globalFieldNumberMap.GetFieldNames().IsEmpty() == false && globalFieldNumberMap.GetFieldNames().Contains(conf.GetParentField()) == false)
            {
                throw new ArgumentException("can't add a parent field to an already existing index without a parent field");
            }

            ValidateIndexSort();
            foreach (SegmentCommitInfo info in segmentInfos)
            {
                TrackIndexSort(info.info.GetIndexSort());
            }

            config.GetFlushPolicy().Init(config);
            bufferedUpdatesStream = new BufferedUpdatesStream(infoStream);
            docWriter = new DocumentsWriter(flushNotifications, segmentInfos.GetIndexCreatedVersionMajor(), pendingNumDocs, enableTestPoints, this.NewSegmentName, config, directoryOrig, directory, globalFieldNumberMap);
            readerPool = new ReaderPool(directory, directoryOrig, segmentInfos, globalFieldNumberMap, bufferedUpdatesStream.GetCompletedDelGen, infoStream, conf.GetSoftDeletesField(), reader, config);
            if (config.GetReaderPooling())
            {
                readerPool.EnableReaderPooling();
            }

            // Default deleter (for backwards compatibility) is
            // KeepOnlyLastCommitDeleter:
            // Sync'd is silly here, but IFD asserts we sync'd on the IW instance:
            lock (this)
            {
                deleter = new IndexFileDeleter(files, directoryOrig, directory, config.GetIndexDeletionPolicy(), segmentInfos, infoStream, this, indexExists, reader != null);
                // We incRef all files when we return an NRT reader from IW, so all files must exist even in
                // the NRT case:
                if (Asserts.Enabled && !(create || FilesExist(segmentInfos)))
                    throw new InvalidOperationException("create||FilesExist(segmentInfos)");
            }

            if (deleter.startingCommitDeleted)
            {
                // Deletion policy deleted the "head" commit point.
                // We have to mark ourself as changed so that if we
                // are closed w/o any further changes we write a new
                // segments_N file.
                Changed();
            }

            if (reader != null)
            {
                // We always assume we are carrying over incoming changes when opening from reader:
                segmentInfos.Changed();
                Changed();
            }

            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "init: create=" + create + " reader=" + reader);
                MessageState();
            }
        }
        catch (Exception t)
        {
            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "init: hit exception on init; releasing write lock: " + t);
            }

            IOUtils.CloseWhileSuppressingExceptions(t, config.GetMergeScheduler(), writeLock);
            writeLock = null;
            throw;
        }
    }

    /// <summary>
    /// Confirms that the incoming index sort (if any) matches the existing index sort (if any).
    /// </summary>
    private void ValidateIndexSort()
    {
        Sort indexSort = config.GetIndexSort();
        if (indexSort != null)
        {
            foreach (SegmentCommitInfo info in segmentInfos)
            {
                Sort segmentIndexSort = info.info.GetIndexSort();
                if (segmentIndexSort == null || IsCongruentSort(indexSort, segmentIndexSort) == false)
                {
                    throw new ArgumentException("cannot change previous indexSort=" + segmentIndexSort + " (from segment=" + info + ") to new indexSort=" + indexSort);
                }
            }
        }
    }

    private void TrackIndexSort(Sort sort)
    {
        if (sort != null)
        {
            foreach (SortField sortField in sort.GetSort())
            {
                if (sortField.GetField() != null)
                {
                    segmentIndexSorts.TryAdd(sortField.GetField(), sort);
                }
            }
        }
    }

    /// <summary>
    /// Doc values of a field that segments are sorted by cannot be updated, whether or not this writer
    /// was configured with that index sort.
    /// </summary>
    private void EnsureNotIndexSortField(string field)
    {
        Sort sort = config.GetIndexSortFields().Contains(field) ? config.GetIndexSort() : segmentIndexSorts.GetValueOrDefault(field);
        if (sort != null)
        {
            throw new ArgumentException("cannot update docvalues field involved in the index sort, field=" + field + ", sort=" + sort);
        }
    }

    /// <summary>
    /// Returns true if <c>indexSort</c> is a prefix of <c>otherSort</c>.
    /// </summary>
    internal static bool IsCongruentSort(Sort indexSort, Sort otherSort)
    {
        SortField[] fields1 = indexSort.GetSort();
        SortField[] fields2 = otherSort.GetSort();
        if (fields1.Length > fields2.Length)
        {
            return false;
        }

        return Enumerable.SequenceEqual(fields1, fields2.Take(fields1.Length));
    }

    // reads latest field infos for the commit
    // this is used on IW init and addIndexes(Dir) to create/update the global field map.
    // TODO: fix tests abusing this method!
    internal static FieldInfos ReadFieldInfos(SegmentCommitInfo si)
    {
        Codec codec = si.info.GetCodec();
        FieldInfosFormat reader = codec.FieldInfosFormat();
        if (si.HasFieldUpdates())
        {
            // there are updates, we read latest (always outside of CFS)
            string segmentSuffix = LongUtils.ToString(si.GetFieldInfosGen(), Character.MaxRadix);
            return reader.Read(si.info.dir, si.info, segmentSuffix, IOContext.READONCE);
        }
        else if (si.info.GetUseCompoundFile())
        {
            // cfs
            using (Directory cfs = codec.CompoundFormat().GetCompoundReader(si.info.dir, si.info))
            {
                return reader.Read(cfs, si.info, "", IOContext.READONCE);
            }
        }
        else
        {
            // no cfs
            return reader.Read(si.info.dir, si.info, "", IOContext.READONCE);
        }
    }

    /// <summary>
    /// Loads or returns the already loaded global field number map for this <see cref="SegmentInfos"/>. If
    /// this <see cref="SegmentInfos"/> has no global field number map, the returned instance is empty.
    /// </summary>
    private FieldInfos.FieldNumbers GetFieldNumberMap()
    {
        FieldInfos.FieldNumbers map = new FieldInfos.FieldNumbers(config.GetSoftDeletesField(), config.GetParentField());
        foreach (SegmentCommitInfo info in segmentInfos)
        {
            FieldInfos fis = ReadFieldInfos(info);
            foreach (FieldInfo fi in fis)
            {
                map.AddOrGet(fi);
            }
        }

        return map;
    }

    /// <summary>
    /// Returns a <see cref="LiveIndexWriterConfig"/>, which can be used to query the IndexWriter current
    /// settings, as well as modify "live" ones.
    /// </summary>
    public virtual LiveIndexWriterConfig GetConfig()
    {
        EnsureOpen(false);
        return config;
    }

    private void MessageState()
    {
        if (infoStream.IsEnabled("IW") && didMessageState == false)
        {
            didMessageState = true;
            infoStream.Message("IW", "\ndir=" + directoryOrig + "\n" + "index=" + SegString() + "\n" + "version=" + Version.LATEST.ToString() + "\n" + config.ToString());
        }
    }

    /// <summary>
    /// Gracefully closes (commits, waits for merges), but calls rollback if there's an exc so the
    /// IndexWriter is always closed. This is called from <see cref="Dispose"/> when <c>IndexWriterConfig.CommitOnClose</c> is <c>true</c>.
    /// </summary>
    private void Shutdown()
    {
        if (pendingCommit != null)
        {
            throw new InvalidOperationException("cannot close: prepareCommit was already called with no corresponding call to commit");
        }

        // Ensure that only one thread actually gets to do the
        // closing
        if (ShouldClose(true))
        {
            try
            {
                if (infoStream.IsEnabled("IW"))
                {
                    infoStream.Message("IW", "now flush at close");
                }

                Flush(true, true);
                WaitForMerges();
                CommitInternal(config.GetMergePolicy());
            }
            catch (Exception t)
            {
                // Be certain to close the index on any exception
                try
                {
                    RollbackInternal();
                }
                catch (Exception t1)
                {
                    t.AddSuppressed(t1);
                }

                throw;
            }

            // if we got that far lets rollback and close
            RollbackInternal();
        }
    }

    /// <summary>
    /// <para>
    /// Closes all open resources and releases the write lock.
    /// </para>
    /// <para>
    /// If <c>IndexWriterConfig.CommitOnClose</c> is <c>true</c>, this will attempt to
    /// gracefully shut down by writing any changes, waiting for any running merges, committing, and
    /// closing. In this case, note that:
    /// </para>
    /// <list type="bullet">
    /// <item><description>If you called prepareCommit but failed to call commit, this method will throw <c>IllegalStateException</c> and the <c>IndexWriter</c> will not be closed.</description></item>
    /// <item><description>If this method throws any other exception, the <c>IndexWriter</c> will be closed, but
    ///       changes may have been lost.</description></item>
    /// </list>
    /// <para>
    /// Note that this may be a costly operation, so, try to re-use a single writer instead of
    /// closing and opening a new one. See <see cref="Commit()"/> for caveats about write caching done by
    /// some IO devices.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: You must ensure no other threads are still making changes at the same time that
    /// this method is invoked.
    /// </para>
    /// </summary>
    public virtual void Dispose()
    {
        if (config.GetCommitOnClose())
        {
            Shutdown();
        }
        else
        {
            Rollback();
        }
    }

    // Returns true if this thread should attempt to close, or
    // false if IndexWriter is now closed; else,
    // waits until another thread finishes closing
    private bool ShouldClose(bool waitForClose)
    {
        lock (this)
        {
            while (true)
            {
                if (closed == false)
                {
                    if (closing == false)
                    {
                        // We get to close
                        closing = true;
                        return true;
                    }
                    else if (waitForClose == false)
                    {
                        return false;
                    }
                    else
                    {
                        // Another thread is presently trying to close;
                        // wait until it finishes one way (closes
                        // successfully) or another (fails to close)
                        DoWait();
                    }
                }
                else
                {
                    return false;
                }
            }
        }
    }

    /// <summary>
    /// Returns the Directory used by this index.
    /// </summary>
    public virtual Directory GetDirectory()
    {
        // return the original directory the user supplied, unwrapped.
        return directoryOrig;
    }

    public virtual InfoStream GetInfoStream()
    {
        return infoStream;
    }

    /// <summary>
    /// Returns the analyzer used by this index.
    /// </summary>
    public virtual Analyzer GetAnalyzer()
    {
        EnsureOpen();
        return config.GetAnalyzer();
    }

    /// <summary>
    /// If <see cref="SegmentInfos.GetVersion"/> is below <c>newVersion</c> then update it to this value.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public virtual void AdvanceSegmentInfosVersion(long newVersion)
    {
        lock (this)
        {
            EnsureOpen();
            if (segmentInfos.GetVersion() < newVersion)
            {
                segmentInfos.SetVersion(newVersion);
            }

            Changed();
        }
    }

    /// <summary>
    /// If <c>SegmentInfos.Counter</c> is below <c>newCounter</c> then update it to this value.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public virtual void AdvanceSegmentInfosCounter(long newCounter)
    {
        lock (this)
        {
            this.EnsureOpen();
            if (segmentInfos.counter < newCounter)
            {
                segmentInfos.counter = newCounter;
            }

            Changed();
        }
    }

    /// <summary>
    /// Returns the <c>SegmentInfos.Counter</c>.
    /// </summary>
    public virtual long GetSegmentInfosCounter()
    {
        this.EnsureOpen();
        return segmentInfos.counter;
    }

    /// <summary>
    /// Returns true if this index has deletions (including buffered deletions). Note that this will
    /// return true if there are buffered Term/Query deletions, even if it turns out those buffered
    /// deletions don't match any documents.
    /// </summary>
    public virtual bool HasDeletions()
    {
        lock (this)
        {
            EnsureOpen();
            if (bufferedUpdatesStream.Any() || docWriter.AnyDeletions() || readerPool.AnyDeletions())
            {
                return true;
            }

            foreach (SegmentCommitInfo info in segmentInfos)
            {
                if (info.HasDeletions())
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>
    /// <para>
    /// Adds a document to this index.
    /// </para>
    /// <para>
    /// Note that if an Exception is hit (for example disk full) then the index will be consistent,
    /// but this document may not have been added. Furthermore, it's possible the index will have one
    /// segment in non-compound format even when using compound files (when a merge has partially
    /// succeeded).
    /// </para>
    /// <para>
    /// This method periodically flushes pending documents to the Directory (see above), and also periodically triggers segment merges in the index according
    /// to the <see cref="MergePolicy"/> in use.
    /// </para>
    /// <para>
    /// Merges temporarily consume space in the directory. The amount of space required is up to 1X
    /// the size of all segments being merged, when no readers/searchers are open against the index,
    /// and up to 2X the size of all segments being merged when readers/searchers are open against the
    /// index (see <see cref="ForceMerge(int)"/> for details). The sequence of primitive merge operations
    /// performed is governed by the merge policy.
    /// </para>
    /// <para>
    /// Note that each term in the document can be no longer than <see cref="MAX_TERM_LENGTH"/> in bytes,
    /// otherwise an IllegalArgumentException will be thrown.
    /// </para>
    /// <para>
    /// Note that it's possible to create an invalid Unicode string in java if a UTF16 surrogate
    /// pair is malformed. In this case, the invalid characters are silently replaced with the Unicode
    /// replacement character <c>U+FFFD</c>.
    /// </para>
    /// </summary>
    /// <returns>The sequence number for this operation</returns>
    /// <exception cref="CorruptIndexException">if the index is corrupt</exception>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    public virtual long AddDocument(IEnumerable<IndexableField> doc)
    {
        return UpdateDocument(null, doc);
    }

    /// <summary>
    /// <para>
    /// Atomically adds a block of documents with sequentially assigned document IDs, such that an
    /// external reader will see all or none of the documents.
    /// </para>
    /// <para>
    /// <b>WARNING</b>: the index does not currently record which documents were added as a block.
    /// Today this is fine, because merging will preserve a block. The order of documents within a
    /// segment will be preserved, even when child documents within a block are deleted. Most search
    /// features (like result grouping and block joining) require you to mark documents; when these
    /// documents are deleted these search features will not work as expected. Obviously adding
    /// documents to an existing block will require you to reindex the entire block.
    /// </para>
    /// <para>
    /// However it's possible that in the future Lucene may merge more aggressively re-order
    /// documents (for example, perhaps to obtain better index compression), in which case you may need
    /// to fully re-index your documents at that time.
    /// </para>
    /// <para>
    /// See <see cref="AddDocument(IEnumerable{IndexableField})"/> for details on index and IndexWriter state after an
    /// Exception, and flushing/merging temporary free space requirements.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: tools that do offline splitting of an index (for example, IndexSplitter in
    /// contrib) or re-sorting of documents (for example, IndexSorter in contrib) are not aware of
    /// these atomically added documents and will likely break them up. Use such tools at your own
    /// risk!
    /// </para>
    /// </summary>
    /// <returns>The sequence number for this operation</returns>
    /// <exception cref="CorruptIndexException">if the index is corrupt</exception>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual long AddDocuments(IEnumerable<IEnumerable<IndexableField>> docs)
    {
        return UpdateDocuments((DocumentsWriterDeleteQueue.Node<object>)null, docs);
    }

    /// <summary>
    /// Adds a batch of documents in column-oriented format. The batch's columns are processed
    /// field-by-field rather than document-by-document.
    /// </summary>
    /// <param name="columnBatch">the column-oriented batch of documents to add</param>
    /// <returns>The sequence number for this operation</returns>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual long AddBatch(ColumnBatch columnBatch)
    {
        return UpdateBatch(null, columnBatch);
    }

    /// <summary>
    /// <para>
    /// Atomically deletes documents matching the provided term and adds a batch of documents in
    /// column-oriented format.
    /// </para>
    /// <para>
    /// See <see cref="AddBatch(ColumnBatch)"/>.
    /// </para>
    /// </summary>
    /// <param name="delTerm">the term to identify the documents to be deleted, or null if no deletion should
    ///     occur</param>
    /// <param name="columnBatch">the column-oriented batch of documents to add</param>
    /// <returns>The sequence number for this operation</returns>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual long UpdateDocuments(Term delTerm, ColumnBatch columnBatch)
    {
        return UpdateBatch(delTerm == null ? null : DocumentsWriterDeleteQueue.NewNode(delTerm), columnBatch);
    }

    /// <summary>
    /// Similar to <see cref="UpdateDocuments(Term, ColumnBatch)"/>, but takes a query instead of a term to
    /// identify the documents to be deleted.
    /// </summary>
    /// <param name="delQuery">the query to identify the documents to be deleted, or null if no deletion
    ///     should occur</param>
    /// <param name="columnBatch">the column-oriented batch of documents to add</param>
    /// <returns>The sequence number for this operation</returns>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual long UpdateDocuments(Query delQuery, ColumnBatch columnBatch)
    {
        return UpdateBatch(delQuery == null ? null : DocumentsWriterDeleteQueue.NewNode(delQuery), columnBatch);
    }

    private long UpdateBatch(DocumentsWriterDeleteQueue.INode delNode, ColumnBatch columnBatch)
    {
        EnsureOpen();
        try
        {
            return MaybeProcessEvents(docWriter.UpdateBatch(columnBatch, delNode));
        }
        catch (Exception t)
        {
            if (t.IsBad())
            {
                OnTragicEvent(t, "updateBatch");
            }

            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "hit exception adding batch: " + t);
            }

            MaybeCloseOnTragicEvent();
            throw;
        }
    }

    /// <summary>
    /// <para>
    /// Atomically deletes documents matching the provided delTerm and adds a block of documents with
    /// sequentially assigned document IDs, such that an external reader will see all or none of the
    /// documents.
    /// </para>
    /// <para>
    /// See <see cref="AddDocuments(IEnumerable{IEnumerable{IndexableField}})"/>.
    /// </para>
    /// </summary>
    /// <returns>The sequence number for this operation</returns>
    /// <exception cref="CorruptIndexException">if the index is corrupt</exception>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual long UpdateDocuments(Term delTerm, IEnumerable<IEnumerable<IndexableField>> docs)
    {
        return UpdateDocuments(delTerm == null ? null : DocumentsWriterDeleteQueue.NewNode(delTerm), docs);
    }

    /// <summary>
    /// Similar to <see cref="UpdateDocuments(Term, ColumnBatch)"/>, but take a query instead of a term to
    /// identify the documents to be updated
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual long UpdateDocuments(Query delQuery, IEnumerable<IEnumerable<IndexableField>> docs)
    {
        return UpdateDocuments(delQuery == null ? null : DocumentsWriterDeleteQueue.NewNode(delQuery), docs);
    }

    private long UpdateDocuments(DocumentsWriterDeleteQueue.INode delNode, IEnumerable<IEnumerable<IndexableField>> docs)
    {
        EnsureOpen();
        try
        {
            return MaybeProcessEvents(docWriter.UpdateDocuments(docs, delNode));
        }
        catch (Exception t)
        {
            if (t.IsBad())
            {
                OnTragicEvent(t, "updateDocuments");
            }

            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "hit exception updating document: " + t);
            }

            MaybeCloseOnTragicEvent();
            throw;
        }
    }

    /// <summary>
    /// <para>
    /// Expert: Atomically updates documents matching the provided term with the given doc-values
    /// fields and adds a block of documents with sequentially assigned document IDs, such that an
    /// external reader will see all or none of the documents.
    /// </para>
    /// <para>
    /// One use of this API is to retain older versions of documents instead of replacing them. The
    /// existing documents can be updated to reflect they are no longer current while atomically adding
    /// new documents at the same time.
    /// </para>
    /// <para>
    /// In contrast to <see cref="UpdateDocuments(Term, ColumnBatch)"/> this method will not delete
    /// documents in the index matching the given term but instead update them with the given
    /// doc-values fields which can be used as a soft-delete mechanism.
    /// </para>
    /// <para>
    /// See <see cref="AddDocuments(IEnumerable{IEnumerable{IndexableField}})"/> and <see cref="UpdateDocuments(Term, ColumnBatch)"/>.
    /// </para>
    /// </summary>
    /// <returns>The sequence number for this operation</returns>
    /// <exception cref="CorruptIndexException">if the index is corrupt</exception>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual long SoftUpdateDocuments(Term term, IEnumerable<IEnumerable<IndexableField>> docs, params Field[] softDeletes)
    {
        if (term == null)
        {
            throw new ArgumentException("term must not be null");
        }

        if (softDeletes == null || softDeletes.Length == 0)
        {
            throw new ArgumentException("at least one soft delete must be present");
        }

        return UpdateDocuments(DocumentsWriterDeleteQueue.NewNode(BuildDocValuesUpdate(term, softDeletes)), docs);
    }

    /// <summary>
    /// <para>
    /// Expert: attempts to delete by document ID, as long as the provided reader is a near-real-time
    /// reader (from <see cref="DirectoryReader.Open(IndexWriter)"/>). If the provided reader is an NRT
    /// reader obtained from this writer, and its segment has not been merged away, then the delete
    /// succeeds and this method returns a valid (&gt; 0) sequence number; else, it returns -1 and the
    /// caller must then separately delete by Term or Query.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: this method can only delete documents visible to the currently open NRT reader.
    /// If you need to delete documents indexed after opening the NRT reader you must use <see cref="DeleteDocuments(Term[])"/>).
    /// </para>
    /// </summary>
    public virtual long TryDeleteDocument(IndexReader readerIn, int docID)
    {
        lock (this)
        {
            // NOTE: DON'T use docID inside the closure
            return TryModifyDocument(readerIn, docID, (leafDocId, rld) =>
            {
                if (rld.Delete(leafDocId))
                {
                    if (IsFullyDeleted(rld))
                    {
                        DropDeletedSegment(rld.info);
                        Checkpoint();
                    }

                    // Must bump changeCount so if no other changes
                    // happened, we still commit this change:
                    Changed();
                }
            });
        }
    }

    /// <summary>
    /// <para>
    /// Expert: attempts to update doc values by document ID, as long as the provided reader is a
    /// near-real-time reader (from <see cref="DirectoryReader.Open(IndexWriter)"/>). If the provided reader
    /// is an NRT reader obtained from this writer, and its segment has not been merged away, then the
    /// update succeeds and this method returns a valid (&gt; 0) sequence number; else, it returns -1
    /// and the caller must then either retry the update and resolve the document again. If a doc
    /// values fields data is <c>null</c> the existing value is removed from all documents
    /// matching the term. This can be used to un-delete a soft-deleted document since this method will
    /// apply the field update even if the document is marked as deleted.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: this method can only update documents visible to the currently open NRT reader.
    /// If you need to update documents indexed after opening the NRT reader you must use <see cref="UpdateDocValues(Term, Field[])"/>.
    /// </para>
    /// </summary>
    public virtual long TryUpdateDocValue(IndexReader readerIn, int docID, params Field[] fields)
    {
        lock (this)
        {
            // NOTE: DON'T use docID inside the closure
            DocValuesUpdate[] dvUpdates = BuildDocValuesUpdate(null, fields);
            return TryModifyDocument(readerIn, docID, (leafDocId, rld) =>
            {
                long nextGen = bufferedUpdatesStream.GetNextGen();
                try
                {
                    Dictionary<string, DocValuesFieldUpdates> fieldUpdatesMap = new Dictionary<string, DocValuesFieldUpdates>();
                    foreach (DocValuesUpdate update in dvUpdates)
                    {
                        DocValuesFieldUpdates docValuesFieldUpdates = fieldUpdatesMap.ComputeIfAbsent(update.field, (Func<string, DocValuesFieldUpdates>)((k) =>
                        {
                            switch (update.type)
                            {
                                case DocValuesType.NUMERIC:
                                case DocValuesType.SORTED_NUMERIC:
                                    return new NumericDocValuesFieldUpdates(nextGen, k, update.type, rld.info.info.MaxDoc());
                                case DocValuesType.BINARY:
                                    return new BinaryDocValuesFieldUpdates(nextGen, k, rld.info.info.MaxDoc());
                                case DocValuesType.NONE:
                                case DocValuesType.SORTED:
                                case DocValuesType.SORTED_SET:
                                default:
                                    throw new InvalidOperationException("type: " + update.type + " is not supported");
                            }
                        }));
                        if (update.HasValue())
                        {
                            switch (update.type)
                            {
                                case DocValuesType.NUMERIC:
                                case DocValuesType.SORTED_NUMERIC:
                                    docValuesFieldUpdates.Add(leafDocId, ((DocValuesUpdate.NumericDocValuesUpdate)update).GetValue());
                                    break;
                                case DocValuesType.BINARY:
                                    docValuesFieldUpdates.Add(leafDocId, ((DocValuesUpdate.BinaryDocValuesUpdate)update).GetValue());
                                    break;
                                case DocValuesType.NONE:
                                case DocValuesType.SORTED:
                                case DocValuesType.SORTED_SET:
                                default:
                                    throw new InvalidOperationException("type: " + update.type + " is not supported");
                            }
                        }
                        else
                        {
                            docValuesFieldUpdates.Reset(leafDocId);
                        }
                    }

                    foreach (DocValuesFieldUpdates updates in fieldUpdatesMap.Values())
                    {
                        updates.Finish();
                        rld.AddDVUpdate(updates);
                    }
                }
                finally
                {
                    bufferedUpdatesStream.FinishedSegment(nextGen);
                }

                // Must bump changeCount so if no other changes
                // happened, we still commit this change:
                Changed();
            });
        }
    }

    private delegate void DocModifier(int docId, ReadersAndUpdates readersAndUpdates);

    private long TryModifyDocument(IndexReader readerIn, int docID, DocModifier toApply)
    {
        lock (this)
        {
            LeafReader reader;
            if (readerIn is LeafReader lr)
            {
                // Reader is already atomic: use the incoming docID:
                reader = lr;
            }
            else
            {
                // Composite reader: lookup sub-reader and re-base docID:
                IList<LeafReaderContext> leaves = readerIn.Leaves();
                int subIndex = ReaderUtil.SubIndex(docID, leaves);
                reader = leaves[subIndex].Reader();
                docID -= leaves[subIndex].docBase;
                if (Asserts.Enabled && !(docID >= 0))
                    throw new InvalidOperationException("docID>=0");
                if (Asserts.Enabled && !(docID < reader.MaxDoc()))
                    throw new InvalidOperationException("docID<reader.MaxDoc()");
            }

            if (!(reader is SegmentReader))
            {
                throw new ArgumentException("the reader must be a SegmentReader or composite reader containing only SegmentReaders");
            }

            SegmentCommitInfo info = ((SegmentReader)reader).GetOriginalSegmentInfo();
            if (segmentInfos.IndexOf(info) != -1)
            {
                ReadersAndUpdates rld = GetPooledInstance(info, false);
                if (rld != null)
                {
                    lock (bufferedUpdatesStream)
                    {
                        toApply(docID, rld);
                        return docWriter.GetNextSequenceNumber();
                    }
                }
            }

            return -1;
        }
    }

    /// <summary>
    /// Drops a segment that has 100% deleted documents.
    /// </summary>
    private void DropDeletedSegment(SegmentCommitInfo info)
    {
        lock (this)
        {
            // If a merge has already registered for this
            // segment, we leave it in the readerPool; the
            // merge will skip merging it and will then drop
            // it once it's done:
            if (mergingSegments.Contains(info) == false)
            {
                // it's possible that we invoke this method more than once for the same SCI
                // we must only remove the docs once!
                bool dropPendingDocs = segmentInfos.Remove(info);
                try
                {
                    // this is sneaky - we might hit an exception while dropping a reader but then we have
                    // already
                    // removed the segment for the segmentInfo and we lost the pendingDocs update due to that.
                    // therefore we execute the adjustPendingNumDocs in a finally block to account for that.
                    dropPendingDocs |= readerPool.Drop(info);
                }
                finally
                {
                    if (dropPendingDocs)
                    {
                        AdjustPendingNumDocs(-info.info.MaxDoc());
                    }
                }
            }
        }
    }

    /// <summary>
    /// Deletes the document(s) containing any of the terms. All given deletes are applied and flushed
    /// atomically at the same time.
    /// </summary>
    /// <returns>The sequence number for this operation</returns>
    /// <param name="terms">array of terms to identify the documents to be deleted</param>
    /// <exception cref="CorruptIndexException">if the index is corrupt</exception>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    public virtual long DeleteDocuments(params Term[] terms)
    {
        EnsureOpen();
        try
        {
            return MaybeProcessEvents(docWriter.DeleteTerms(terms));
        }
        catch (Exception tragedy) when (tragedy.IsBad())
        {
            TragicEvent(tragedy, "deleteDocuments(Term..)");
            throw;
        }
    }

    /// <summary>
    /// Deletes the document(s) matching any of the provided queries. All given deletes are applied and
    /// flushed atomically at the same time.
    /// </summary>
    /// <returns>The sequence number for this operation</returns>
    /// <param name="queries">array of queries to identify the documents to be deleted</param>
    /// <exception cref="CorruptIndexException">if the index is corrupt</exception>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    public virtual long DeleteDocuments(params Query[] queries)
    {
        EnsureOpen();
        // LUCENE-6379: Specialize MatchAllDocsQuery
        foreach (Query query in queries)
        {
            if (query.GetType() == typeof(MatchAllDocsQuery))
            {
                return DeleteAll();
            }
        }

        try
        {
            return MaybeProcessEvents(docWriter.DeleteQueries(queries));
        }
        catch (Exception tragedy) when (tragedy.IsBad())
        {
            TragicEvent(tragedy, "deleteDocuments(Query..)");
            throw;
        }
    }

    /// <summary>
    /// Updates a document by first deleting the document(s) containing <c>term</c> and then
    /// adding the new document. The delete and then add are atomic as seen by a reader on the same
    /// index (flush may happen only after the add).
    /// </summary>
    /// <returns>The sequence number for this operation</returns>
    /// <param name="term">the term to identify the document(s) to be deleted</param>
    /// <param name="doc">the document to be added</param>
    /// <exception cref="CorruptIndexException">if the index is corrupt</exception>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    public virtual long UpdateDocument(Term term, IEnumerable<IndexableField> doc)
    {
        return UpdateDocuments(term == null ? null : DocumentsWriterDeleteQueue.NewNode(term), ListUtils.Of(doc));
    }

    /// <summary>
    /// <para>
    /// Expert: Updates a document by first updating the document(s) containing <c>term</c> with
    /// the given doc-values fields and then adding the new document. The doc-values update and the
    /// subsequent addition are atomic, as seen by a reader on the same index (a flush may happen only
    /// after the addition).
    /// </para>
    /// <para>
    /// One use of this API is to retain older versions of documents instead of replacing them. The
    /// existing documents can be updated to reflect they are no longer current, while atomically
    /// adding new documents at the same time.
    /// </para>
    /// <para>
    /// In contrast to <see cref="UpdateDocument(Term, IEnumerable{IndexableField})"/> this method will not delete documents
    /// in the index matching the given term but instead update them with the given doc-values fields
    /// which can be used as a soft-delete mechanism.
    /// </para>
    /// <para>
    /// See <see cref="AddDocuments(IEnumerable{IEnumerable{IndexableField}})"/> and <see cref="UpdateDocuments(Term, ColumnBatch)"/>.
    /// </para>
    /// </summary>
    /// <returns>The sequence number for this operation</returns>
    /// <exception cref="CorruptIndexException">if the index is corrupt</exception>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual long SoftUpdateDocument(Term term, IEnumerable<IndexableField> doc, params Field[] softDeletes)
    {
        if (term == null)
        {
            throw new ArgumentException("term must not be null");
        }

        if (softDeletes == null || softDeletes.Length == 0)
        {
            throw new ArgumentException("at least one soft delete must be present");
        }

        return UpdateDocuments(DocumentsWriterDeleteQueue.NewNode(BuildDocValuesUpdate(term, softDeletes)), ListUtils.Of(doc));
    }

    /// <summary>
    /// Updates a document's <see cref="NumericDocValues"/> for <c>field</c> to the given <c>value</c>. You can only update fields that already exist in the index, not add new fields through
    /// this method. You can only update fields that were indexed with doc values only.
    /// </summary>
    /// <param name="term">the term to identify the document(s) to be updated</param>
    /// <param name="field">field name of the <see cref="NumericDocValues"/> field</param>
    /// <param name="value">new value for the field</param>
    /// <returns>The sequence number for this operation</returns>
    /// <exception cref="CorruptIndexException">if the index is corrupt</exception>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    public virtual long UpdateNumericDocValue(Term term, string field, long value)
    {
        EnsureOpen();
        globalFieldNumberMap.VerifyOrCreateDvOnlyField(field, DocValuesType.NUMERIC, true);
        EnsureNotIndexSortField(field);

        try
        {
            return MaybeProcessEvents(docWriter.UpdateDocValues(new DocValuesUpdate.NumericDocValuesUpdate(term, field, value)));
        }
        catch (Exception tragedy) when (tragedy.IsBad())
        {
            TragicEvent(tragedy, "updateNumericDocValue");
            throw;
        }
    }

    /// <summary>
    /// <para>
    /// Updates a document's <see cref="BinaryDocValues"/> for <c>field</c> to the given <c>value</c>. You can only update fields that already exist in the index, not add new fields through
    /// this method. You can only update fields that were indexed only with doc values.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> this method currently replaces the existing value of all affected documents
    /// with the new value.
    /// </para>
    /// </summary>
    /// <param name="term">the term to identify the document(s) to be updated</param>
    /// <param name="field">field name of the <see cref="BinaryDocValues"/> field</param>
    /// <param name="value">new value for the field</param>
    /// <returns>The sequence number for this operation</returns>
    /// <exception cref="CorruptIndexException">if the index is corrupt</exception>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    public virtual long UpdateBinaryDocValue(Term term, string field, BytesRef value)
    {
        EnsureOpen();
        if (value == null)
        {
            throw new ArgumentException("cannot update a field to a null value: " + field);
        }
        // Checked before the doc-values-type check below: an index sort field is never binary, so this
        // would otherwise surface as a less clear doc-values-type mismatch.
        EnsureNotIndexSortField(field);

        globalFieldNumberMap.VerifyOrCreateDvOnlyField(field, DocValuesType.BINARY, true);
        try
        {
            return MaybeProcessEvents(docWriter.UpdateDocValues(new DocValuesUpdate.BinaryDocValuesUpdate(term, field, value)));
        }
        catch (Exception tragedy) when (tragedy.IsBad())
        {
            TragicEvent(tragedy, "updateBinaryDocValue");
            throw;
        }
    }

    /// <summary>
    /// <para>
    /// Updates a document's <c>Lucene.Index.SortedNumericDocValues</c> for <c>field</c> to the given <c>value</c>. You can only update fields that already exist in the
    /// index, not add new fields through this method. You can only update fields that were indexed
    /// only with doc values.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> the update sets a single value per matched document, replacing all values that
    /// document previously had. The field itself may be single- or multi-valued; documents not matched
    /// by <c>term</c> keep their existing (possibly multiple) values.
    /// </para>
    /// </summary>
    /// <param name="term">the term to identify the document(s) to be updated</param>
    /// <param name="field">field name of the <c>Lucene.Index.SortedNumericDocValues</c> field</param>
    /// <param name="value">new value for the field</param>
    /// <returns>The sequence number for this operation</returns>
    /// <exception cref="CorruptIndexException">if the index is corrupt</exception>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    public virtual long UpdateSortedNumericDocValue(Term term, string field, long value)
    {
        EnsureOpen();
        // Checked before the doc-values-type check below, mirroring updateNumericDocValue/
        // updateBinaryDocValue, so an index-sort field surfaces this clear message.
        EnsureNotIndexSortField(field);

        globalFieldNumberMap.VerifyOrCreateDvOnlyField(field, DocValuesType.SORTED_NUMERIC, true);
        try
        {
            return MaybeProcessEvents(docWriter.UpdateDocValues(new DocValuesUpdate.NumericDocValuesUpdate(DocValuesType.SORTED_NUMERIC, term, field, value)));
        }
        catch (Exception tragedy)
        {
            TragicEvent(tragedy, "updateSortedNumericDocValue");
            throw;
        }
    }

    /// <summary>
    /// Updates documents' DocValues fields to the given values. Each field update is applied to the
    /// set of documents that are associated with the <see cref="Term"/> to the same value. All updates are
    /// atomically applied and flushed together. If a doc values fields data is <c>null</c> the
    /// existing value is removed from all documents matching the term.
    /// </summary>
    /// <param name="updates">the updates to apply</param>
    /// <returns>The sequence number for this operation</returns>
    /// <exception cref="CorruptIndexException">if the index is corrupt</exception>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    public virtual long UpdateDocValues(Term term, params Field[] updates)
    {
        EnsureOpen();
        DocValuesUpdate[] dvUpdates = BuildDocValuesUpdate(term, updates);
        try
        {
            return MaybeProcessEvents(docWriter.UpdateDocValues(dvUpdates));
        }
        catch (Exception tragedy) when (tragedy.IsBad())
        {
            TragicEvent(tragedy, "updateDocValues");
            throw;
        }
    }

    private DocValuesUpdate[] BuildDocValuesUpdate(Term term, Field[] updates)
    {
        DocValuesUpdate[] dvUpdates = new DocValuesUpdate[updates.Length];
        for (int i = 0; i < updates.Length; i++)
        {
            Field f = updates[i];
            DocValuesType dvType = f.FieldType().DocValuesType();
            if (dvType == DocValuesType.NONE)
            {
                throw new ArgumentException("can only update NUMERIC or BINARY fields! field=" + f.Name());
            }

            // if this field doesn't exist we try to add it.
            // if it exists and the DV type doesn't match or it is not DV only field,
            // we will get an error.
            globalFieldNumberMap.VerifyOrCreateDvOnlyField(f.Name(), dvType, false);
            EnsureNotIndexSortField(f.Name());

            switch (dvType)
            {
                case DocValuesType.NUMERIC:
                case DocValuesType.SORTED_NUMERIC:
                    long? value = (long?)(f.NumericValue()?.LongValue());
                    dvUpdates[i] = new DocValuesUpdate.NumericDocValuesUpdate(dvType, term, f.Name(), value);
                    break;
                case DocValuesType.BINARY:
                    dvUpdates[i] = new DocValuesUpdate.BinaryDocValuesUpdate(term, f.Name(), f.BinaryValue());
                    break;
                case DocValuesType.NONE:
                case DocValuesType.SORTED:
                case DocValuesType.SORTED_SET:
                default:
                    throw new ArgumentException("can only update NUMERIC, BINARY or SORTED_NUMERIC fields: field=" + f.Name() + ", type=" + dvType);
            }
        }

        return dvUpdates;
    }

    /// <summary>
    /// Return an unmodifiable set of all field names as visible from this IndexWriter, across all
    /// segments of the index.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual ISet<string> GetFieldNames()
    {
        // FieldNumbers#getFieldNames() returns an unmodifiableSet
        return globalFieldNumberMap.GetFieldNames();
    }

    // for test purpose
    internal int GetSegmentCount()
    {
        lock (this)
        {
            return segmentInfos.Count();
        }
    }

    // for test purpose
    internal int GetNumBufferedDocuments()
    {
        lock (this)
        {
            return docWriter.GetNumDocs();
        }
    }

    // for test purpose
    internal int MaxDoc(int i)
    {
        lock (this)
        {
            if (i >= 0 && i < segmentInfos.Count())
            {
                return segmentInfos.Info(i).info.MaxDoc();
            }
            else
            {
                return -1;
            }
        }
    }

    // for test purpose
    internal int GetFlushCount()
    {
        return flushCount.Get();
    }

    // for test purpose
    internal int GetFlushDeletesCount()
    {
        return flushDeletesCount.Get();
    }

    private string NewSegmentName()
    {
        // Cannot synchronize on IndexWriter because that causes
        // deadlock
        lock (segmentInfos)
        {
            // Important to increment changeCount so that the
            // segmentInfos is written on close.  Otherwise we
            // could close, re-open and re-return the same segment
            // name that was previously returned which can cause
            // problems at least with ConcurrentMergeScheduler.
            changeCount.IncrementAndGet();
            segmentInfos.Changed();
            return "_" + LongUtils.ToString(segmentInfos.counter++, Character.MaxRadix);
        }
    }

    /// <summary>
    /// If enabled, information about merges will be printed to this.
    /// </summary>
    private readonly InfoStream infoStream;
    /// <summary>
    /// <para>
    /// Forces merge policy to merge segments until there are <c>&lt;= maxNumSegments</c>. The actual
    /// merges to be executed are determined by the <see cref="MergePolicy"/>.
    /// </para>
    /// <para>
    /// This is a horribly costly operation, especially when you pass a small <c>maxNumSegments</c>; usually you should only call this if the index is static (will no longer be
    /// changed).
    /// </para>
    /// <para>
    /// Note that this requires free space that is proportional to the size of the index in your
    /// Directory: 2X if you are not using compound file format, and 3X if you are. For example, if
    /// your index size is 10 MB then you need an additional 20 MB free for this to complete (30 MB if
    /// you're using compound file format). This is also affected by the <see cref="Codec"/> that is used to
    /// execute the merge, and may result in even a bigger index. Also, it's best to call <see cref="Commit()"/> afterwards, to allow IndexWriter to free up disk space.
    /// </para>
    /// <para>
    /// If some but not all readers re-open while merging is underway, this will cause <c>&gt; 2X</c>
    /// temporary space to be consumed as those new readers will then hold open the temporary segments
    /// at that time. It is best not to re-open readers while merging is running.
    /// </para>
    /// <para>
    /// The actual temporary usage could be much less than these figures (it depends on many
    /// factors).
    /// </para>
    /// <para>
    /// In general, once this completes, the total size of the index will be less than the size of
    /// the starting index. It could be quite a bit smaller (if there were many pending deletes) or
    /// just slightly smaller.
    /// </para>
    /// <para>
    /// If an Exception is hit, for example due to disk full, the index will not be corrupted and no
    /// documents will be lost. However, it may have been partially merged (some segments were merged
    /// but not all), and it's possible that one of the segments in the index will be in non-compound
    /// format even when using compound file format. This will occur when the Exception is hit during
    /// conversion of the segment into compound format.
    /// </para>
    /// <para>
    /// This call will merge those segments present in the index when the call started. If other
    /// threads are still adding documents and flushing segments, those newly created segments will not
    /// be merged unless you call forceMerge again.
    /// </para>
    /// </summary>
    /// <param name="maxNumSegments">maximum number of segments left in the index after merging finishes</param>
    /// <exception cref="CorruptIndexException">if the index is corrupt</exception>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    /// <seealso cref="MergePolicy.FindMerges(CodecReader[])"/>
    public virtual void ForceMerge(int maxNumSegments)
    {
        ForceMerge(maxNumSegments, true);
    }

    /// <summary>
    /// Just like <see cref="ForceMerge(int)"/>, except you can specify whether the call should block until
    /// all merging completes. This is only meaningful with a <see cref="MergeScheduler"/> that is able to
    /// run merges in background threads.
    /// </summary>
    public virtual void ForceMerge(int maxNumSegments, bool doWait)
    {
        EnsureOpen();
        if (maxNumSegments < 1)
        {
            throw new ArgumentException("maxNumSegments must be >= 1; got " + maxNumSegments);
        }

        if (infoStream.IsEnabled("IW"))
        {
            infoStream.Message("IW", "forceMerge: index now " + SegString());
            infoStream.Message("IW", "now flush at forceMerge");
        }

        Flush(true, true);
        lock (this)
        {
            ResetMergeExceptions();
            segmentsToMerge.Clear();
            foreach (SegmentCommitInfo info in segmentInfos)
            {
                if (Asserts.Enabled && !(info != null))
                    throw new InvalidOperationException("info!=null");
                segmentsToMerge.Put(info, true);
            }

            mergeMaxNumSegments = maxNumSegments;
            // Now mark all pending & running merges for forced
            // merge:
            foreach (MergePolicy.OneMerge merge in pendingMerges)
            {
                merge.maxNumSegments = maxNumSegments;
                if (merge.info != null)
                {
                    // this can be null since we register the merge under lock before we then do the actual
                    // merge and
                    // set the merge.info in _mergeInit
                    segmentsToMerge.Put(merge.info, true);
                }
            }

            foreach (MergePolicy.OneMerge merge in runningMerges)
            {
                merge.maxNumSegments = maxNumSegments;
                if (merge.info != null)
                {
                    // this can be null since we put the merge on runningMerges before we do the actual merge
                    // and
                    // set the merge.info in _mergeInit
                    segmentsToMerge.Put(merge.info, true);
                }
            }
        }

        MaybeMerge(config.GetMergePolicy(), MergeTrigger.EXPLICIT, maxNumSegments);
        if (doWait)
        {
            lock (this)
            {
                while (true)
                {
                    if (tragedy.Get() != null)
                    {
                        throw new InvalidOperationException("this writer hit an unrecoverable error; cannot complete forceMerge", tragedy.Get());
                    }

                    if (mergeExceptions.Count > 0)
                    {
                        // Forward any exceptions in background merge
                        // threads to the current thread:
                        int size = mergeExceptions.Count;
                        for (int i = 0; i < size; i++)
                        {
                            MergePolicy.OneMerge merge = mergeExceptions[i];
                            if (merge.maxNumSegments != UNBOUNDED_MAX_MERGE_SEGMENTS)
                            {
                                throw new IOException("background merge hit exception: " + merge.SegString(), merge.GetException());
                            }
                        }
                    }

                    if (MaxNumSegmentsMergesPending())
                    {
                        TestPoint("forceMergeBeforeWait");
                        DoWait();
                    }
                    else
                    {
                        break;
                    }
                }
            }

            // If close is called while we are still
            // running, throw an exception so the calling
            // thread will know merging did not
            // complete
            EnsureOpen();
        } // NOTE: in the ConcurrentMergeScheduler case, when
          // doWait is false, we can return immediately while
          // background threads accomplish the merging
    }

    /// <summary>
    /// Returns true if any merges in pendingMerges or runningMerges are maxNumSegments merges.
    /// </summary>
    private bool MaxNumSegmentsMergesPending()
    {
        lock (this)
        {
            foreach (MergePolicy.OneMerge merge in pendingMerges)
            {
                if (merge.maxNumSegments != UNBOUNDED_MAX_MERGE_SEGMENTS)
                    return true;
            }

            foreach (MergePolicy.OneMerge merge in runningMerges)
            {
                if (merge.maxNumSegments != UNBOUNDED_MAX_MERGE_SEGMENTS)
                    return true;
            }

            return false;
        }
    }

    /// <summary>
    /// Just like <see cref="ForceMergeDeletes()"/>, except you can specify whether the call should block
    /// until the operation completes. This is only meaningful with a <see cref="MergeScheduler"/> that is
    /// able to run merges in background threads.
    /// </summary>
    /// <returns>a <see cref="MergePolicy.MergeObserver"/> to monitor merge progress and wait for completion</returns>
    public virtual MergePolicy.MergeObserver ForceMergeDeletes(bool doWait)
    {
        EnsureOpen();
        Flush(true, true);
        if (infoStream.IsEnabled("IW"))
        {
            infoStream.Message("IW", "forceMergeDeletes: index now " + SegString());
        }

        MergePolicy mergePolicy = config.GetMergePolicy();
        CachingMergeContext cachingMergeContext = new CachingMergeContext(this);
        MergePolicy.MergeSpecification spec;
        bool newMergesFound = false;
        lock (this)
        {
            spec = mergePolicy.FindForcedDeletesMerges(segmentInfos, cachingMergeContext);
            newMergesFound = spec != null;
            if (newMergesFound)
            {
                int numMerges = spec.merges.Count;
                for (int i = 0; i < numMerges; i++)
                    RegisterMerge(spec.merges[i]);
            }
        }

        mergeScheduler.Merge(mergeSource, MergeTrigger.EXPLICIT);
        if (spec != null && doWait)
        {
            int numMerges = spec.merges.Count;
            lock (this)
            {
                bool running = true;
                while (running)
                {
                    if (tragedy.Get() != null)
                    {
                        throw new InvalidOperationException("this writer hit an unrecoverable error; cannot complete forceMergeDeletes", tragedy.Get());
                    }

                    // Check each merge that MergePolicy asked us to
                    // do, to see if any of them are still running and
                    // if any of them have hit an exception.
                    running = false;
                    for (int i = 0; i < numMerges; i++)
                    {
                        MergePolicy.OneMerge merge = spec.merges[i];
                        if (pendingMerges.Contains(merge) || runningMerges.Contains(merge))
                        {
                            running = true;
                        }

                        Exception t = merge.GetException();
                        if (t != null)
                        {
                            throw new IOException("background merge hit exception: " + merge.SegString(), t);
                        }
                    }

                    // If any of our merges are still running, wait:
                    if (running)
                        DoWait();
                }
            }
        }

        // NOTE: in the ConcurrentMergeScheduler case, when
        // doWait is false, we can return immediately while
        // background threads accomplish the merging
        return new MergePolicy.MergeObserver(spec);
    }

    /// <summary>
    /// <para>
    /// Forces merging of all segments that have deleted documents. The actual merges to be executed
    /// are determined by the <see cref="MergePolicy"/>. For example, the default <see cref="TieredMergePolicy"/>
    /// will only pick a segment if the percentage of deleted docs is over 10%.
    /// </para>
    /// <para>
    /// This is often a horribly costly operation; rarely is it warranted.
    /// </para>
    /// <para>
    /// To see how many deletions you have pending in your index, call <see cref="IndexReader.NumDeletedDocs"/>.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: this method first flushes a new segment (if there are indexed documents), and
    /// applies all buffered deletes.
    /// </para>
    /// </summary>
    /// <returns>a <see cref="MergePolicy.MergeObserver"/> to monitor merge progress. Since this method blocks
    ///     until completion, merges will already be complete when it returns.</returns>
    public virtual MergePolicy.MergeObserver ForceMergeDeletes()
    {
        return ForceMergeDeletes(true);
    }

    /// <summary>
    /// <para>
    /// Expert: asks the mergePolicy whether any merges are necessary now and if so, runs the requested
    /// merges and then iterate (test again if merges are needed) until no more merges are returned by
    /// the mergePolicy.
    /// </para>
    /// <para>
    /// Explicit calls to maybeMerge() are usually not necessary. The most common case is when merge
    /// policy parameters have changed.
    /// </para>
    /// <para>
    /// This method will call the <see cref="MergePolicy"/> with <see cref="MergeTrigger.EXPLICIT"/>.
    /// </para>
    /// </summary>
    public void MaybeMerge()
    {
        MaybeMerge(config.GetMergePolicy(), MergeTrigger.EXPLICIT, UNBOUNDED_MAX_MERGE_SEGMENTS);
    }

    private void MaybeMerge(MergePolicy mergePolicy, MergeTrigger trigger, int maxNumSegments)
    {
        EnsureOpen(false);
        if (UpdatePendingMerges(mergePolicy, trigger, maxNumSegments) != null)
        {
            ExecuteMerge(trigger);
        }
    }

    internal void ExecuteMerge(MergeTrigger trigger)
    {
        mergeScheduler.Merge(mergeSource, trigger);
    }

    private MergePolicy.MergeSpecification UpdatePendingMerges(MergePolicy mergePolicy, MergeTrigger trigger, int maxNumSegments)
    {
        lock (this)
        {
            // In case infoStream was disabled on init, but then enabled at some
            // point, try again to log the config here:
            MessageState();
            if (Asserts.Enabled && !(maxNumSegments == UNBOUNDED_MAX_MERGE_SEGMENTS || maxNumSegments > 0))
                throw new InvalidOperationException("maxNumSegments==UNBOUNDED_MAX_MERGE_SEGMENTS||maxNumSegments>0");
            if (merges.AreEnabled() == false)
            {
                return null;
            }

            // Do not start new merges if disaster struck
            if (tragedy.Get() != null)
            {
                return null;
            }

            MergePolicy.MergeSpecification spec;
            CachingMergeContext cachingMergeContext = new CachingMergeContext(this);
            if (maxNumSegments != UNBOUNDED_MAX_MERGE_SEGMENTS)
            {
                if (Asserts.Enabled && !(trigger == MergeTrigger.EXPLICIT || trigger == MergeTrigger.MERGE_FINISHED))
                    throw new InvalidOperationException("Expected EXPLICIT or MERGE_FINISHED as trigger even with maxNumSegments set but was: " + trigger.Name());
                spec = mergePolicy.FindForcedMerges(segmentInfos, maxNumSegments, Collections.UnmodifiableMap(segmentsToMerge), cachingMergeContext);
                if (spec != null)
                {
                    int numMerges = spec.merges.Count;
                    for (int i = 0; i < numMerges; i++)
                    {
                        MergePolicy.OneMerge merge = spec.merges[i];
                        merge.maxNumSegments = maxNumSegments;
                    }
                }
            }
            else
            {
                switch (trigger)
                {
                    case MergeTrigger.GET_READER:
                    case MergeTrigger.COMMIT:
                        spec = mergePolicy.FindFullFlushMerges(trigger, segmentInfos, cachingMergeContext);
                        break;
                    case MergeTrigger.ADD_INDEXES:
                        throw new InvalidOperationException("Merges with ADD_INDEXES trigger should be " + "called from within the addIndexes() API flow");
                    case MergeTrigger.EXPLICIT:
                    case MergeTrigger.FULL_FLUSH:
                    case MergeTrigger.MERGE_FINISHED:
                    case MergeTrigger.SEGMENT_FLUSH:
                    case MergeTrigger.CLOSING:
                    default:
                        spec = mergePolicy.FindMerges(trigger, segmentInfos, cachingMergeContext);
                        break;
                }
            }

            if (spec != null)
            {
                int numMerges = spec.merges.Count;
                for (int i = 0; i < numMerges; i++)
                {
                    RegisterMerge(spec.merges[i]);
                }
            }

            return spec;
        }
    }

    /// <summary>
    /// <para>
    /// Expert: to be used by a <see cref="MergePolicy"/> to avoid selecting merges for segments already
    /// being merged. The returned collection is not cloned, and thus is only safe to access if you
    /// hold IndexWriter's lock (which you do when IndexWriter invokes the MergePolicy).
    /// </para>
    /// <para>
    /// The Set is unmodifiable.
    /// </para>
    /// </summary>
    public virtual ISet<SegmentCommitInfo> GetMergingSegments()
    {
        lock (this)
        {
            return Collections.UnmodifiableSet(mergingSegments);
        }
    }

    /// <summary>
    /// Expert: the <see cref="MergeScheduler"/> calls this method to retrieve the next merge requested by
    /// the MergePolicy
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    private MergePolicy.OneMerge GetNextMerge()
    {
        lock (this)
        {
            if (tragedy.Get() != null)
            {
                throw new InvalidOperationException("this writer hit an unrecoverable error; cannot merge", tragedy.Get());
            }

            if (pendingMerges.Count == 0)
            {
                return null;
            }
            else
            {
                // Advance the merge from pending to running
                MergePolicy.OneMerge merge = pendingMerges.RemoveFirst();
                runningMerges.Add(merge);
                return merge;
            }
        }
    }

    /// <summary>
    /// Expert: returns true if there are merges waiting to be scheduled.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual bool HasPendingMerges()
    {
        lock (this)
        {
            if (tragedy.Get() != null)
            {
                throw new InvalidOperationException("this writer hit an unrecoverable error; cannot merge", tragedy.Get());
            }

            return pendingMerges.Count != 0;
        }
    }

    /// <summary>
    /// Close the <c>IndexWriter</c> without committing any changes that have occurred since the
    /// last commit (or since it was opened, if commit hasn't been called). This removes any temporary
    /// files that had been created, after which the state of the index will be the same as it was when
    /// commit() was last called or when this writer was first opened. This also clears a previous call
    /// to <see cref="PrepareCommit"/>.
    /// </summary>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    public virtual void Rollback()
    {
        // don't call ensureOpen here: this acts like "close()" in closeable.
        // Ensure that only one thread actually gets to do the
        // closing, and make sure no commit is also in progress:
        if (ShouldClose(true))
        {
            RollbackInternal();
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
    private void RollbackInternal()
    {
        // Make sure no commit is running, else e.g. we can close while another thread is still
        // fsync'ing:
        lock (commitLock)
        {
            RollbackInternalNoCommit();
            if (Asserts.Enabled && !(pendingNumDocs.Get() == segmentInfos.TotalMaxDoc()))
                throw new InvalidOperationException("pendingNumDocs " + pendingNumDocs.Get() + " != " + segmentInfos.TotalMaxDoc() + " totalMaxDoc");
        }
    }

    private void RollbackInternalNoCommit()
    {
        if (infoStream.IsEnabled("IW"))
        {
            infoStream.Message("IW", "rollback");
        }

        IDisposable cleanupAndNotify = WrapperUtils.Create((Action)(() =>
        {
            if (Asserts.Enabled && !ThreadingUtils.HoldsLock(this))
                throw new InvalidOperationException("Thread.HoldsLock(this)");
            writeLock = null;
            closed = true;
            closing = false;
            // So any "concurrently closing" threads wake up and see that the close has now
            // completed:
            this.NotifyAll();
        }));
        try
        {
            lock (this)
            {
                // must be synced otherwise register merge might throw and exception if merges
                // changes concurrently, abortMerges is synced as well
                // this disables merges forever since we are closing and can't reenable them
                AbortMerges();
                if (Asserts.Enabled && !mergingSegments.IsEmpty())
                    throw new InvalidOperationException("we aborted all merges but still have merging segments: " + JavaText.Format(mergingSegments));
            }

            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "rollback: done finish merges");
            }

            // Must pre-close in case it increments changeCount so that we can then
            // set it to false before calling rollbackInternal
            mergeScheduler.Dispose();
            // mark it as closed first to prevent subsequent indexing actions/flushes
            docWriter.Dispose();
            if (Asserts.Enabled && !(!ThreadingUtils.HoldsLock(this)))
                throw new InvalidOperationException("IndexWriter lock should never be hold when aborting");
            // don't sync on IW here
            docWriter.Abort();
            // wait for all concurrently running flushes
            docWriter.flushControl.WaitForFlush();
            PublishFlushedSegments(true); // empty the flush ticket queue otherwise we might not have cleaned up all
            // resources
            eventQueue.Dispose();
            lock (this)
            {
                if (pendingCommit != null)
                {
                    pendingCommit.RollbackCommit(directory);
                    try
                    {
                        deleter.DecRef(pendingCommit);
                    }
                    finally
                    {
                        pendingCommit = null;
                        this.NotifyAll();
                    }
                }

                int totalMaxDoc = segmentInfos.TotalMaxDoc();
                // Keep the same segmentInfos instance but replace all
                // of its SegmentInfo instances so IFD below will remove
                // any segments we flushed since the last commit:
                segmentInfos.RollbackSegmentInfos(rollbackSegments);
                int rollbackMaxDoc = segmentInfos.TotalMaxDoc();
                // now we need to adjust this back to the rolled back SI but don't set it to the absolute
                // value, otherwise we might hide internal bugs
                AdjustPendingNumDocs(-(totalMaxDoc - rollbackMaxDoc));
                if (infoStream.IsEnabled("IW"))
                {
                    infoStream.Message("IW", "rollback: infos=" + SegString(segmentInfos));
                }

                TestPoint("rollback before checkpoint");
                // Ask deleter to locate unreferenced files & remove
                // them ... only when we are not experiencing a tragedy, else
                // these methods throw ACE:
                if (tragedy.Get() == null)
                {
                    deleter.Checkpoint(segmentInfos, false);
                    deleter.Refresh();
                    deleter.Dispose();
                }

                Interlocked.Exchange(ref lastCommitChangeCount, changeCount.Get());
                // Don't bother saving any changes in our segmentInfos
                readerPool.Dispose();
                // Must set closed while inside the same sync block where we call deleter.refresh, else
                // concurrent threads may try to sneak a flush in,
                // after we leave this sync block and before we enter the sync block in the finally clause
                // below that sets closed:
                closed = true;
                IOUtils.Dispose(writeLock, cleanupAndNotify);
            }
        }
        catch (Exception throwable)
        {
            try
            {
                // Must not hold IW's lock while closing
                // mergeScheduler: this can lead to deadlock,
                // e.g. TestIW.testThreadInterruptDeadlock
                IOUtils.CloseWhileHandlingException(mergeScheduler, WrapperUtils.Create(() =>
                {
                    lock (this)
                    {
                        // we tried to be nice about it: do the minimum
                        // don't leak a segments_N file if there is a pending commit
                        if (pendingCommit != null)
                        {
                            try
                            {
                                pendingCommit.RollbackCommit(directory);
                                deleter.DecRef(pendingCommit);
                            }
                            catch (Exception t)
                            {
                                throwable.AddSuppressed(t);
                            }

                            pendingCommit = null;
                        }

                        // close all the closeables we can (but important is readerPool and writeLock to
                        // prevent leaks)
                        IOUtils.CloseWhileHandlingException(readerPool, deleter, writeLock, cleanupAndNotify);
                    }
                }));
            }
            catch (Exception t)
            {
                throwable.AddSuppressed(t);
            }
            finally
            {
                if (throwable.IsBad())
                {
                    try
                    {
                        TragicEvent(throwable, "rollbackInternal");
                    }
                    catch (Exception t1)
                    {
                        throwable.AddSuppressed(t1);
                    }
                }
            }

            throw;
        }
    }

    /// <summary>
    /// <para>
    /// Delete all documents in the index.
    /// </para>
    /// <para>
    /// This method will drop all buffered documents and will remove all segments from the index.
    /// This change will not be visible until a <see cref="Commit()"/> has been called. This method can be
    /// rolled back using <see cref="Rollback()"/>.
    /// </para>
    /// <para>
    /// NOTE: this method is much faster than using <c>deleteDocuments(MatchAllDocsQuery.INSTANCE)</c>. Yet, this method also has different semantics
    /// compared to <see cref="DeleteDocuments(Query[])"/> since internal data structures are cleared as
    /// well as all segment information is forcefully dropped, anti-viral semantics like omitting norms
    /// are reset, or doc value types are cleared. Essentially a call to <see cref="DeleteAll()"/> is
    /// equivalent to creating a new <see cref="IndexWriter"/> with <c>OpenMode.CREATE</c>, while a delete
    /// query only marks documents as deleted.
    /// </para>
    /// <para>
    /// NOTE: this method will forcefully abort all merges in progress. If other threads are running
    /// <see cref="ForceMerge(int)"/>, <see cref="AddIndexes(CodecReader[])"/> or <see cref="ForceMergeDeletes()"/> methods,
    /// they may receive <see cref="MergePolicy.MergeAbortedException"/>s.
    /// </para>
    /// </summary>
    /// <returns>The sequence number for this operation</returns>
    public virtual long DeleteAll()
    {
        EnsureOpen();
        // Remove any buffered docs
        /* hold the full flush lock to prevent concurrent commits / NRT reopens to
         * get in our way and do unnecessary work. -- if we don't lock this here we might
         * get in trouble if we first abort and trash everything we have in memory
         * and keep the thread states locked, the lockAndAbortAll operation
         * also guarantees "point in time semantics", i.e. the checkpoint that we need in terms
         * of logical happens-before relationship in the DW. So we do
         * abort all in-memory structures.
         * We also drop global field numbering during abort to make
         * sure it's just like a fresh index.
         */
        try
        {
            lock (fullFlushLock)
            {
                IDisposable _ = docWriter.LockAndAbortAll();
                long result;
                try
                {
                    ProcessEvents(false);
                    lock (this)
                    {
                        try
                        {
                            // Abort any running merges
                            try
                            {
                                AbortMerges();
                                if (Asserts.Enabled && !(merges.AreEnabled() == false))
                                    throw new InvalidOperationException("merges should be disabled - who enabled them?");
                                if (Asserts.Enabled && !mergingSegments.IsEmpty())
                                    throw new InvalidOperationException("found merging segments but merges are disabled: " + JavaText.Format(mergingSegments));
                            }
                            finally
                            {
                                // abortMerges disables all merges and we need to re-enable them here to make sure
                                // IW can function properly. An exception in abortMerges() might be fatal for IW but
                                // just to be sure
                                // lets re-enable merges anyway.
                                merges.Enable();
                            }

                            AdjustPendingNumDocs(-segmentInfos.TotalMaxDoc());
                            // Remove all segments
                            segmentInfos.Clear();
                            // Ask deleter to locate unreferenced files & remove them:
                            deleter.Checkpoint(segmentInfos, false);
                            /* don't refresh the deleter here since there might
                             * be concurrent indexing requests coming in opening
                             * files on the directory after we called DW#abort()
                             * if we do so these indexing requests might hit FNF exceptions.
                             * We will remove the files incrementally as we go...
                             */
                            // Don't bother saving any changes in our segmentInfos
                            readerPool.DropAll();
                            // Mark that the index has changed
                            changeCount.IncrementAndGet();
                            segmentInfos.Changed();
                            globalFieldNumberMap.Clear();
                            result = docWriter.GetNextSequenceNumber();
                        }
                        catch (Exception t)
                        {
                            if (infoStream.IsEnabled("IW"))
                            {
                                infoStream.Message("IW", "hit exception during deleteAll: " + t);
                            }

                            throw;
                        }
                    }
                }
                catch (Exception t)
                {
                    IOUtils.CloseWhileSuppressingExceptions(t, _);
                    throw;
                }

                _.Dispose();
                return result;
            }
        }
        catch (Exception tragedy) when (tragedy.IsBad())
        {
            TragicEvent(tragedy, "deleteAll");
            throw;
        }
    }

    /// <summary>
    /// Aborts running merges. Be careful when using this method: when you abort a long-running merge,
    /// you lose a lot of work that must later be redone.
    /// </summary>
    private void AbortMerges()
    {
        lock (this)
        {
            long startNS = JavaSystem.NanoTime();
            merges.Disable();
            // Abort all pending & running merges:
            IOUtils.ApplyToAll(pendingMerges, (merge) =>
            {
                if (infoStream.IsEnabled("IW"))
                {
                    infoStream.Message("IW", "now abort pending merge " + SegString(merge.segments));
                }

                AbortOneMerge(merge);
                MergeFinish(merge);
            });
            pendingMerges.Clear();
            // abort any merges pending from addIndexes(CodecReader...)
            addIndexesMergeSource.AbortPendingMerges();
            foreach (MergePolicy.OneMerge merge in runningMerges)
            {
                if (infoStream.IsEnabled("IW"))
                {
                    infoStream.Message("IW", "now abort running merge " + SegString(merge.segments));
                }

                merge.SetAborted();
            }

            // We wait here to make all merges stop.  It should not
            // take very long because they periodically check if
            // they are aborted.
            while (runningMerges.Count + runningAddIndexesMerges.Count != 0)
            {
                if (infoStream.IsEnabled("IW"))
                {
                    infoStream.Message("IW", "now wait for " + runningMerges.Count + " running merge/s to abort; currently running addIndexes: " + runningAddIndexesMerges.Count);
                }

                DoWait();
            }

            this.NotifyAll();
            if (infoStream.IsEnabled("IW"))
            {
                double elapsedSec = (JavaSystem.NanoTime() - startNS) / (double)TimeUnit.SECONDS.ToNanos(1);
                infoStream.Message("IW", String.Format(Locale.ROOT, "all running merges have aborted [{0:F3} seconds]", elapsedSec));
            }
        }
    }

    /// <summary>
    /// <para>
    /// Wait for any currently outstanding merges to finish.
    /// </para>
    /// <para>
    /// It is guaranteed that any merges started prior to calling this method will have completed
    /// once this method completes.
    /// </para>
    /// </summary>
    internal virtual void WaitForMerges()
    {
        // Give merge scheduler last chance to run, in case
        // any pending merges are waiting. We can't hold IW's lock
        // when going into merge because it can lead to deadlock.
        mergeScheduler.Merge(mergeSource, MergeTrigger.CLOSING);
        lock (this)
        {
            EnsureOpen(false);
            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "waitForMerges");
            }

            while (pendingMerges.Count > 0 || runningMerges.Count() > 0)
            {
                DoWait();
            }

            // sanity check
            if (Asserts.Enabled && !(0 == mergingSegments.Count))
                throw new InvalidOperationException("0==mergingSegments.Count");
            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "waitForMerges done");
            }
        }
    }

    /// <summary>
    /// Called whenever the SegmentInfos has been updated and the index files referenced exist
    /// (correctly) in the index directory.
    /// </summary>
    private void Checkpoint()
    {
        lock (this)
        {
            Changed();
            deleter.Checkpoint(segmentInfos, false);
        }
    }

    /// <summary>
    /// Checkpoints with IndexFileDeleter, so it's aware of new files, and increments changeCount, so
    /// on close/commit we will write a new segments file, but does NOT bump segmentInfos.version.
    /// </summary>
    private void CheckpointNoSIS()
    {
        lock (this)
        {
            changeCount.IncrementAndGet();
            deleter.Checkpoint(segmentInfos, false);
        }
    }

    /// <summary>
    /// Called internally if any index state has changed.
    /// </summary>
    private void Changed()
    {
        lock (this)
        {
            changeCount.IncrementAndGet();
            segmentInfos.Changed();
        }
    }

    private long PublishFrozenUpdates(FrozenBufferedUpdates packet)
    {
        lock (this)
        {
            if (Asserts.Enabled && !(packet != null && packet.Any()))
                throw new InvalidOperationException("packet!=null&&packet.Any()");
            long nextGen = bufferedUpdatesStream.Push(packet);
            // Do this as an event so it applies higher in the stack when we are not holding
            // DocumentsWriterFlushQueue.purgeLock:
            eventQueue.Add((w) =>
            {
                try
                {
                    // we call tryApply here since we don't want to block if a refresh or a flush is already
                    // applying the
                    // packet. The flush will retry this packet anyway to ensure all of them are applied
                    TryApply(packet);
                }
                catch (Exception t)
                {
                    w.OnTragicEvent(t, "applyUpdatesPacket");
                    throw;
                }

                w.flushDeletesCount.IncrementAndGet();
            });
            return nextGen;
        }
    }

    /// <summary>
    /// Atomically adds the segment private delete packet and publishes the flushed segments
    /// SegmentInfo to the index writer.
    /// </summary>
    private void PublishFlushedSegment(SegmentCommitInfo newSegment, FieldInfos fieldInfos, FrozenBufferedUpdates packet, FrozenBufferedUpdates globalPacket, Sorter.DocMap sortMap)
    {
        lock (this)
        {
            bool published = false;
            try
            {
                // Lock order IW -> BDS
                EnsureOpen(false);
                if (infoStream.IsEnabled("IW"))
                {
                    infoStream.Message("IW", "publishFlushedSegment " + newSegment.ToStringVerbose());
                }

                if (globalPacket != null && globalPacket.Any())
                {
                    PublishFrozenUpdates(globalPacket);
                }

                // Publishing the segment must be sync'd on IW -> BDS to make the sure
                // that no merge prunes away the seg. private delete packet
                long nextGen;
                if (packet != null && packet.Any())
                {
                    nextGen = PublishFrozenUpdates(packet);
                }
                else
                {
                    // Since we don't have a delete packet to apply we can get a new
                    // generation right away
                    nextGen = bufferedUpdatesStream.GetNextGen();
                    // No deletes/updates here, so marked finished immediately:
                    bufferedUpdatesStream.FinishedSegment(nextGen);
                }

                if (infoStream.IsEnabled("IW"))
                {
                    infoStream.Message("IW", "publish sets newSegment delGen=" + nextGen + " seg=" + SegString(newSegment));
                }

                newSegment.SetBufferedDeletesGen(nextGen);
                segmentInfos.Add(newSegment);
                published = true;
                Checkpoint();
                if (packet != null && packet.Any() && sortMap != null)
                {
                    // TODO: not great we do this heavyish op while holding IW's monitor lock,
                    // but it only applies if you are using sorted indices and updating doc values:
                    ReadersAndUpdates rld = GetPooledInstance(newSegment, true);
                    rld.sortMap = sortMap; // DON't release this ReadersAndUpdates we need to stick with that sortMap
                }

                FieldInfo fieldInfo = fieldInfos.FieldInfo(config.softDeletesField); // will return null if no soft deletes are present
                // this is a corner case where documents delete them-self with soft deletes. This is used to
                // build delete tombstones etc. in this case we haven't seen any updates to the DV in this
                // fresh flushed segment.
                // if we have seen updates the update code checks if the segment is fully deleted.
                bool hasInitialSoftDeleted = (fieldInfo != null && fieldInfo.GetDocValuesGen() == -1 && fieldInfo.GetDocValuesType() != DocValuesType.NONE);
                bool isFullyHardDeleted = newSegment.GetDelCount() == newSegment.info.MaxDoc();
                // we either have a fully hard-deleted segment or one or more docs are soft-deleted. In both
                // cases we need
                // to go and check if they are fully deleted. This has a nice side effect that we now have
                // accurate numbers for the soft delete right after we flushed to disk.
                if (hasInitialSoftDeleted || isFullyHardDeleted)
                {
                    // this operation is only really executed if needed. If soft-deletes are not configured it
                    // will only be executed if we deleted all docs in this newly flushed segment.
                    ReadersAndUpdates rld = GetPooledInstance(newSegment, true);
                    try
                    {
                        if (IsFullyDeleted(rld))
                        {
                            DropDeletedSegment(newSegment);
                            Checkpoint();
                        }
                    }
                    finally
                    {
                        Release(rld);
                    }
                }
            }
            finally
            {
                if (published == false)
                {
                    AdjustPendingNumDocs(-newSegment.info.MaxDoc());
                }

                flushCount.IncrementAndGet();
                DoAfterFlush();
            }
        }
    }

    private void ResetMergeExceptions()
    {
        lock (this)
        {
            mergeExceptions.Clear();
            mergeGen++;
        }
    }

    private void NoDupDirs(params Directory[] dirs)
    {
        HashSet<Directory> dups = new HashSet<Directory>();
        for (int i = 0; i < dirs.Length; i++)
        {
            if (dups.Contains(dirs[i]))
                throw new ArgumentException("Directory " + dirs[i] + " appears more than once");
            if (dirs[i] == directoryOrig)
                throw new ArgumentException("Cannot add directory to itself");
            dups.Add(dirs[i]);
        }
    }

    /// <summary>
    /// Acquires write locks on all the directories; be sure to match with a call to <c>IOUtils.Dispose</c> in a finally clause.
    /// </summary>
    private IList<Lucene.Store.Lock> AcquireWriteLocks(params Directory[] dirs)
    {
        IList<Lucene.Store.Lock> locks = new List<Lucene.Store.Lock>(dirs.Length);
        foreach (Directory dir in dirs)
        {
            try
            {
                locks.Add(dir.ObtainLock(WRITE_LOCK_NAME));
            }
            catch (Exception t)
            {
                // Release all previously acquired locks:
                IOUtils.CloseWhileSuppressingExceptions(t, locks);
                throw;
            }
        }

        return locks;
    }

    /// <summary>
    /// <para>
    /// Adds all segments from an array of indexes into this index.
    /// </para>
    /// <para>
    /// This may be used to parallelize batch indexing. A large document collection can be broken
    /// into sub-collections. Each sub-collection can be indexed in parallel, on a different thread,
    /// process or machine. The complete index can then be created by merging sub-collection indexes
    /// with this method.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> this method acquires the write lock in each directory, to ensure that no <c>IndexWriter</c> is currently open or tries to open while this is running.
    /// </para>
    /// <para>
    /// This method is transactional in how Exceptions are handled: it does not commit a new
    /// segments_N file until all indexes are added. This means if an Exception occurs (for example
    /// disk full), then either no indexes will have been added or they all will have been.
    /// </para>
    /// <para>
    /// Note that this requires temporary free space in the <see cref="Directory"/> up to 2X the sum of
    /// all input indexes (including the starting index). If readers/searchers are open against the
    /// starting index, then temporary free space required will be higher by the size of the starting
    /// index (see <see cref="ForceMerge(int)"/> for details).
    /// </para>
    /// <para>
    /// This requires this index not be among those to be added.
    /// </para>
    /// <para>
    /// All added indexes must have been created by the same Lucene version as this index.
    /// </para>
    /// </summary>
    /// <returns>The sequence number for this operation</returns>
    /// <exception cref="CorruptIndexException">if the index is corrupt</exception>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    /// <exception cref="ArgumentException">if addIndexes would cause the index to exceed <see cref="MAX_DOCS"/>, or if the incoming index sort does not match this index's index sort</exception>
    public virtual long AddIndexes(params Directory[] dirs)
    {
        EnsureOpen();
        NoDupDirs(dirs);
        IList<Lucene.Store.Lock> locks = AcquireWriteLocks(dirs);
        Sort indexSort = config.GetIndexSort();
        long seqNo;
        try
        {
            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "flush at addIndexes(Directory...)");
            }

            Flush(false, true);
            IList<SegmentCommitInfo> infos = new List<SegmentCommitInfo>();
            // long so we can detect int overflow:
            long totalMaxDoc = 0;
            IList<SegmentInfos> commits = new List<SegmentInfos>(dirs.Length);
            foreach (Directory dir in dirs)
            {
                if (infoStream.IsEnabled("IW"))
                {
                    infoStream.Message("IW", "addIndexes: process directory " + dir);
                }

                // read infos from dir
                SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
                if (segmentInfos.GetIndexCreatedVersionMajor() != sis.GetIndexCreatedVersionMajor())
                {
                    throw new ArgumentException("Cannot use addIndexes(Directory) with indexes that have been created " + "by a different Lucene version. The current index was generated by Lucene " + segmentInfos.GetIndexCreatedVersionMajor() + " while one of the directories contains an index that was generated with Lucene " + sis.GetIndexCreatedVersionMajor());
                }

                totalMaxDoc += sis.TotalMaxDoc();
                commits.Add(sis);
            }

            // Best-effort up front check:
            TestReserveDocs(totalMaxDoc);
            try
            {
                foreach (SegmentInfos sis in commits)
                {
                    foreach (SegmentCommitInfo info in sis)
                    {
                        if (Asserts.Enabled && !(!infos.Contains(info)))
                            throw new InvalidOperationException("dup info dir=" + info.info.dir + " name=" + info.info.name);
                        Sort segmentIndexSort = info.info.GetIndexSort();
                        if (indexSort != null && (segmentIndexSort == null || IsCongruentSort(indexSort, segmentIndexSort) == false))
                        {
                            throw new ArgumentException("cannot change index sort from " + segmentIndexSort + " to " + indexSort);
                        }

                        string newSegName = NewSegmentName();
                        if (infoStream.IsEnabled("IW"))
                        {
                            infoStream.Message("IW", "addIndexes: process segment origName=" + info.info.name + " newName=" + newSegName + " info=" + info);
                        }

                        IOContext context = IOContext.Flush(new FlushInfo(info.info.MaxDoc(), info.SizeInBytes()));
                        FieldInfos fis = ReadFieldInfos(info);
                        foreach (FieldInfo fi in fis)
                        {
                            // This will throw exceptions if any of the incoming fields
                            // has an illegal schema change
                            globalFieldNumberMap.AddOrGet(fi);
                        }

                        infos.Add(CopySegmentAsIs(info, newSegName, context));
                    }
                }
            }
            catch (Exception)
            {
                foreach (SegmentCommitInfo sipc in infos)
                {
                    // Safe: these files must exist
                    DeleteNewFiles(sipc.Files());
                }

                throw;
            }

            lock (this)
            {
                try
                {
                    EnsureOpen();
                    // Now reserve the docs, just before we update SIS:
                    ReserveDocs(totalMaxDoc);
                    seqNo = docWriter.GetNextSequenceNumber();
                }
                catch (Exception)
                {
                    foreach (SegmentCommitInfo sipc in infos)
                    {
                        // Safe: these files must exist
                        DeleteNewFiles(sipc.Files());
                    }

                    throw;
                }

                segmentInfos.AddAll(infos);
                foreach (SegmentCommitInfo info in infos)
                {
                    TrackIndexSort(info.info.GetIndexSort());
                }

                Checkpoint();
            }
        }
        catch (Exception t)
        {
            try
            {
                if (t.IsBad())
                {
                    TragicEvent(t, "addIndexes(Directory...)");
                }
            }
            finally
            {
                IOUtils.CloseWhileSuppressingExceptions(t, locks);
            }

            throw;
        }

        IOUtils.Dispose(locks);
        MaybeMerge();
        return seqNo;
    }

    private void ValidateMergeReader(CodecReader leaf)
    {
        LeafMetaData segmentMeta = leaf.GetMetaData();
        if (segmentInfos.GetIndexCreatedVersionMajor() != segmentMeta.createdVersionMajor)
        {
            throw new ArgumentException("Cannot merge a segment that has been created with major version " + segmentMeta.createdVersionMajor + " into this index which has been created by major version " + segmentInfos.GetIndexCreatedVersionMajor());
        }

        if (segmentInfos.GetIndexCreatedVersionMajor() >= 7 && segmentMeta.minVersion == null)
        {
            throw new InvalidOperationException("Indexes created on or after Lucene 7 must record the created version major, but " + leaf + " hides it");
        }

        Sort leafIndexSort = segmentMeta.sort;
        if (config.GetIndexSort() != null && (leafIndexSort == null || IsCongruentSort(config.GetIndexSort(), leafIndexSort) == false))
        {
            throw new ArgumentException("cannot change index sort from " + leafIndexSort + " to " + config.GetIndexSort());
        }
    }

    /// <summary>
    /// <para>
    /// Merges the provided indexes into this index.
    /// </para>
    /// <para>
    /// The provided IndexReaders are not closed.
    /// </para>
    /// <para>
    /// See <see cref="AddIndexes(Directory[])"/> for details on transactional semantics, temporary free space
    /// required in the Directory, and non-CFS segments on an Exception.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> empty segments are dropped by this method and not added to this index.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> provided <see cref="LeafReader"/>s are merged as specified by the <see cref="MergePolicy.FindMerges(CodecReader[])"/> API. Default behavior is to merge all provided readers
    /// into a single segment. You can modify this by overriding the <c>findMerge</c> API in your
    /// custom merge policy.
    /// </para>
    /// </summary>
    /// <returns>The sequence number for this operation</returns>
    /// <exception cref="CorruptIndexException">if the index is corrupt</exception>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    /// <exception cref="ArgumentException">if addIndexes would cause the index to exceed <see cref="MAX_DOCS"/></exception>
    public virtual long AddIndexes(params CodecReader[] readers)
    {
        EnsureOpen();
        // long so we can detect int overflow:
        long numDocs = 0;
        long seqNo;
        try
        {
            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "flush at addIndexes(CodecReader...)");
            }

            Flush(false, true);
            // Best effort up front validations
            foreach (CodecReader leaf in readers)
            {
                ValidateMergeReader(leaf);
                foreach (FieldInfo fi in leaf.GetFieldInfos())
                {
                    globalFieldNumberMap.VerifyFieldInfo(fi);
                }

                numDocs += leaf.NumDocs();
            }

            TestReserveDocs(numDocs);
            lock (this)
            {
                EnsureOpen();
                if (merges.AreEnabled() == false)
                {
                    throw new ObjectDisposedException("this IndexWriter is closed. Cannot execute addIndexes(CodecReaders...) API");
                }
            }

            MergePolicy mergePolicy = config.GetMergePolicy();
            MergePolicy.MergeSpecification spec = mergePolicy.FindMerges(readers);
            if (spec != null)
            {
                foreach (MergePolicy.OneMerge merge in spec.merges)
                {
                    // This API merges on its own path, which writes a single segment.
                    if (merge.IsPartitioned())
                    {
                        throw new NotSupportedException("addIndexes(CodecReader...) cannot run a partitioned merge");
                    }
                }
            }

            bool mergeSuccess = false;
            if (spec != null && spec.merges.Count > 0)
            {
                try
                {
                    spec.merges.ForEach(addIndexesMergeSource.RegisterMerge);
                    mergeScheduler.Merge(addIndexesMergeSource, MergeTrigger.ADD_INDEXES);
                    spec.Await();
                    mergeSuccess = spec.merges.Stream().AllMatch((m) => m.HasCompletedSuccessfully().OrElse(false));
                }
                finally
                {
                    if (mergeSuccess == false)
                    {
                        foreach (MergePolicy.OneMerge merge in spec.merges)
                        {
                            if (merge.GetMergeInfo() != null)
                            {
                                DeleteNewFiles(merge.GetMergeInfo().Files());
                            }
                        }
                    }
                }
            }
            else
            {
                if (infoStream.IsEnabled("IW"))
                {
                    if (spec == null)
                    {
                        infoStream.Message("addIndexes(CodecReaders...)", "received null mergeSpecification from MergePolicy. No indexes to add, returning..");
                    }
                    else
                    {
                        infoStream.Message("addIndexes(CodecReaders...)", "received empty mergeSpecification from MergePolicy. No indexes to add, returning..");
                    }
                }

                return docWriter.GetNextSequenceNumber();
            }

            if (mergeSuccess)
            {
                IList<SegmentCommitInfo> infos = new List<SegmentCommitInfo>();
                long totalDocs = 0;
                foreach (MergePolicy.OneMerge merge in spec.merges)
                {
                    totalDocs += merge.totalMaxDoc;
                    if (merge.GetMergeInfo() != null)
                    {
                        infos.Add(merge.GetMergeInfo());
                    }
                }

                lock (this)
                {
                    if (infos.IsEmpty() == false)
                    {
                        bool registerSegmentSuccess = false;
                        try
                        {
                            EnsureOpen();
                            // Reserve the docs, just before we update SIS:
                            ReserveDocs(totalDocs);
                            registerSegmentSuccess = true;
                        }
                        finally
                        {
                            if (registerSegmentSuccess == false)
                            {
                                foreach (SegmentCommitInfo sipc in infos)
                                {
                                    // Safe: these files must exist
                                    DeleteNewFiles(sipc.Files());
                                }
                            }
                        }

                        segmentInfos.AddAll(infos);
                        Checkpoint();
                    }

                    seqNo = docWriter.GetNextSequenceNumber();
                }
            }
            else
            {
                if (infoStream.IsEnabled("IW"))
                {
                    infoStream.Message("addIndexes(CodecReaders...)", "failed to successfully merge all provided readers.");
                }

                foreach (MergePolicy.OneMerge merge in spec.merges)
                {
                    if (merge.IsAborted())
                    {
                        throw new MergePolicy.MergeAbortedException("merge was aborted.");
                    }

                    Exception t = merge.GetException();
                    if (t != null)
                    {
                        IOUtils.RethrowAlways(t);
                    }
                }

                // If no merge hit an exception, and merge was not aborted, but we still failed to add
                // indexes, fail the API
                throw new Exception("failed to successfully merge all provided readers in addIndexes(CodecReader...)");
            }
        }
        catch (Exception tragedy) when (tragedy.IsBad())
        {
            TragicEvent(tragedy, "addIndexes(CodecReader...)");
            throw;
        }

        MaybeMerge();
        return seqNo;
    }

    private class AddIndexesMergeSource : MergeScheduler.MergeSource
    {
        private readonly ArrayDeque<MergePolicy.OneMerge> pendingAddIndexesMerges = new ArrayDeque<MergePolicy.OneMerge>();
        private readonly IndexWriter writer;
        public AddIndexesMergeSource(IndexWriter writer)
        {
            this.writer = writer;
            this.pclass = writer;
        }

        public virtual void RegisterMerge(MergePolicy.OneMerge merge)
        {
            try
            {
                this.pclass.AddEstimatedBytesToMerge(merge);
            }
            catch (IOException e)
            {
                throw new IOException(nameof(IOException), e);
            }

            lock (this.pclass)
            {
                pendingAddIndexesMerges.Add(merge);
            }
        }

        public virtual MergePolicy.OneMerge GetNextMerge()
        {
            lock (this.pclass)
            {
                if (HasPendingMerges() == false)
                {
                    return null;
                }

                MergePolicy.OneMerge merge = pendingAddIndexesMerges.Remove();
                this.pclass.runningMerges.Add(merge);
                return merge;
            }
        }

        public virtual void OnMergeFinished(MergePolicy.OneMerge merge)
        {
            lock (this.pclass)
            {
                this.pclass.runningMerges.Remove(merge);
            }
        }

        public virtual bool HasPendingMerges()
        {
            return pendingAddIndexesMerges.Count > 0;
        }

        public virtual void AbortPendingMerges()
        {
            lock (this.pclass)
            {
                IOUtils.ApplyToAll(pendingAddIndexesMerges, (merge) =>
                {
                    if (this.pclass.infoStream.IsEnabled("IW"))
                    {
                        this.pclass.infoStream.Message("IW", "now abort pending addIndexes merge");
                    }

                    merge.SetAborted();
                    merge.Dispose(false, false, (_) =>
                    {
                    });
                    OnMergeFinished(merge);
                });
                pendingAddIndexesMerges.Clear();
            }
        }

        public virtual void Merge(MergePolicy.OneMerge merge)
        {
            bool success = false;
            try
            {
                writer.AddIndexesReaderMerge(merge);
                success = true;
                if (this.pclass.infoStream != null && this.pclass.infoStream.IsEnabled("IW"))
                {
                    if (merge.info == null)
                    {
                        this.pclass.infoStream.Message("IW", "dropped 100% deleted segment");
                    }
                    else
                    {
                        this.pclass.infoStream.Message("IW", "merged new segment " + merge.info.ToStringVerbose());
                    }
                }
            }
            catch (Exception t)
            {
                this.pclass.HandleMergeException(t, merge);
            }
            finally
            {
                lock (this.pclass)
                {
                    merge.Dispose(success, false, (_) =>
                    {
                    });
                    OnMergeFinished(merge);
                }
            }
        }

        private readonly IndexWriter pclass;
    }

    /// <summary>
    /// <para>
    /// Runs a single merge operation for <see cref="IndexWriter.AddIndexes(CodecReader[])"/>.
    /// </para>
    /// <para>
    /// Merges and creates a SegmentInfo, for the readers grouped together in provided OneMerge.
    /// </para>
    /// </summary>
    /// <param name="merge">OneMerge object initialized from readers.</param>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    public virtual void AddIndexesReaderMerge(MergePolicy.OneMerge merge)
    {
        merge.MergeInit();
        merge.CheckAborted();
        // long so we can detect int overflow:
        long numDocs = 0;
        string mergedName = NewSegmentName();
        Directory mergeDirectory = mergeScheduler.WrapForMerge(merge, directory);
        int numSoftDeleted = 0;
        bool hasBlocks = false;
        foreach (MergePolicy.MergeReader reader in merge.GetMergeReader())
        {
            CodecReader leaf = reader.codecReader;
            numDocs += leaf.NumDocs();
            foreach (LeafReaderContext lcontext in reader.codecReader.Leaves())
            {
                hasBlocks |= lcontext.Reader().GetMetaData().hasBlocks;
            }

            if (softDeletesEnabled)
            {
                Bits liveDocs = reader.hardLiveDocs;
                numSoftDeleted += PendingSoftDeletes.CountSoftDeletes(FieldExistsQuery.GetDocValuesDocIdSetIterator(config.GetSoftDeletesField(), leaf), liveDocs);
            }
        }

        // Best-effort up front check:
        TestReserveDocs(numDocs);
        IOContext context = IOContext.Merge(new MergeInfo(checked((int)numDocs), -1, false, UNBOUNDED_MAX_MERGE_SEGMENTS));
        TrackingDirectoryWrapper trackingDir = new TrackingDirectoryWrapper(mergeDirectory);
        Codec codec = config.GetCodec();
        // We set the min version to null for now, it will be set later by SegmentMerger
        SegmentInfo segInfo = new SegmentInfo(directoryOrig, Version.LATEST, null, mergedName, -1, false, hasBlocks, codec, Collections.EmptyMap<string, string>(), StringHelper.RandomId(), Collections.EmptyMap<string, string>(), config.GetIndexSort());
        List<CodecReader> readers = new List<CodecReader>();
        foreach (MergeReader mr in merge.GetMergeReader())
        {
            CodecReader reader = merge.WrapForMerge(mr.codecReader);
            readers.Add(reader);
        }

        // Don't reorder if an explicit sort is configured.
        bool hasIndexSort = config.GetIndexSort() != null;
        // Don't reorder if blocks can't be identified using the parent field.
        bool hasBlocksButNoParentField = readers.Stream().Map(v => v.GetMetaData()).AnyMatch(v => v.hasBlocks) && readers.Stream().Map(v => v.GetFieldInfos()).Map(v => v.GetParentField()).AnyMatch(Objects.IsNull);
        Executor intraMergeExecutor = mergeScheduler.GetIntraMergeExecutor(merge);
        if (hasIndexSort == false && hasBlocksButNoParentField == false && readers.IsEmpty() == false)
        {
            CodecReader mergedReader = SlowCompositeCodecReaderWrapper.Wrap(readers);
            DocMap docMap = merge.Reorder(mergedReader, directory, intraMergeExecutor);
            if (docMap != null)
            {
                readers = Collections.SingletonList(SortingCodecReader.Wrap(mergedReader, docMap, null));
            }
        }

        SegmentMerger merger = new SegmentMerger(readers, segInfo, infoStream, trackingDir, globalFieldNumberMap, context, intraMergeExecutor, merge);
        try
        {
            if (!merger.ShouldMerge())
            {
                return;
            }

            merge.CheckAborted();
            lock (this)
            {
                runningAddIndexesMerges.Add(merger);
            }

            merge.mergeStartNS = JavaSystem.NanoTime();
            try
            {
                // merge 'em
                merger.Merge();
            }
            finally
            {
                lock (this)
                {
                    runningAddIndexesMerges.Remove(merger);
                    this.NotifyAll();
                }
            }
        }
        finally
        {
            merger.CleanupMerge();
        }

        merge.SetMergeInfo(new SegmentCommitInfo(segInfo, 0, numSoftDeleted, -1L, -1L, -1L, StringHelper.RandomId()));
        merge.GetMergeInfo().info.SetFiles(new HashSet<string>(trackingDir.GetCreatedFiles()));
        trackingDir.ClearCreatedFiles();
        SetDiagnostics(merge.GetMergeInfo().info, SOURCE_ADDINDEXES_READERS);
        MergePolicy mergePolicy = config.GetMergePolicy();
        bool useCompoundFile;
        lock (this)
        {
            merge.CheckAborted();
            useCompoundFile = merge.GetMergeInfo().info.GetCodec().CompoundFormat().UseCompoundFile(mergePolicy.Size(merge.GetMergeInfo(), this), mergePolicy);
        }

        // Now create the compound file if needed
        if (useCompoundFile)
        {
            ICollection<string> filesToDelete = merge.GetMergeInfo().Files();
            TrackingDirectoryWrapper trackingCFSDir = new TrackingDirectoryWrapper(mergeDirectory);
            // createCompoundFile tries to clean up, but it might not always be able to...
            CreateCompoundFile(infoStream, trackingCFSDir, merge.GetMergeInfo().info, context, this.DeleteNewFiles);
            // creating cfs resets the files tracked in SegmentInfo. if it succeeds, we
            // delete the non cfs files directly as they are not tracked anymore.
            DeleteNewFiles(filesToDelete);
            merge.GetMergeInfo().info.SetUseCompoundFile(true);
        }

        merge.SetMergeInfo(merge.info);
        // Have codec write SegmentInfo.  Must do this after
        // creating CFS so that 1) .si isn't slurped into CFS,
        // and 2) .si reflects useCompoundFile=true change
        // above:
        codec.SegmentInfoFormat().Write(trackingDir, merge.GetMergeInfo().info, context);
        merge.GetMergeInfo().info.AddFiles(trackingDir.GetCreatedFiles()); // Return without registering the segment files with IndexWriter.
                                                                           // We do this together for all merges triggered by an addIndexes API,
                                                                           // to keep the API transactional.
    }

    /// <summary>
    /// Copies the segment files as-is into the IndexWriter's directory.
    /// </summary>
    private SegmentCommitInfo CopySegmentAsIs(SegmentCommitInfo info, string segName, IOContext context)
    {
        // Same SI as before but we change directory and name
        SegmentInfo newInfo = new SegmentInfo(directoryOrig, info.info.GetVersion(), info.info.GetMinVersion(), segName, info.info.MaxDoc(), info.info.GetUseCompoundFile(), info.info.GetHasBlocks(), info.info.GetCodec(), info.info.GetDiagnostics(), info.info.GetId(), info.info.GetAttributes(), info.info.GetIndexSort());
        SegmentCommitInfo newInfoPerCommit = new SegmentCommitInfo(newInfo, info.GetDelCount(), info.GetSoftDelCount(), info.GetDelGen(), info.GetFieldInfosGen(), info.GetDocValuesGen(), info.GetId());
        newInfo.SetFiles(info.info.Files());
        newInfoPerCommit.SetFieldInfosFiles(info.GetFieldInfosFiles());
        newInfoPerCommit.SetDocValuesUpdatesFiles(info.GetDocValuesUpdatesFiles());
        // Carry over the incremental doc-values overlay generations (the copied update files keep their
        // gen numbers).
        foreach (KeyValuePair<int, long[]> e in info.GetDocValuesOverlays().EntrySet())
        {
            long[] packed = e.Value;
            newInfoPerCommit.SetDocValuesOverlay(e.Key, packed[0], ArrayUtil.CopyOfSubArray(packed, 1, packed.Length));
        }

        HashSet<string> copiedFiles = new HashSet<string>();
        try
        {
            // Copy the segment's files
            foreach (string file in info.Files())
            {
                string newFileName = newInfo.NamedForThisSegment(file);
                directory.CopyFrom(info.info.dir, file, newFileName, context);
                copiedFiles.Add(newFileName);
            }
        }
        catch (Exception)
        {
            // Safe: these files must exist
            DeleteNewFiles(copiedFiles);
            throw;
        }

        if (Asserts.Enabled && !copiedFiles.SetEquals(newInfoPerCommit.Files()))
            throw new InvalidOperationException("copiedFiles=" + string.Join(',', copiedFiles) + " vs " + string.Join(',', newInfoPerCommit.Files()));
        return newInfoPerCommit;
    }

    /// <summary>
    /// A hook for extending classes to execute operations after pending added and deleted documents
    /// have been flushed to the Directory but before the change is committed (new segments_N file
    /// written).
    /// </summary>
    protected virtual void DoAfterFlush()
    {
    }

    /// <summary>
    /// A hook for extending classes to execute operations before pending added and deleted documents
    /// are flushed to the Directory.
    /// </summary>
    protected virtual void DoBeforeFlush()
    {
    }

    /// <summary>
    /// <para>
    /// Expert: prepare for commit. This does the first phase of 2-phase commit. This method does all
    /// steps necessary to commit changes since this writer was opened: flushes pending added and
    /// deleted docs, syncs the index files, writes most of next segments_N file. After calling this
    /// you must call either <see cref="Commit()"/> to finish the commit, or <see cref="Rollback()"/> to revert
    /// the commit and undo all changes done since the writer was opened.
    /// </para>
    /// <para>
    /// You can also just call <see cref="Commit()"/> directly without prepareCommit first in which case
    /// that method will internally call prepareCommit.
    /// </para>
    /// </summary>
    /// <returns>The sequence number of the last operation in the commit.
    ///     All sequence numbers &lt;= this value will be reflected in the commit, and all others will
    ///     not.</returns>
    public long PrepareCommit()
    {
        EnsureOpen();
        Interlocked.Exchange(ref pendingSeqNo, PrepareCommitInternal());
        // we must do this outside of the commitLock else we can deadlock:
        if (maybeMerge.GetAndSet(false))
        {
            MaybeMerge(config.GetMergePolicy(), MergeTrigger.FULL_FLUSH, UNBOUNDED_MAX_MERGE_SEGMENTS);
        }

        return Interlocked.Read(ref pendingSeqNo);
    }

    /// <summary>
    /// <para>
    /// Expert: Flushes the next pending writer per thread buffer if available or the largest active
    /// non-pending writer per thread buffer in the calling thread. This can be used to flush documents
    /// to disk outside of an indexing thread. In contrast to <see cref="Flush()"/> this won't mark all
    /// currently active indexing buffers as flush-pending.
    /// </para>
    /// <para>
    /// Note: this method is best-effort and might not flush any segments to disk. If there is a
    /// full flush happening concurrently multiple segments might have been flushed. Users of this API
    /// can access the IndexWriters current memory consumption via <see cref="RamBytesUsed()"/>
    /// </para>
    /// </summary>
    /// <returns><c>true</c> iff this method flushed at least on segment to disk.</returns>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public bool FlushNextBuffer()
    {
        try
        {
            if (docWriter.FlushOneDWPT())
            {
                ProcessEvents(true);
                // we wrote a segment
                return true;
            }

            return false;
        }
        catch (Exception tragedy) when (tragedy.IsBad())
        {
            TragicEvent(tragedy, "flushNextBuffer");
            throw;
        }
        finally
        {
            MaybeCloseOnTragicEvent();
        }
    }

    private long PrepareCommitInternal()
    {
        startCommitTime = JavaSystem.NanoTime();
        lock (commitLock)
        {
            EnsureOpen(false);
            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "prepareCommit: flush");
                infoStream.Message("IW", "  index before flush " + SegString());
            }

            if (tragedy.Get() != null)
            {
                throw new InvalidOperationException("this writer hit an unrecoverable error; cannot commit", tragedy.Get());
            }

            if (pendingCommit != null)
            {
                throw new InvalidOperationException("prepareCommit was already called with no corresponding call to commit");
            }

            DoBeforeFlush();
            TestPoint("startDoFlush");
            SegmentInfos toCommit = null;
            bool anyChanges = false;
            long seqNo;
            MergePolicy.MergeSpecification pointInTimeMerges = null;
            AtomicBoolean stopAddingMergedSegments = new AtomicBoolean(false);
            long maxCommitMergeWaitMillis = config.GetMaxFullFlushMergeWaitMillis();
            try
            {
                lock (fullFlushLock)
                {
                    bool flushed = false;
                    try
                    {
                        seqNo = docWriter.FlushAllThreads();
                        if (seqNo < 0)
                        {
                            anyChanges = true;
                            seqNo = -seqNo;
                        }

                        if (anyChanges == false)
                        {
                            // prevent double increment since docWriter#doFlush increments the flushCount
                            // if we flushed anything.
                            flushCount.IncrementAndGet();
                        }

                        PublishFlushedSegments(true);
                        // cannot pass triggerMerges=true here else it can lead to deadlock:
                        ProcessEvents(false);
                        flushed = true;
                        ApplyAllDeletesAndUpdates();
                        lock (this)
                        {
                            WriteReaderPool(true);
                            if (changeCount.Get() != Interlocked.Read(ref lastCommitChangeCount))
                            {
                                // There are changes to commit, so we will write a new segments_N in startCommit.
                                // The act of committing is itself an NRT-visible change (an NRT reader that was
                                // just opened before this should see it on reopen) so we increment changeCount
                                // and segments version so a future NRT reopen will see the change:
                                changeCount.IncrementAndGet();
                                segmentInfos.Changed();
                            }

                            if (commitUserData != null)
                            {
                                Dictionary<string, string> userData = new Dictionary<string, string>();
                                foreach (KeyValuePair<string, string> ent in commitUserData)
                                {
                                    userData.Put(ent.GetKey(), ent.GetValue());
                                }

                                segmentInfos.SetUserData(userData, false);
                            }

                            // Must clone the segmentInfos while we still
                            // hold fullFlushLock and while sync'd so that
                            // no partial changes (eg a delete w/o
                            // corresponding add from an updateDocument) can
                            // sneak into the commit point:
                            toCommit = segmentInfos.Clone();
                            Interlocked.Exchange(ref pendingCommitChangeCount, changeCount.Get());
                            // This protects the segmentInfos we are now going
                            // to commit.  This is important in case, eg, while
                            // we are trying to sync all referenced files, a
                            // merge completes which would otherwise have
                            // removed the files we are now syncing.
                            deleter.IncRef(toCommit.Files(false));
                            if (maxCommitMergeWaitMillis > 0)
                            {
                                // we can safely call preparePointInTimeMerge since writeReaderPool(true) above
                                // wrote all
                                // necessary files to disk and checkpointed them.
                                pointInTimeMerges = PreparePointInTimeMerge(toCommit, stopAddingMergedSegments.Get, MergeTrigger.COMMIT, (_) =>
                                {
                                });
                            }
                        }
                    }
                    catch (Exception t)
                    {
                        if (infoStream.IsEnabled("IW"))
                        {
                            infoStream.Message("IW", "hit exception during prepareCommit: " + t);
                        }

                        throw;
                    }
                    finally
                    {
                        if (Asserts.Enabled && !ThreadingUtils.HoldsLock(fullFlushLock))
                            throw new InvalidOperationException("Thread.HoldsLock(fullFlushLock)");
                        // Done: finish the full flush!
                        docWriter.FinishFullFlush(flushed);
                        DoAfterFlush();
                    }
                }
            }
            catch (Exception tragedy) when (tragedy.IsBad())
            {
                TragicEvent(tragedy, "prepareCommit");
                throw;
            }
            finally
            {
                MaybeCloseOnTragicEvent();
            }

            if (pointInTimeMerges != null && pointInTimeMerges.merges.Count != 0)
            {
                if (infoStream.IsEnabled("IW"))
                {
                    infoStream.Message("IW", "now run merges during commit: " + pointInTimeMerges);
                }

                eventListener.BeginMergeOnFullFlush(pointInTimeMerges);
                mergeScheduler.Merge(mergeSource, MergeTrigger.COMMIT);
                pointInTimeMerges.Await(maxCommitMergeWaitMillis, TimeUnit.MILLISECONDS);
                if (infoStream.IsEnabled("IW"))
                {
                    infoStream.Message("IW", "done waiting for merges during commit");
                }

                eventListener.EndMergeOnFullFlush(pointInTimeMerges);
                lock (this)
                {
                    // we need to call this under lock since mergeFinished above is also called under the IW
                    // lock
                    stopAddingMergedSegments.Set(true);
                }
            }

            // do this after handling any pointInTimeMerges since the files will have changed if any
            // merges
            // did complete
            filesToCommit = toCommit.Files(false);
            try
            {
                if (anyChanges)
                {
                    maybeMerge.Set(true);
                }

                StartCommit(toCommit);
                if (pendingCommit == null)
                {
                    return -1;
                }
                else
                {
                    return seqNo;
                }
            }
            catch (Exception t)
            {
                lock (this)
                {
                    if (filesToCommit != null)
                    {
                        try
                        {
                            deleter.DecRef(filesToCommit);
                        }
                        catch (Exception t1)
                        {
                            t.AddSuppressed(t1);
                        }
                        finally
                        {
                            filesToCommit = null;
                        }
                    }
                }

                throw;
            }
        }
    }

    /// <summary>
    /// This optimization allows a commit/getReader to wait for merges on smallish segments to reduce
    /// the eventual number of tiny segments in the commit point / NRT Reader. We wrap a <c>OneMerge</c> to update the <c>mergingSegmentInfos</c> once the merge has finished. We replace the
    /// source segments in the SIS that we are going to commit / open the reader on with the freshly
    /// merged segment, but ignore all deletions and updates that are made to documents in the merged
    /// segment while it was merging. The updates that are made do not belong to the point-in-time
    /// commit point / NRT READER and should therefore not be included. See the clone call in <c>onMergeComplete</c> below. We also ensure that we pull the merge readers while holding <c>IndexWriter</c>'s lock. Otherwise we could see concurrent deletions/updates applied that do not
    /// belong to the segment.
    /// </summary>
    private MergePolicy.MergeSpecification PreparePointInTimeMerge(SegmentInfos mergingSegmentInfos, Func<bool> stopCollectingMergeResults, MergeTrigger trigger, IOConsumer<SegmentCommitInfo> mergeFinished)
    {
        if (Asserts.Enabled && !ThreadingUtils.HoldsLock(this))
            throw new InvalidOperationException("Thread.HoldsLock(this)");
        if (Asserts.Enabled && !(trigger == MergeTrigger.GET_READER || trigger == MergeTrigger.COMMIT))
            throw new InvalidOperationException("illegal trigger: " + trigger);
        MergePolicy.MergeSpecification pointInTimeMerges = UpdatePendingMerges(new OneMergeWrappingMergePolicy(config.GetMergePolicy(), (toWrap) => new AnonymousFilterOneMerge(toWrap, this, stopCollectingMergeResults, trigger, mergingSegmentInfos, mergeFinished)), trigger, UNBOUNDED_MAX_MERGE_SEGMENTS);
        if (pointInTimeMerges != null)
        {
            bool closeReaders = true;
            try
            {
                foreach (MergePolicy.OneMerge merge in pointInTimeMerges.merges)
                {
                    IOContext context = IOContext.Merge(merge.GetStoreMergeInfo());
                    merge.InitMergeReaders((sci) =>
                    {
                        ReadersAndUpdates rld = GetPooledInstance(sci, true);
                        return rld.GetReaderForMerge(context, (mr) => deleter.IncRef(mr.reader.GetSegmentInfo().Files()));
                    });
                }

                closeReaders = false;
            }
            finally
            {
                if (closeReaders)
                {
                    IOUtils.ApplyToAll((IEnumerable<OneMerge>)pointInTimeMerges.merges, (IOConsumer<OneMerge>)((merge) =>
                    {
                        // that merge is broken we need to clean up after it - it's fine we still have the
                        // IW lock to do this
                        bool removed = pendingMerges.Remove(merge);
                        if (Asserts.Enabled && !removed)
                            throw new InvalidOperationException("merge should be pending but isn't: " + merge.SegString());
                        try
                        {
                            AbortOneMerge(merge);
                        }
                        finally
                        {
                            MergeFinish(merge);
                        }
                    }));
                }
            }
        }

        return pointInTimeMerges;
    }

    private sealed class AnonymousFilterOneMerge : MergePolicy.FilterOneMerge
    {
        // The outputs that survived, in index order.
        internal IList<SegmentCommitInfo> origInfos = ListUtils.Of<SegmentCommitInfo>();
        internal readonly AtomicBoolean onlyOnce = new AtomicBoolean(false);
        public override void MergeFinished(bool committed, bool segmentDropped)
        {
            if (Asserts.Enabled && !ThreadingUtils.HoldsLock(this.pclass))
                throw new InvalidOperationException("Thread.HoldsLock(this)");
            // includedInCommit will be set (above, by our caller) to false if the
            // allowed max wall clock
            // time (IWC.getMaxCommitMergeWaitMillis()) has elapsed, which means we did
            // not make the timeout
            // and will not commit our merge to the to-be-committed SegmentInfos
            if (segmentDropped == false && committed && stopCollectingMergeResults() == false && EveryOutputKept())
            {
                // make sure onMergeComplete really was called:
                if (Asserts.Enabled && !(origInfos.IsEmpty() == false))
                    throw new InvalidOperationException("origInfos.IsEmpty()==false");
                if (this.pclass.infoStream.IsEnabled("IW"))
                {
                    this.pclass.infoStream.Message("IW", "now apply merge during commit: " + toWrap.SegString());
                }

                if (trigger == MergeTrigger.COMMIT)
                {
                    // if we do this in a getReader call here this is obsolete since we
                    // already hold a reader that has
                    // incRef'd these files
                    foreach (SegmentCommitInfo @out in origInfos)
                    {
                        this.pclass.deleter.IncRef(@out.Files());
                    }
                }

                HashSet<string> mergedSegmentNames = new HashSet<string>();
                foreach (SegmentCommitInfo sci in segments)
                {
                    mergedSegmentNames.Add(sci.info.name);
                }

                IList<SegmentCommitInfo> toCommitMergedAwaySegments = new List<SegmentCommitInfo>();
                foreach (SegmentCommitInfo sci in mergingSegmentInfos)
                {
                    if (mergedSegmentNames.Contains(sci.info.name))
                    {
                        toCommitMergedAwaySegments.Add(sci);
                        if (trigger == MergeTrigger.COMMIT)
                        {
                            this.pclass.// if we do this in a getReader call here this is obsolete since we
                            // already hold a reader that has
                            // incRef'd these files and will decRef them when it's closed
                            deleter.DecRef(sci.Files());
                        }
                    }
                }

                // Construct a OneMerge that applies to toCommit
                MergePolicy.OneMerge applicableMerge = new MergePolicy.OneMerge(toCommitMergedAwaySegments);
                foreach (SegmentCommitInfo @out in origInfos)
                {
                    long segmentCounter = LongUtils.ToInt64(@out.info.name.Substring(1), Character.MaxRadix);
                    mergingSegmentInfos.counter = Math.Max(mergingSegmentInfos.counter, segmentCounter + 1);
                }

                mergingSegmentInfos.ApplyMergeChanges(applicableMerge, origInfos);
            }
            else
            {
                if (this.pclass.infoStream.IsEnabled("IW"))
                {
                    this.pclass.infoStream.Message("IW", "skip apply merge during commit: " + toWrap.SegString());
                }
            }

            toWrap.MergeFinished(committed, segmentDropped);
            base.MergeFinished(committed, segmentDropped);
        }

        /// <summary>
        /// Whether the index kept every output holding documents. Deletes arriving
        /// during the merge can drop one, and its documents are still live in this
        /// point in time, so the inputs stay instead.
        /// </summary>
        private bool EveryOutputKept()
        {
            if (Asserts.Enabled && !ThreadingUtils.HoldsLock(this.pclass))
                throw new InvalidOperationException("Thread.HoldsLock(this)");
            foreach (SegmentCommitInfo @out in GetMergeInfos())
            {
                if (@out.info.MaxDoc() > 0 && this.pclass.segmentInfos.Contains(@out) == false)
                {
                    return false;
                }
            }

            return true;
        }

        internal override void OnMergeComplete()
        {
            if (Asserts.Enabled && !ThreadingUtils.HoldsLock(this.pclass))
                throw new InvalidOperationException("Thread.HoldsLock(this)");
            if (stopCollectingMergeResults() == false && IsAborted() == false)
            {
                IList<SegmentCommitInfo> survivors = new List<SegmentCommitInfo>(GetOutputCount());
                foreach (SegmentCommitInfo @out in GetMergeInfos())
                {
                    // never do this if the output is dropped / empty
                    if (@out.info.MaxDoc() == 0)
                    {
                        continue;
                    }

                    mergeFinished(@out);
                    // clone the target info to make sure we have the original info without
                    // the updated del and update gens
                    survivors.Add(@out.Clone());
                }

                origInfos = ListUtils.CopyOf(survivors);
            }

            toWrap.OnMergeComplete();
            base.OnMergeComplete();
        }

        internal override void InitMergeReaders(IOFunction<SegmentCommitInfo, MergePolicy.MergeReader> readerFactory)
        {
            if (onlyOnce.CompareAndSet(false, true))
            {
                // we do this only once below to pull readers as point in time readers
                // with respect to the commit point
                // we try to update
                base.InitMergeReaders(readerFactory);
            }
        }

        public override void SetMergeInfo(SegmentCommitInfo info)
        {
            base.SetMergeInfo(info);
            toWrap.SetMergeInfo(info);
        }

        public override void SetMergeInfo(int output, SegmentCommitInfo info)
        {
            base.SetMergeInfo(output, info);
            toWrap.SetMergeInfo(output, info);
        }

        private readonly OneMerge toWrap;
        private readonly IndexWriter pclass;
        private readonly Func<bool> stopCollectingMergeResults;
        private readonly MergeTrigger trigger;
        private readonly SegmentInfos mergingSegmentInfos;
        private readonly IOConsumer<SegmentCommitInfo> mergeFinished;
        public AnonymousFilterOneMerge(OneMerge toWrap, IndexWriter pclass, Func<bool> stopCollectingMergeResults, MergeTrigger trigger, SegmentInfos mergingSegmentInfos, IOConsumer<SegmentCommitInfo> mergeFinished) : base(toWrap)
        {
            this.toWrap = toWrap;
            this.pclass = pclass;
            this.stopCollectingMergeResults = stopCollectingMergeResults;
            this.trigger = trigger;
            this.mergingSegmentInfos = mergingSegmentInfos;
            this.mergeFinished = mergeFinished;
        }
    }

    /// <summary>
    /// Ensures that all changes in the reader-pool are written to disk.
    /// </summary>
    /// <param name="writeDeletes">if <c>true</c> if deletes should be written to disk too.</param>
    private void WriteReaderPool(bool writeDeletes)
    {
        if (Asserts.Enabled && !ThreadingUtils.HoldsLock(this))
            throw new InvalidOperationException("Thread.HoldsLock(this)");
        if (writeDeletes)
        {
            if (readerPool.Commit(segmentInfos))
            {
                CheckpointNoSIS();
            }
        }
        else
        {
            // only write the docValues
            if (readerPool.WriteAllDocValuesUpdates())
            {
                Checkpoint();
            }
        }

        // now do some best effort to check if a segment is fully deleted
        // don't modify segmentInfos in-place
        IList<SegmentCommitInfo> toDrop = new List<SegmentCommitInfo>();
        foreach (SegmentCommitInfo info in segmentInfos)
        {
            ReadersAndUpdates readersAndUpdates = readerPool.Get(info, false);
            if (readersAndUpdates != null)
            {
                if (IsFullyDeleted(readersAndUpdates))
                {
                    toDrop.Add(info);
                }
            }
        }

        foreach (SegmentCommitInfo info in toDrop)
        {
            DropDeletedSegment(info);
        }

        if (toDrop.IsEmpty() == false)
        {
            Checkpoint();
        }
    }

    /// <summary>
    /// <para>
    /// Sets the iterator to provide the commit user data map at commit time. Calling this method is
    /// considered a committable change and will be <see cref="Commit()">committed</see> even if there are no
    /// other changes this writer. Note that you must call this method before <see cref="PrepareCommit()"/>.
    /// Otherwise it won't be included in the follow-on <see cref="Commit()"/>.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> the iterator is late-binding: it is only visited once all documents for the
    /// commit have been written to their segments, before the next segments_N file is written
    /// </para>
    /// </summary>
    public void SetLiveCommitData(IEnumerable<KeyValuePair<string, string>> commitUserData)
    {
        lock (this)
        {
            SetLiveCommitData(commitUserData, true);
        }
    }

    /// <summary>
    /// Sets the commit user data iterator, controlling whether to advance the <see cref="SegmentInfos.GetVersion"/>.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    /// <seealso cref="SetLiveCommitData(IEnumerable{KeyValuePair{string, string}})"/>
    public void SetLiveCommitData(IEnumerable<KeyValuePair<string, string>> commitUserData, bool doIncrementVersion)
    {
        lock (this)
        {
            this.commitUserData = commitUserData;
            if (doIncrementVersion)
            {
                segmentInfos.Changed();
            }

            changeCount.IncrementAndGet();
        }
    }

    /// <summary>
    /// Returns the commit user data iterable previously set with <see cref="SetLiveCommitData(IEnumerable{KeyValuePair{string, string}})"/>,
    /// or null if nothing has been set yet.
    /// </summary>
    public IEnumerable<KeyValuePair<string, string>> GetLiveCommitData()
    {
        lock (this)
        {
            return commitUserData;
        }
    }

    // Used only by commit and prepareCommit, below; lock
    // order is commitLock -> IW
    private readonly object commitLock = new object();
    /// <summary>
    /// <para>
    /// Commits all pending changes (added and deleted documents, segment merges, added indexes, etc.)
    /// to the index, and syncs all referenced index files, such that a reader will see the changes and
    /// the index updates will survive an OS or machine crash or power loss. Note that this does not
    /// wait for any running background merges to finish. This may be a costly operation, so you should
    /// test the cost in your application and do it only when really necessary.
    /// </para>
    /// <para>
    /// Note that this operation calls <c>Directory.Sync</c> on the index files. That call should
    /// not return until the file contents and metadata are on stable storage. For FSDirectory, this
    /// calls the OS's fsync. But, beware: some hardware devices may in fact cache writes even during
    /// fsync, and return before the bits are actually on stable storage, to give the appearance of
    /// faster performance. If you have such a device, and it does not have a battery backup (for
    /// example) then on power loss it may still lose data. Lucene cannot guarantee consistency on such
    /// devices.
    /// </para>
    /// <para>
    /// If nothing was committed, because there were no pending changes, this returns -1. Otherwise,
    /// it returns the sequence number such that all indexing operations prior to this sequence will be
    /// included in the commit point, and all other operations will not.
    /// </para>
    /// </summary>
    /// <returns>The sequence number of the last operation in the commit.
    ///     All sequence numbers &lt;= this value will be reflected in the commit, and all others will
    ///     not.</returns>
    /// <seealso cref="PrepareCommit"/>
    public long Commit()
    {
        EnsureOpen();
        return CommitInternal(config.GetMergePolicy());
    }

    /// <summary>
    /// Returns true if there may be changes that have not been committed. There are cases where this
    /// may return true when there are no actual "real" changes to the index, for example if you've
    /// deleted by Term or Query but that Term or Query does not match any documents. Also, if a merge
    /// kicked off as a result of flushing a new segment during <see cref="Commit"/>, or a concurrent merge
    /// finished, this method may return true right after you had just called <see cref="Commit"/>.
    /// </summary>
    public bool HasUncommittedChanges()
    {
        return changeCount.Get() != Interlocked.Read(ref lastCommitChangeCount) || HasChangesInRam();
    }

    /// <summary>
    /// Returns true if there are any changes or deletes that are not flushed or applied.
    /// </summary>
    internal virtual bool HasChangesInRam()
    {
        return docWriter.AnyChanges() || bufferedUpdatesStream.Any();
    }

    private long CommitInternal(MergePolicy mergePolicy)
    {
        if (infoStream.IsEnabled("IW"))
        {
            infoStream.Message("IW", "commit: start");
        }

        long seqNo;
        lock (commitLock)
        {
            EnsureOpen(false);
            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "commit: enter lock");
            }

            if (pendingCommit == null)
            {
                if (infoStream.IsEnabled("IW"))
                {
                    infoStream.Message("IW", "commit: now prepare");
                }

                seqNo = PrepareCommitInternal();
            }
            else
            {
                if (infoStream.IsEnabled("IW"))
                {
                    infoStream.Message("IW", "commit: already prepared");
                }

                seqNo = Interlocked.Read(ref pendingSeqNo);
            }

            FinishCommit();
        }

        // we must do this outside of the commitLock else we can deadlock:
        if (maybeMerge.GetAndSet(false))
        {
            MaybeMerge(mergePolicy, MergeTrigger.FULL_FLUSH, UNBOUNDED_MAX_MERGE_SEGMENTS);
        }

        return seqNo;
    }

    private void FinishCommit()
    {
        bool commitCompleted = false;
        string committedSegmentsFileName = null;
        try
        {
            lock (this)
            {
                EnsureOpen(false);
                if (tragedy.Get() != null)
                {
                    throw new InvalidOperationException("this writer hit an unrecoverable error; cannot complete commit", tragedy.Get());
                }

                if (pendingCommit != null)
                {
                    ICollection<string> commitFiles = this.filesToCommit;
                    try
                    {
                        IDisposable finalizer = WrapperUtils.Create(() => deleter.DecRef(commitFiles));
                        try
                        {
                            if (infoStream.IsEnabled("IW"))
                            {
                                infoStream.Message("IW", "commit: pendingCommit != null");
                            }

                            committedSegmentsFileName = pendingCommit.FinishCommit(directory);
                            // we committed, if anything goes wrong after this, we are screwed and it's a tragedy:
                            commitCompleted = true;
                            if (infoStream.IsEnabled("IW"))
                            {
                                infoStream.Message("IW", "commit: done writing segments file \"" + committedSegmentsFileName + "\"");
                            }

                            // NOTE: don't use this.checkpoint() here, because
                            // we do not want to increment changeCount:
                            deleter.Checkpoint(pendingCommit, true);
                            // Carry over generation to our master SegmentInfos:
                            segmentInfos.UpdateGeneration(pendingCommit);
                            Interlocked.Exchange(ref lastCommitChangeCount, Interlocked.Read(ref pendingCommitChangeCount));
                            rollbackSegments = pendingCommit.CreateBackupSegmentInfos();
                        }
                        catch (Exception t)
                        {
                            IOUtils.CloseWhileSuppressingExceptions(t, finalizer);
                            throw;
                        }

                        finalizer.Dispose();
                    }
                    finally
                    {
                        this.NotifyAll();
                        pendingCommit = null;
                        this.filesToCommit = null;
                    }
                }
                else
                {
                    if (Asserts.Enabled && !(filesToCommit == null))
                        throw new InvalidOperationException("filesToCommit==null");
                    if (infoStream.IsEnabled("IW"))
                    {
                        infoStream.Message("IW", "commit: pendingCommit == null; skip");
                    }
                }
            }
        }
        catch (Exception t)
        {
            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "hit exception during finishCommit: " + t.GetMessage());
            }

            if (commitCompleted)
            {
                TragicEvent(t, "finishCommit");
            }

            throw;
        }

        if (infoStream.IsEnabled("IW"))
        {
            infoStream.Message("IW", String.Format(Locale.ROOT, "commit: took {0:f1} msec", (JavaSystem.NanoTime() - startCommitTime) / (double)TimeUnit.MILLISECONDS.ToNanos(1)));
            infoStream.Message("IW", "commit: done");
        }
    }

    // Ensures only one flush() is actually flushing segments
    // at a time:
    private readonly object fullFlushLock = new object();
    /// <summary>
    /// Moves all in-memory segments to the <see cref="Directory"/>, but does not commit (fsync) them (call
    /// <see cref="Commit"/> for that).
    /// </summary>
    public void Flush()
    {
        Flush(true, true);
    }

    /// <summary>
    /// Flush all in-memory buffered updates (adds and deletes) to the Directory.
    /// </summary>
    /// <param name = "triggerMerge">if true, we may merge segments (if deletes or docs were flushed) if
    ///     necessary</param>
    /// <param name = "applyAllDeletes">whether pending deletes should also</param>
    internal void Flush(bool triggerMerge, bool applyAllDeletes)
    {
        // NOTE: this method cannot be sync'd because
        // maybeMerge() in turn calls mergeScheduler.merge which
        // in turn can take a long time to run and we don't want
        // to hold the lock for that.  In the case of
        // ConcurrentMergeScheduler this can lead to deadlock
        // when it stalls due to too many running merges.
        // We can be called during close, when closing==true, so we must pass false to ensureOpen:
        EnsureOpen(false);
        if (DoFlush(applyAllDeletes) && triggerMerge)
        {
            MaybeMerge(config.GetMergePolicy(), MergeTrigger.FULL_FLUSH, UNBOUNDED_MAX_MERGE_SEGMENTS);
        }
    }

    /// <summary>
    /// Returns true a segment was flushed or deletes were applied.
    /// </summary>
    private bool DoFlush(bool applyAllDeletes)
    {
        if (tragedy.Get() != null)
        {
            throw new InvalidOperationException("this writer hit an unrecoverable error; cannot flush", tragedy.Get());
        }

        DoBeforeFlush();
        TestPoint("startDoFlush");
        try
        {
            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "  start flush: applyAllDeletes=" + applyAllDeletes);
                infoStream.Message("IW", "  index before flush " + SegString());
            }

            bool anyChanges;
            lock (fullFlushLock)
            {
                bool flushSuccess = false;
                try
                {
                    anyChanges = docWriter.FlushAllThreads() < 0;
                    if (!anyChanges)
                    {
                        // flushCount is incremented in flushAllThreads
                        flushCount.IncrementAndGet();
                    }

                    PublishFlushedSegments(true);
                    flushSuccess = true;
                }
                finally
                {
                    if (Asserts.Enabled && !ThreadingUtils.HoldsLock(fullFlushLock))
                        throw new InvalidOperationException("Thread.HoldsLock(fullFlushLock)");
                    docWriter.FinishFullFlush(flushSuccess);
                    ProcessEvents(false);
                }
            }

            if (applyAllDeletes)
            {
                ApplyAllDeletesAndUpdates();
            }

            anyChanges |= maybeMerge.GetAndSet(false);
            lock (this)
            {
                WriteReaderPool(applyAllDeletes);
                DoAfterFlush();
                return anyChanges;
            }
        }
        catch (Exception t)
        {
            if (t.IsBad())
            {
                OnTragicEvent(t, "doFlush");
            }

            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "hit exception during flush: " + t);
            }

            MaybeCloseOnTragicEvent();
            throw;
        }
    }

    private void ApplyAllDeletesAndUpdates()
    {
        if (Asserts.Enabled && !(ThreadingUtils.HoldsLock(this) == false))
            throw new InvalidOperationException("Thread.HoldsLock(this)==false");
        flushDeletesCount.IncrementAndGet();
        if (infoStream.IsEnabled("IW"))
        {
            infoStream.Message("IW", "now apply all deletes for all segments buffered updates bytesUsed=" + bufferedUpdatesStream.RamBytesUsed() + " reader pool bytesUsed=" + readerPool.RamBytesUsed());
        }

        bufferedUpdatesStream.WaitApplyAll(this);
    }

    // for testing only
    internal virtual DocumentsWriter GetDocsWriter()
    {
        return docWriter;
    }

    /// <summary>
    /// Expert: Return the number of documents currently buffered in RAM.
    /// </summary>
    public int NumRamDocs()
    {
        lock (this)
        {
            EnsureOpen();
            return docWriter.GetNumDocs();
        }
    }

    private void EnsureValidMerge(MergePolicy.OneMerge merge)
    {
        lock (this)
        {
            foreach (SegmentCommitInfo info in merge.segments)
            {
                if (!segmentInfos.Contains(info))
                {
                    throw new MergePolicy.MergeException("MergePolicy selected a segment (" + info.info.name + ") that is not in the current index " + SegString());
                }
            }
        }
    }

    /// <summary>
    /// <para>
    /// Carry deletes and doc-values updates that arrived while merging into <c>target</c>.
    /// </para>
    /// <para>
    /// This is tricky because, although merging clears all deletes and compacts the updates, new
    /// deletes and updates may have been flushed to the source segments since the merge started. They
    /// are carried over onto the merged segment here, incrementing its delete and doc-values
    /// generations; if nothing was flushed, no new file is written.
    /// </para>
    /// <para>
    /// For a partitioned merge this is called once per output with that output's doc maps.
    /// Documents belonging to another output map to <c>-1</c>, and <see cref="CarryOverHardDeletes"/>
    /// already skips those, so each concurrently-arriving delete lands on exactly the one output that
    /// owns the document.
    /// </para>
    /// </summary>
    private ReadersAndUpdates CommitMergedDeletesAndUpdates(MergePolicy.OneMerge merge, SegmentCommitInfo target, MergeState.DocMap[] docMaps)
    {
        lock (this)
        {
            mergeFinishedGen.IncrementAndGet();
            TestPoint("startCommitMergeDeletes");
            IList<SegmentCommitInfo> sourceSegments = merge.segments;
            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "commitMergeDeletes " + SegString(merge.segments));
            }

            // Carefully merge deletes that occurred after we
            // started merging:
            long minGen = long.MaxValue;
            // Lazy init (only when we find a delete or update to carry over):
            ReadersAndUpdates mergedDeletesAndUpdates = GetPooledInstance(target, true);
            int numDeletesBefore = mergedDeletesAndUpdates.GetDelCount();
            // field -> delGen -> dv field updates
            if (Asserts.Enabled && !(sourceSegments.Count == docMaps.Length))
                throw new InvalidOperationException("sourceSegments.Count==docMaps.length");
            for (int i = 0; i < sourceSegments.Count; i++)
            {
                SegmentCommitInfo info = sourceSegments[i];
                minGen = Math.Min(info.GetBufferedDeletesGen(), minGen);
                int maxDoc = info.info.MaxDoc();
                ReadersAndUpdates rld = GetPooledInstance(info, false);
                // We hold a ref, from when we opened the readers during mergeInit, so it better still be in
                // the pool:
                if (Asserts.Enabled && !(rld != null))
                    throw new InvalidOperationException("seg=" + info.info.name);
                MergeState.DocMap segDocMap = docMaps[i];
                CarryOverHardDeletes(mergedDeletesAndUpdates, maxDoc, merge.GetMergeReader()[i].hardLiveDocs, rld.GetHardLiveDocs(), segDocMap);
            }

            // Carry over the doc-values updates that resolved while merging, remapping to the merged
            // docIDs.
            // Updates still resolving concurrently are skipped; they re-resolve against the merged segment
            // once they complete.
            Dictionary<string, LongObjectHashMap<DocValuesFieldUpdates>> mappedDVUpdates = BuildMappedDVUpdatesFromDisk(merge, target, docMaps, minGen);

            bool anyDVUpdates = false;
            if (mappedDVUpdates.IsEmpty() == false)
            {
                // Persist the merged DV updates onto the RAU for the merged segment (already finished):
                foreach (LongObjectHashMap<DocValuesFieldUpdates> d in mappedDVUpdates.Values())
                {
                    foreach (ObjectCursor<DocValuesFieldUpdates> updates in d.Values())
                    {
                        mergedDeletesAndUpdates.AddDVUpdate(updates.value);
                        anyDVUpdates = true;
                    }
                }
            }

            if (infoStream.IsEnabled("IW"))
            {
                string msg = mergedDeletesAndUpdates.GetDelCount() - numDeletesBefore + " new deletes";
                if (anyDVUpdates)
                {
                    msg += " and " + mergedDeletesAndUpdates.GetNumDVUpdates() + " new field updates";
                    msg += " (" + mergedDeletesAndUpdates.ramBytesUsed.Get() + ") bytes";
                }

                msg += " since merge started";
                infoStream.Message("IW", msg);
            }

            target.SetBufferedDeletesGen(minGen);
            return mergedDeletesAndUpdates;
        }
    }

    /// <summary>
    /// <para>
    /// Builds the doc-values-update merge carry-over from the source segments' on-disk state plus
    /// their residual (resolved but not-yet-written) pending updates, remapping to merged docIDs.
    /// Returns <c>field -&gt; delGen -&gt; updates</c> for the merged <see cref="ReadersAndUpdates"/> to apply.
    /// </para>
    /// <para>
    /// Per source segment and updated field, the written changes are read back from disk
    /// (current-vs-baseline diff) and collapsed into one packet, while the residual updates keep their
    /// real delGens. Flushing advances <c>completedDelGen</c> as a prefix, so every residual delGen
    /// is greater than any written one; the collapsed packet therefore uses <c>minResidualDelGen - 1</c> (or <c>completedDelGen</c> when there is no residual), a gen below all residual and
    /// still-running ones so newest-wins ordering holds on the merged segment.
    /// </para>
    /// </summary>
    private Dictionary<string, LongObjectHashMap<DocValuesFieldUpdates>> BuildMappedDVUpdatesFromDisk(MergePolicy.OneMerge merge, SegmentCommitInfo target, MergeState.DocMap[] docMaps, long minGen)
    {
        // The output being committed rather than merge.info, which a partitioned merge leaves null:
        // it has one info per output.
        int mergedMaxDoc = target.info.MaxDoc();
        Dictionary<string, LongObjectHashMap<DocValuesFieldUpdates>> mapped = new Dictionary<string, LongObjectHashMap<DocValuesFieldUpdates>>();
        for (int i = 0; i < merge.segments.Count; i++)
        {
            SegmentCommitInfo info = merge.segments[i];
            ReadersAndUpdates rld = GetPooledInstance(info, false);
            MergeState.DocMap segDocMap = docMaps[i];
            CodecReader baseline = merge.GetMergeReader()[i].codecReader;
            SegmentReader current = rld.GetReader(IOContext.DEFAULT);
            try
            {
                // Residual finished-but-unflushed updates for this segment, per field, skipping any packet
                // still globally running (those re-resolve against the merged segment).
                Dictionary<string, IList<DocValuesFieldUpdates>> residualByField = new Dictionary<string, IList<DocValuesFieldUpdates>>();
                foreach (KeyValuePair<string, IList<DocValuesFieldUpdates>> e in rld.GetPendingDVUpdatesSnapshot().EntrySet())
                {
                    IList<DocValuesFieldUpdates> keep = new List<DocValuesFieldUpdates>();
                    foreach (DocValuesFieldUpdates u in e.Value)
                    {
                        if (bufferedUpdatesStream.StillRunning(u.delGen) == false)
                        {
                            keep.Add(u);
                        }
                    }

                    if (keep.IsEmpty() == false)
                    {
                        residualByField.Put(e.Key, keep);
                    }
                }
                // Updated fields = those whose on-disk DV generation advanced vs the merge-reader baseline
                // (gen advances for both classic and overlay writes), plus any field with residual updates.
                HashSet<string> updatedFields = new HashSet<string>(residualByField.KeySet());
                FieldInfos baseFieldInfos = baseline.GetFieldInfos();
                foreach (FieldInfo fi in current.GetFieldInfos())
                {
                    DocValuesType t = fi.GetDocValuesType();
                    if (t != DocValuesType.NUMERIC && t != DocValuesType.BINARY && t != DocValuesType.SORTED_NUMERIC)
                    {
                        continue;
                    }

                    FieldInfo baseFi = baseFieldInfos.FieldInfo(fi.name);
                    if (baseFi == null || baseFi.GetDocValuesGen() != fi.GetDocValuesGen())
                    {
                        updatedFields.Add(fi.name);
                    }
                }

                foreach (string field in updatedFields)
                {
                    IList<DocValuesFieldUpdates> residual = residualByField.GetOrDefault(field, ListUtils.Of<DocValuesFieldUpdates>());
                    long minResidual = long.MaxValue;
                    foreach (DocValuesFieldUpdates u in residual)
                    {
                        minResidual = Math.Min(minResidual, u.delGen);
                    }
                    // The carried-over on-disk value already folds in every update applied before the
                    // merge, so its delGen must order below both the smallest still-buffered update and the
                    // last completed one. Otherwise an older update could overwrite it (and a tie trips
                    // assertNoDupGen). Clamp to the lower of the two.

                    long diskDelGen = minResidual != long.MaxValue ? Math.Min(minResidual - 1, bufferedUpdatesStream.GetCompletedDelGen()) : bufferedUpdatesStream.GetCompletedDelGen();
                    LongObjectHashMap<DocValuesFieldUpdates> byGen = mapped.ComputeIfAbsent(field, _ => new LongObjectHashMap<DocValuesFieldUpdates>());

                    // (A) flushed changes since baseline, collapsed at diskDelGen. Only when the field has
                    // on-disk doc values; a field whose only updates are still pending is absent from the
                    // reader (e.g. a soft-deletes field on its first, not-yet-written update).
                    FieldInfo fi = current.GetFieldInfos().FieldInfo(field);
                    if (fi != null)
                    {
                        AddDiskDiffToPacket(fi, baseline, current, segDocMap, diskDelGen, mergedMaxDoc, byGen);
                        if (Asserts.Enabled && !(byGen.ContainsKey(diskDelGen) == false || diskDelGen > minGen))
                            throw new InvalidOperationException("diskDelGen " + diskDelGen + " <= minGen " + minGen);
                    }

                    // (B) residual updates at their real delGens, typed from the packet itself since the
                    // field
                    // need not exist on disk yet.
                    foreach (DocValuesFieldUpdates u in residual)
                    {
                        DocValuesFieldUpdates.Iterator it = u.GetEnumerator();
                        int doc;
                        while ((doc = it.NextDoc()) != NO_MORE_DOCS)
                        {
                            int md = segDocMap(doc);
                            if (md == -1)
                            {
                                continue;
                            }

                            DocValuesFieldUpdates p = byGen.Get(u.delGen);
                            if (p == null)
                            {
                                p = u.type == DocValuesType.BINARY ? new BinaryDocValuesFieldUpdates(u.delGen, u.field, mergedMaxDoc) : new NumericDocValuesFieldUpdates(u.delGen, u.field, u.type, mergedMaxDoc);
                                byGen.Put(u.delGen, p);
                            }

                            if (it.HasValue())
                            {
                                p.Add(md, it);
                            }
                            else
                            {
                                p.Reset(md);
                            }
                        }
                    }
                }
            }
            finally
            {
                current.DecRef();
            }
        }

        foreach (LongObjectHashMap<DocValuesFieldUpdates> byGen in mapped.Values())
        {
            foreach (ObjectCursor<DocValuesFieldUpdates> c in byGen.Values())
            {
                c.value.Finish();
            }
        }

        return mapped;
    }

    private static DocValuesFieldUpdates GetOrCreatePacket(LongObjectHashMap<DocValuesFieldUpdates> byGen, long delGen, FieldInfo fi, int mergedMaxDoc)
    {
        DocValuesFieldUpdates p = byGen.Get(delGen);
        if (p == null)
        {
            p = fi.GetDocValuesType() == DocValuesType.BINARY ? new BinaryDocValuesFieldUpdates(delGen, fi.name, mergedMaxDoc) : new NumericDocValuesFieldUpdates(delGen, fi.name, fi.GetDocValuesType(), mergedMaxDoc);
            byGen.Put(delGen, p);
        }

        return p;
    }

    /// <summary>
    /// Emits, into a single <c>diskDelGen</c> packet, each merged doc of <c>fi</c> whose current
    /// on-disk value differs from the merge-reader baseline (i.e. an update flushed during the merge),
    /// remapping source docIDs to merged docIDs.
    /// </summary>
    private static void AddDiskDiffToPacket(FieldInfo fi, CodecReader baseline, CodecReader current, MergeState.DocMap segDocMap, long diskDelGen, int mergedMaxDoc, LongObjectHashMap<DocValuesFieldUpdates> byGen)
    {
        switch (fi.GetDocValuesType())
        {
            case DocValuesType.NUMERIC:
                AddNumericDiskDiffToPacket(fi, baseline, current, segDocMap, diskDelGen, mergedMaxDoc, byGen);
                break;
            case DocValuesType.BINARY:
                AddBinaryDiskDiffToPacket(fi, baseline, current, segDocMap, diskDelGen, mergedMaxDoc, byGen);
                break;
            case DocValuesType.SORTED_NUMERIC:
                AddSortedNumericDiskDiffToPacket(fi, baseline, current, segDocMap, diskDelGen, mergedMaxDoc, byGen);
                break;
            // $CASES-OMITTED$
            default:
                throw new InvalidOperationException("unexpected doc-values type for update carry-over: " + fi.GetDocValuesType());
        }
    }

    private static void AddNumericDiskDiffToPacket(FieldInfo fi, CodecReader baseline, CodecReader current, MergeState.DocMap segDocMap, long diskDelGen, int mergedMaxDoc, LongObjectHashMap<DocValuesFieldUpdates> byGen)
    {
        int maxDoc = current.MaxDoc();
        NumericDocValues cur = current.GetNumericDocValues(fi.name);
        NumericDocValues @base = baseline.GetNumericDocValues(fi.name);
        for (int doc = 0; doc < maxDoc; doc++)
        {
            int md = segDocMap(doc);
            if (md == -1)
            {
                continue;
            }

            bool hasCur = cur != null && cur.AdvanceExact(doc);
            bool hasBase = @base != null && @base.AdvanceExact(doc);
            long curVal = hasCur ? cur.LongValue() : 0;
            if (hasCur == hasBase && (hasCur == false || curVal == @base.LongValue()))
            {
                continue; // unchanged: both absent, or both present with an equal value
            }

            DocValuesFieldUpdates p = GetOrCreatePacket(byGen, diskDelGen, fi, mergedMaxDoc);
            if (hasCur == false)
            {
                p.Reset(md);
            }
            else
            {
                p.Add(md, curVal);
            }
        }
    }

    private static void AddBinaryDiskDiffToPacket(FieldInfo fi, CodecReader baseline, CodecReader current, MergeState.DocMap segDocMap, long diskDelGen, int mergedMaxDoc, LongObjectHashMap<DocValuesFieldUpdates> byGen)
    {
        int maxDoc = current.MaxDoc();
        BinaryDocValues cur = current.GetBinaryDocValues(fi.name);
        BinaryDocValues @base = baseline.GetBinaryDocValues(fi.name);
        for (int doc = 0; doc < maxDoc; doc++)
        {
            int md = segDocMap(doc);
            if (md == -1)
            {
                continue;
            }
            // cur and base are independent readers, so their live BytesRefs can be compared directly; a
            // changed value is deep-copied only when it is stored below.
            bool hasCur = cur != null && cur.AdvanceExact(doc);
            BytesRef curVal = hasCur ? cur.BinaryValue() : null;
            bool hasBase = @base != null && @base.AdvanceExact(doc);
            if (hasCur == hasBase && (hasCur == false || curVal.BytesEquals(@base.BinaryValue())))
            {
                continue; // unchanged: both absent, or both present with an equal value
            }

            DocValuesFieldUpdates p = GetOrCreatePacket(byGen, diskDelGen, fi, mergedMaxDoc);
            if (hasCur == false)
            {
                p.Reset(md);
            }
            else
            {
                p.Add(md, BytesRef.DeepCopyOf(curVal));
            }
        }
    }

    /// <summary>
    /// The sorted-numeric analog: a doc whose whole value set changed during the merge was updated,
    /// and an update always sets a single value (an unchanged multi-valued doc compares equal and is
    /// skipped), so a changed doc is emitted as either a single value or a reset.
    /// </summary>
    private static void AddSortedNumericDiskDiffToPacket(FieldInfo fi, CodecReader baseline, CodecReader current, MergeState.DocMap segDocMap, long diskDelGen, int mergedMaxDoc, LongObjectHashMap<DocValuesFieldUpdates> byGen)
    {
        int maxDoc = current.MaxDoc();
        SortedNumericDocValues cur = current.GetSortedNumericDocValues(fi.name);
        SortedNumericDocValues @base = baseline.GetSortedNumericDocValues(fi.name);
        for (int doc = 0; doc < maxDoc; doc++)
        {
            int md = segDocMap(doc);
            if (md == -1)
            {
                continue;
            }

            bool hasCur = cur != null && cur.AdvanceExact(doc);
            if (hasCur && cur.DocValueCount() > 1)
            {
                // Updates are always single-valued, so a still-multi-valued doc cannot have been updated.
                continue;
            }

            long curVal = hasCur ? cur.NextValue() : 0;
            bool hasBase = @base != null && @base.AdvanceExact(doc);
            if (hasCur == false && hasBase == false)
            {
                continue;
            }
            else if (hasCur && hasBase && @base.DocValueCount() == 1 && @base.NextValue() == curVal)
            {
                continue;
            }

            DocValuesFieldUpdates p = GetOrCreatePacket(byGen, diskDelGen, fi, mergedMaxDoc);
            if (hasCur == false)
            {
                p.Reset(md);
            }
            else
            {
                p.Add(md, curVal);
            }
        }
    }

    /// <summary>
    /// This method carries over hard-deleted documents that are applied to the source segment during a
    /// merge.
    /// </summary>
    private static void CarryOverHardDeletes(ReadersAndUpdates mergedReadersAndUpdates, int maxDoc, Bits prevHardLiveDocs, Bits currentHardLiveDocs, MergeState.DocMap segDocMap)
    {
        // if we mix soft and hard deletes we need to make sure that we only carry over deletes
        // that were not deleted before. Otherwise the segDocMap doesn't contain a mapping.
        // yet this is also required if any MergePolicy modifies the liveDocs since this is
        // what the segDocMap is built on.
        Func<int, bool> carryOverDelete = (docId) => segDocMap(docId) != -1 && currentHardLiveDocs[docId] == false;
        if (prevHardLiveDocs != null)
        {
            // If we had deletions on starting the merge we must
            // still have deletions now:
            if (Asserts.Enabled && !(currentHardLiveDocs != null))
                throw new InvalidOperationException("currentHardLiveDocs!=null");
            if (Asserts.Enabled && !(prevHardLiveDocs.Length() == maxDoc))
                throw new InvalidOperationException("prevHardLiveDocs.Length()==maxDoc");
            if (Asserts.Enabled && !(currentHardLiveDocs.Length() == maxDoc))
                throw new InvalidOperationException("currentHardLiveDocs.Length()==maxDoc");
            // There were deletes on this segment when the merge
            // started.  The merge has collapsed away those
            // deletes, but, if new deletes were flushed since
            // the merge started, we must now carefully keep any
            // newly flushed deletes but mapping them to the new
            // docIDs.
            // Since we copy-on-write, if any new deletes were
            // applied after merging has started, we can just
            // check if the before/after liveDocs have changed.
            // If so, we must carefully merge the liveDocs one
            // doc at a time:
            if (currentHardLiveDocs != prevHardLiveDocs)
            {
                // This means this segment received new deletes
                // since we started the merge, so we
                // must merge them:
                for (int j = 0; j < maxDoc; j++)
                {
                    if (prevHardLiveDocs[j] == false)
                    {
                        // if the document was deleted before, it better still be deleted!
                        if (Asserts.Enabled && !(currentHardLiveDocs[j] == false))
                            throw new InvalidOperationException("currentHardLiveDocs[j]==false");
                    }
                    else if (carryOverDelete(j))
                    {
                        // the document was deleted while we were merging:
                        mergedReadersAndUpdates.Delete(segDocMap(j));
                    }
                }
            }
        }
        else if (currentHardLiveDocs != null)
        {
            if (Asserts.Enabled && !(currentHardLiveDocs.Length() == maxDoc))
                throw new InvalidOperationException("currentHardLiveDocs.Length()==maxDoc");
            // This segment had no deletes before but now it
            // does:
            for (int j = 0; j < maxDoc; j++)
            {
                if (carryOverDelete(j))
                {
                    mergedReadersAndUpdates.Delete(segDocMap(j));
                }
            }
        }
    }

    private bool CommitMerge(MergePolicy.OneMerge merge, MergeState.DocMap[] docMaps)
    {
        lock (this)
        {
            return CommitMerge(merge, ListUtils.Of(merge.info), Collections.SingletonList(docMaps));
        }
    }

    /// <summary>
    /// Swaps a merge's inputs for its outputs: one segment for an ordinary merge, one per output for a
    /// partitioned one. An output that ends up holding no live document is dropped rather than
    /// inserted, which is why the two cases are the same code -- an ordinary merge is the case where
    /// either every output survives or the only one does not.
    /// </summary>
    /// <param name = "outputs">every segment this merge produced, in the order they should appear in the index</param>
    /// <param name = "docMapsPerOutput">each output's document maps, so a delete that arrived while merging is
    /// carried over to the one output that owns the document</param>
    private bool CommitMerge(MergePolicy.OneMerge merge, IList<SegmentCommitInfo> outputs, IList<MergeState.DocMap[]> docMapsPerOutput)
    {
        lock (this)
        {
            merge.OnMergeComplete();
            TestPoint("startCommitMerge");
            if (tragedy.Get() != null)
            {
                throw new InvalidOperationException("this writer hit an unrecoverable error; cannot complete merge", tragedy.Get());
            }

            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "commitMerge: " + SegString(merge.segments) + " index=" + SegString());
            }

            if (Asserts.Enabled && !merge.registerDone)
                throw new InvalidOperationException("merge.registerDone");
            // If merge was explicitly aborted, or, if rollback() or
            // rollbackTransaction() had been called since our merge
            // started (which results in an unqualified
            // deleter.refresh() call that will remove any index
            // file that current segments does not reference), we
            // abort this merge
            if (merge.IsAborted())
            {
                if (infoStream.IsEnabled("IW"))
                {
                    infoStream.Message("IW", "commitMerge: skip: it was aborted");
                }

                foreach (SegmentCommitInfo info in outputs)
                {
                    // In case we opened and pooled a reader for this
                    // segment, drop it now.  This ensures that we close
                    // the reader before trying to delete any of its
                    // files.  This is not a very big deal, since this
                    // reader will never be used by any NRT reader, and
                    // another thread is currently running close(false)
                    // so it will be dropped shortly anyway, but not
                    // doing this  makes  MockDirWrapper angry in
                    // TestNRTThreads (LUCENE-5434):
                    readerPool.Drop(info);
                    // Safe: these files must exist:
                    DeleteNewFiles(info.Files());
                }

                return false;
            }

            bool[] dropped = new bool[outputs.Count];
            IList<SegmentCommitInfo> survivors = new List<SegmentCommitInfo>(outputs.Count);
            int keptDocs = 0;
            for (int output = 0; output < outputs.Count; output++)
            {
                SegmentCommitInfo info = outputs[output];
                if (Asserts.Enabled && !(!segmentInfos.Contains(info)))
                    throw new InvalidOperationException("!segmentInfos.Contains(info)");
                ReadersAndUpdates mergedUpdates = info.info.MaxDoc() == 0 ? null : CommitMergedDeletesAndUpdates(merge, info, docMapsPerOutput[output]);
                bool allDeleted = merge.segments.Count == 0 || info.info.MaxDoc() == 0 || (mergedUpdates != null && IsFullyDeleted(mergedUpdates));

                if (infoStream.IsEnabled("IW") && allDeleted)
                {
                    infoStream.Message("IW", "merged segment " + info + " is 100% deleted; skipping insert");
                }
                // If we merged no segments then we better be dropping
                // the new segment:
                if (Asserts.Enabled && !(merge.segments.Count > 0 || allDeleted))
                    throw new InvalidOperationException("merge.segments.Size()>0||allDeleted");
                if (Asserts.Enabled && !(info.info.MaxDoc() != 0 || allDeleted))
                    throw new InvalidOperationException("info.info.MaxDoc()!=0||allDeleted");
                if (mergedUpdates != null)
                {
                    try
                    {
                        if (allDeleted)
                        {
                            mergedUpdates.DropChanges();
                        }

                        // Pass false for assertInfoLive because the merged
                        // segment is not yet live (only below do we commit it
                        // to the segmentInfos):
                        Release(mergedUpdates, false);
                    }
                    catch (Exception)
                    {
                        mergedUpdates.DropChanges();
                        readerPool.Drop(info);
                        throw;
                    }
                }
                dropped[output] = allDeleted;
                if (allDeleted == false)
                {
                    survivors.Add(info);
                    keptDocs += info.info.MaxDoc();
                }
            }

            // Must do this after readerPool.release, in case an
            // exception is hit e.g. writing the live docs for the
            // merge segment, in which case we need to abort the
            // merge:
            segmentInfos.ApplyMergeChanges(merge, survivors);
            // Now deduct the deleted docs that we just reclaimed from this merge. A dropped output
            // contributes nothing, so this is merge.totalMaxDoc when every output is dropped, which is what
            // the single-output path spells out separately: we never drop the docs when applying deletes to
            // a segment that is currently merging.
            int delDocCount = merge.totalMaxDoc - keptDocs;
            if (Asserts.Enabled && !(delDocCount >= 0))
                throw new InvalidOperationException("totalMaxDoc=" + merge.totalMaxDoc + " kept=" + keptDocs);
            AdjustPendingNumDocs(-delDocCount);

            for (int output = 0; output < outputs.Count; output++)
            {
                if (dropped[output])
                {
                    SegmentCommitInfo info = outputs[output];
                    if (Asserts.Enabled && !(!segmentInfos.Contains(info)))
                        throw new InvalidOperationException("!segmentInfos.Contains(info)");
                    readerPool.Drop(info);
                    // Safe: these files must exist
                    DeleteNewFiles(info.Files());
                }
            }

            IDisposable _ = WrapperUtils.Create(this.Checkpoint);
            try
            {
                // Must close before checkpoint, otherwise IFD won't be
                // able to delete the held-open files from the merge
                // readers:
                CloseMergeReaders(merge, false, survivors.IsEmpty());
            }
            catch (Exception t)
            {
                IOUtils.CloseWhileSuppressingExceptions(t, _);
                throw;
            }

            _.Dispose();

            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "after commitMerge: " + SegString());
            }

            if (merge.maxNumSegments != UNBOUNDED_MAX_MERGE_SEGMENTS)
            {
                // cascade the forceMerge:
                foreach (SegmentCommitInfo info in survivors)
                {
                    if (!segmentsToMerge.ContainsKey(info))
                    {
                        segmentsToMerge.Put(info, false);
                    }
                }
            }

            return true;
        }
    }

    private void HandleMergeException(Exception t, MergePolicy.OneMerge merge)
    {
        if (infoStream.IsEnabled("IW"))
        {
            infoStream.Message("IW", "handleMergeException: merge=" + SegString(merge.segments) + " exc=" + t);
        }

        // Set the exception on the merge, so if
        // forceMerge is waiting on us it sees the root
        // cause exception:
        merge.SetException(t);
        AddMergeException(merge);
        if (t is MergePolicy.MergeAbortedException)
        {
            // We can ignore this exception (it happens when
            // deleteAll or rollback is called), unless the
            // merge involves segments from external directories,
            // in which case we must throw it so, for example, the
            // rollbackTransaction code in addIndexes* is
            // executed.
            if (merge.isExternal)
            {
                // TODO can we simplify this and just throw all the time? this would
                // simplify this a lot
                throw (MergePolicy.MergeAbortedException)t;
            }
        }
        else
        {
            if (Asserts.Enabled && !(t != null))
                throw new InvalidOperationException("t!=null");
            throw IOUtils.RethrowAlways(t);
        }
    }

    /// <summary>
    /// Merges the indicated segments, replacing them in the stack with a single segment.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    protected virtual void Merge(MergePolicy.OneMerge merge)
    {
        bool success = false;
        long t0 = JavaSystem.CurrentTimeMillis();
        MergePolicy mergePolicy = config.GetMergePolicy();
        try
        {
            try
            {
                try
                {
                    MergeInit(merge);
                    if (infoStream.IsEnabled("IW"))
                    {
                        infoStream.Message("IW", "now merge\n  merge=" + SegString(merge.segments) + "\n  index=" + SegString());
                    }

                    MergeMiddle(merge, mergePolicy);
                    MergeSuccess(merge);
                    success = true;
                }
                catch (Exception t)
                {
                    HandleMergeException(t, merge);
                }
            }
            finally
            {
                lock (this)
                {
                    // Readers are already closed in commitMerge if we didn't hit
                    // an exc:
                    if (success == false)
                    {
                        CloseMergeReaders(merge, true, false);
                    }

                    MergeFinish(merge);
                    if (success == false)
                    {
                        if (infoStream.IsEnabled("IW"))
                        {
                            infoStream.Message("IW", "hit exception during merge");
                        }
                    }
                    else if (!merge.IsAborted() && (merge.maxNumSegments != UNBOUNDED_MAX_MERGE_SEGMENTS || (!closed && !closing)))
                    {
                        // This merge (and, generally, any change to the
                        // segments) may now enable new merges, so we call
                        // merge policy & update pending merges.
                        UpdatePendingMerges(mergePolicy, MergeTrigger.MERGE_FINISHED, merge.maxNumSegments);
                    }
                }
            }
        }
        catch (Exception t)
        {
            // Important that tragicEvent is called after mergeFinish, else we hang
            // waiting for our merge thread to be removed from runningMerges:
            TragicEvent(t, "merge");
            throw;
        }

        if (merge.IsAborted() == false && infoStream.IsEnabled("IW"))
        {
            // A partitioned merge populates getMergeInfos() rather than merge.info.
            foreach (SegmentCommitInfo info in merge.GetMergeInfos())
            {
                if (info == null)
                {
                    continue;
                }

                infoStream.Message("IW", "merged new segment " + info.ToStringVerbose());
                infoStream.Message("IW", "merge time " + (JavaSystem.CurrentTimeMillis() - t0) + " ms for " + info.info.MaxDoc() + " docs");
            }
        }
    }

    /// <summary>
    /// Hook that's called when the specified merge is complete.
    /// </summary>
    protected virtual void MergeSuccess(MergePolicy.OneMerge merge)
    {
    }

    private void AbortOneMerge(MergePolicy.OneMerge merge)
    {
        merge.SetAborted();
        CloseMergeReaders(merge, true, false);
    }

    /// <summary>
    /// Compute <c>estimatedMergeBytes</c> and <c>totalMergeBytes</c> for a merge.
    /// </summary>
    internal virtual void AddEstimatedBytesToMerge(MergePolicy.OneMerge merge)
    {
        if (Asserts.Enabled && !(merge.estimatedMergeBytes == 0))
            throw new InvalidOperationException("merge.estimatedMergeBytes==0");
        if (Asserts.Enabled && !(merge.totalMergeBytes == 0))
            throw new InvalidOperationException("merge.totalMergeBytes==0");
        foreach (SegmentCommitInfo info in merge.segments)
        {
            if (info.info.MaxDoc() > 0)
            {
                int delCount = NumDeletedDocs(info);
                if (Asserts.Enabled && !(delCount <= info.info.MaxDoc()))
                    throw new InvalidOperationException("delCount<=info.info.MaxDoc()");
                double delRatio = ((double)delCount) / info.info.MaxDoc();
                merge.estimatedMergeBytes += (long)(info.SizeInBytes() * (1.0 - delRatio));
                merge.totalMergeBytes += info.SizeInBytes();
            }
        }
    }

    /// <summary>
    /// Checks whether this merge involves any segments already participating in a merge. If not, this
    /// merge is "registered", meaning we record that its segments are now participating in a merge,
    /// and true is returned. Else (the merge conflicts) false is returned.
    /// </summary>
    private bool RegisterMerge(MergePolicy.OneMerge merge)
    {
        lock (this)
        {
            if (merge.registerDone)
            {
                return true;
            }

            if (Asserts.Enabled && !(merge.segments.Count > 0))
                throw new InvalidOperationException("merge.segments.Count>0");
            if (merges.AreEnabled() == false)
            {
                AbortOneMerge(merge);
                throw new MergePolicy.MergeAbortedException("merge is aborted: " + SegString(merge.segments));
            }

            bool isExternal = false;
            foreach (SegmentCommitInfo info in merge.segments)
            {
                if (mergingSegments.Contains(info))
                {
                    if (infoStream.IsEnabled("IW"))
                    {
                        infoStream.Message("IW", "reject merge " + SegString(merge.segments) + ": segment " + SegString(info) + " is already marked for merge");
                    }

                    return false;
                }

                if (!segmentInfos.Contains(info))
                {
                    if (infoStream.IsEnabled("IW"))
                    {
                        infoStream.Message("IW", "reject merge " + SegString(merge.segments) + ": segment " + SegString(info) + " does not exist in live infos");
                    }

                    return false;
                }

                if (info.info.dir != directoryOrig)
                {
                    isExternal = true;
                }

                if (segmentsToMerge.ContainsKey(info))
                {
                    merge.maxNumSegments = mergeMaxNumSegments;
                }
            }

            EnsureValidMerge(merge);
            pendingMerges.Add(merge);
            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "add merge to pendingMerges: " + SegString(merge.segments) + " [total " + pendingMerges.Count + " pending]");
            }

            merge.mergeGen = mergeGen;
            merge.isExternal = isExternal;
            // OK it does not conflict; now record that this merge
            // is running (while synchronized) to avoid race
            // condition where two conflicting merges from different
            // threads, start
            if (infoStream.IsEnabled("IW"))
            {
                StringBuilder builder = new StringBuilder("registerMerge merging= [");
                foreach (SegmentCommitInfo info in mergingSegments)
                {
                    builder.Append(info.info.name).Append(", ");
                }

                builder.Append("]");
                // don't call mergingSegments.toString() could lead to ConcurrentModException
                // since merge updates the segments FieldInfos
                if (infoStream.IsEnabled("IW"))
                {
                    infoStream.Message("IW", builder.ToString());
                }
            }

            foreach (SegmentCommitInfo info in merge.segments)
            {
                if (infoStream.IsEnabled("IW"))
                {
                    infoStream.Message("IW", "registerMerge info=" + SegString(info));
                }

                mergingSegments.Add(info);
            }

            AddEstimatedBytesToMerge(merge);
            // Merge is now registered
            merge.registerDone = true;
            return true;
        }
    }

    /// <summary>
    /// Does initial setup for a merge, which is fast but holds the synchronized lock on IndexWriter
    /// instance.
    /// </summary>
    internal void MergeInit(MergePolicy.OneMerge merge)
    {
        if (Asserts.Enabled && !(ThreadingUtils.HoldsLock(this) == false))
            throw new InvalidOperationException("Thread.HoldsLock(this)==false");
        // Make sure any deletes that must be resolved before we commit the merge are complete:
        bufferedUpdatesStream.WaitApplyForMerge(merge.segments, this);
        try
        {
            _mergeInit(merge);
        }
        catch (Exception t)
        {
            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "hit exception in mergeInit: " + t);
            }

            MergeFinish(merge);
            throw;
        }
    }

    private void _mergeInit(MergePolicy.OneMerge merge)
    {
        lock (this)
        {
            TestPoint("startMergeInit");
            if (Asserts.Enabled && !merge.registerDone)
                throw new InvalidOperationException("merge.registerDone");
            if (Asserts.Enabled && !(merge.maxNumSegments == UNBOUNDED_MAX_MERGE_SEGMENTS || merge.maxNumSegments > 0))
                throw new InvalidOperationException("merge.maxNumSegments==UNBOUNDED_MAX_MERGE_SEGMENTS||merge.maxNumSegments>0");
            if (tragedy.Get() != null)
            {
                throw new InvalidOperationException("this writer hit an unrecoverable error; cannot merge", tragedy.Get());
            }

            if (merge.info != null)
            {
                // mergeInit already done
                return;
            }

            merge.MergeInit();
            if (merge.IsAborted())
            {
                return;
            }

            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "now apply deletes for " + merge.segments.Count + " merging segments");
            }

            // Must move the pending doc values updates to disk now, else the newly merged segment will not
            // see them:
            // TODO: we could fix merging to pull the merged DV iterator so we don't have to move these
            // updates to disk first, i.e. just carry them
            // in memory:
            if (readerPool.WriteDocValuesUpdatesForMerge(merge.segments))
            {
                Checkpoint();
            }

            bool hasBlocks = false;
            foreach (SegmentCommitInfo info in merge.segments)
            {
                if (info.info.GetHasBlocks())
                {
                    hasBlocks = true;
                    break;
                }
            }

            // Bind a new segment name here so even with
            // ConcurrentMergePolicy we keep deterministic segment
            // names.
            string mergeSegmentName = NewSegmentName();
            // We set the min version to null for now, it will be set later by SegmentMerger
            SegmentInfo si = new SegmentInfo(directoryOrig, Version.LATEST, null, mergeSegmentName, -1, false, hasBlocks, config.GetCodec(), Collections.EmptyMap<string, string>(), StringHelper.RandomId(), Collections.EmptyMap<string, string>(), config.GetIndexSort());
            Dictionary<string, string> details = new Dictionary<string, string>();
            details.Put("mergeMaxNumSegments", "" + merge.maxNumSegments);
            details.Put("mergeFactor", Convert.ToString(merge.segments.Count, CultureInfo.InvariantCulture));
            SetDiagnostics(si, SOURCE_MERGE, details);
            if (merge.IsPartitioned() == false)
            {
                merge.SetMergeInfo(new SegmentCommitInfo(si, 0, 0, -1L, -1L, -1L, StringHelper.RandomId()));
            }

            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "merge seg=" + (merge.info == null ? "(partitioned)" : merge.info.info.name) + " " + SegString(merge.segments));
            }
        }
    }

    internal static void SetDiagnostics(SegmentInfo info, string source)
    {
        SetDiagnostics(info, source, null);
    }

    private static void SetDiagnostics(SegmentInfo info, string source, Dictionary<string, string> details)
    {
        Dictionary<string, string> diagnostics = new Dictionary<string, string>();
        diagnostics.Put("source", source);
        diagnostics.Put("lucene.version", Version.LATEST.ToString());
        diagnostics.Put("os", Constants.OS_NAME);
        diagnostics.Put("os.arch", Constants.OS_ARCH);
        diagnostics.Put("os.version", Constants.OS_VERSION);
        diagnostics.Put("java.runtime.version", Environment.Version.ToString());
        diagnostics.Put("java.vendor", Constants.JAVA_VENDOR);
        diagnostics.Put("timestamp", Convert.ToString(Instant.Now().ToEpochMilli(), CultureInfo.InvariantCulture));
        if (details != null)
        {
            diagnostics.PutAll(details);
        }

        info.SetDiagnostics(diagnostics);
    }

    /// <summary>
    /// Does finishing for a merge, which is fast but holds the synchronized lock on IndexWriter
    /// instance.
    /// </summary>
    private void MergeFinish(MergePolicy.OneMerge merge)
    {
        lock (this)
        {
            // forceMerge, addIndexes or waitForMerges may be waiting
            // on merges to finish.
            this.NotifyAll();
            // It's possible we are called twice, e.g. if there was an exception inside mergeInit
            if (merge.registerDone)
            {
                IList<SegmentCommitInfo> sourceSegments = merge.segments;
                foreach (SegmentCommitInfo info in sourceSegments)
                {
                    mergingSegments.Remove(info);
                }

                merge.registerDone = false;
            }

            runningMerges.Remove(merge);
        }
    }

    private void CloseMergeReaders(MergePolicy.OneMerge merge, bool suppressExceptions, bool droppedSegment)
    {
        lock (this)
        {
            if (merge.HasFinished() == false)
            {
                bool drop = suppressExceptions == false;
                // first call mergeFinished before we potentially drop the reader and the last reference.
                merge.Dispose(suppressExceptions == false, droppedSegment, (IOConsumer<MergeReader>)((mr) =>
                {
                    if (merge.usesPooledReaders)
                    {
                        SegmentReader sr = mr.reader;
                        ReadersAndUpdates rld = GetPooledInstance(sr.GetOriginalSegmentInfo(), false);
                        // We still hold a ref so it should not have been removed:
                        if (Asserts.Enabled && !(rld != null))
                            throw new InvalidOperationException("rld!=null");
                        if (drop)
                        {
                            rld.DropChanges();
                        }

                        rld.Release(sr);
                        if (drop)
                        {
                            // Drop the merged-away segment from the pool before releasing it, so that
                            // release() doesn't write its pending DV updates: they were already carried over to
                            // the merged segment, and the checkpoint after the write could delete update files
                            // that other source segments of this merge still need.
                            readerPool.Drop(rld.info);
                        }

                        Release(rld);
                    }

                    deleter.DecRef(mr.reader.GetSegmentInfo().Files());
                }));
            }
            else
            {
                if (Asserts.Enabled && !merge.GetMergeReader().IsEmpty())
                    throw new InvalidOperationException("we are done but still have readers: " + JavaText.Format(merge.GetMergeReader()));
                if (Asserts.Enabled && !suppressExceptions)
                    throw new InvalidOperationException("can't be done and not suppressing exceptions");
            }
        }
    }

    private void CountSoftDeletes(CodecReader reader, Bits wrappedLiveDocs, Bits hardLiveDocs, Counter softDeleteCounter, Counter hardDeleteCounter)
    {
        int hardDeleteCount = 0;
        int softDeletesCount = 0;
        DocIdSetIterator softDeletedDocs = FieldExistsQuery.GetDocValuesDocIdSetIterator(config.GetSoftDeletesField(), reader);
        if (softDeletedDocs != null)
        {
            int docId;
            while ((docId = softDeletedDocs.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
            {
                if (wrappedLiveDocs == null || wrappedLiveDocs[docId])
                {
                    if (hardLiveDocs == null || hardLiveDocs[docId])
                    {
                        softDeletesCount++;
                    }
                    else
                    {
                        hardDeleteCount++;
                    }
                }
            }
        }

        softDeleteCounter.AddAndGet(softDeletesCount);
        hardDeleteCounter.AddAndGet(hardDeleteCount);
    }

    private bool AssertSoftDeletesCount(CodecReader reader, int expectedCount)
    {
        Counter count = Counter.NewCounter(false);
        Counter hardDeletes = Counter.NewCounter(false);
        CountSoftDeletes(reader, reader.GetLiveDocs(), null, count, hardDeletes);
        if (Asserts.Enabled && !(count.Get() == expectedCount))
            throw new InvalidOperationException("soft-deletes count mismatch expected: " + expectedCount + " but actual: " + count.Get());
        return true;
    }

    /// <summary>
    /// <para>
    /// Turns one finished merge output into a segment on disk: packs its files into a compound file if
    /// the codec asks for one, writes its segment info, and warms it.
    /// </para>
    /// <para>
    /// Shared by the single-output and the partitioned merge paths, which differ in how many
    /// outputs they produce and not in what packaging one of them means. The delete-on-failure and
    /// abort handling here is the delicate part, and is the reason this is one method rather than two
    /// similar ones.
    /// </para>
    /// </summary>
    /// <returns>false if the merge was aborted while this ran, in which case the caller must abandon it</returns>
    private bool PackageMergedSegment(MergePolicy.OneMerge merge, MergePolicy mergePolicy, SegmentCommitInfo info, IOContext context)
    {
        // Very important to do this before opening the reader
        // because codec must know if prox was written for
        // this segment:
        bool useCompoundFile;
        lock (this)
        { // Guard segmentInfos
            useCompoundFile = info.info.GetCodec().CompoundFormat().UseCompoundFile(mergePolicy.Size(info, this), mergePolicy);
        }

        if (useCompoundFile)
        {
            ICollection<string> filesToRemove = info.Files();
            // NOTE: Creation of the CFS file must be performed with the original
            // directory rather than with the merging directory, so that it is not
            // subject to merge throttling.
            TrackingDirectoryWrapper trackingCFSDir = new TrackingDirectoryWrapper(directory);
            try
            {
                CreateCompoundFile(infoStream, trackingCFSDir, info.info, context, this.DeleteNewFiles);
            }
            catch (Exception t)
            {
                try
                {
                    lock (this)
                    {
                        if (merge.IsAborted())
                        {
                            // This can happen if rollback is called while we were building
                            // our CFS -- fall through to logic below to remove the non-CFS
                            // merged files:
                            if (infoStream.IsEnabled("IW"))
                            {
                                infoStream.Message("IW", "hit merge abort exception creating compound file during merge: " + t);
                            }

                            return false;
                        }
                        else
                        {
                            HandleMergeException(t, merge);
                        }
                    }
                }
                finally
                {
                    if (infoStream.IsEnabled("IW"))
                    {
                        infoStream.Message("IW", "hit exception creating compound file during merge: " + t);
                    }
                    // Safe: these files must exist
                    DeleteNewFiles(info.Files());
                }
            }

            lock (this)
            {
                // delete new non cfs files directly: they were never
                // registered with IFD
                DeleteNewFiles(filesToRemove);

                if (merge.IsAborted())
                {
                    if (infoStream.IsEnabled("IW"))
                    {
                        infoStream.Message("IW", "abort merge after building CFS");
                    }
                    // Safe: these files must exist
                    DeleteNewFiles(info.Files());
                    return false;
                }
            }

            info.info.SetUseCompoundFile(true);
        }

        // Have codec write SegmentInfo.  Must do this after
        // creating CFS so that 1) .si isn't slurped into CFS,
        // and 2) .si reflects useCompoundFile=true change
        // above:
        try
        {
            config.GetCodec().SegmentInfoFormat().Write(directory, info.info, context);
        }
        catch (Exception)
        {
            // Safe: these files must exist
            DeleteNewFiles(info.Files());
            throw;
        }

        // TODO: ideally we would freeze info here!!
        // because any changes after writing the .si will be
        // lost...
        IndexWriter.IndexReaderWarmer mergedSegmentWarmer = config.GetMergedSegmentWarmer();
        if (readerPool.IsReaderPoolingEnabled() && mergedSegmentWarmer != null)
        {
            ReadersAndUpdates rld = GetPooledInstance(info, true);
            SegmentReader sr = rld.GetReader(IOContext.DEFAULT);
            try
            {
                mergedSegmentWarmer(sr);
            }
            finally
            {
                lock (this)
                {
                    rld.Release(sr);
                    Release(rld);
                }
            }
        }

        return true;
    }

    /// <summary>
    /// Opens a pooled reader for each of a merge's input segments, and holds their files open.
    /// </summary>
    private void InitMergeReaders(MergePolicy.OneMerge merge, IOContext context)
    {
        merge.InitMergeReaders(sci =>
        {
            ReadersAndUpdates rld = GetPooledInstance(sci, true);
            lock (this)
            {
                return rld.GetReaderForMerge(context, mr => deleter.IncRef(mr.reader.GetSegmentInfo().Files()));
            }
        });
    }

    /// <summary>
    /// Fresh <see cref="SegmentCommitInfo"/> for one output of a merge.
    /// </summary>
    private SegmentCommitInfo NewMergeSegmentInfo(MergePolicy.OneMerge merge)
    {
        bool hasBlocks = false;
        foreach (SegmentCommitInfo info in merge.segments)
        {
            if (info.info.GetHasBlocks())
            {
                hasBlocks = true;
                break;
            }
        }

        SegmentInfo si = new SegmentInfo(directoryOrig, Version.LATEST, null, NewSegmentName(), -1, false, hasBlocks, config.GetCodec(), Collections.EmptyMap<string, string>(), StringHelper.RandomId(), Collections.EmptyMap<string, string>(), config.GetIndexSort());
        Dictionary<string, string> details = new Dictionary<string, string>();
        details.Put("mergeMaxNumSegments", "" + merge.maxNumSegments);
        details.Put("mergeFactor", Convert.ToString(merge.segments.Count, CultureInfo.InvariantCulture));
        details.Put("mergeOutputs", Convert.ToString(merge.GetOutputCount(), CultureInfo.InvariantCulture));
        SetDiagnostics(si, SOURCE_MERGE, details);
        return new SegmentCommitInfo(si, 0, 0, -1L, -1L, -1L, StringHelper.RandomId());
    }

    /// <summary>
    /// Checks a partitioning against the merge it came from. <see cref="DocRangePartitions"/> has already
    /// checked the shape, so what is left is what needs the inputs: one entry per input segment,
    /// ending at that input's maxDoc, and no boundary inside a document block. Given that, the two
    /// properties the merge depends on, disjointness and full coverage, hold by construction rather
    /// than by trusting the caller.
    /// </summary>
    private void ValidateDocRangePartitions(MergePolicy.OneMerge merge, DocRangePartitions partitions, IList<CodecReader> readers)
    {
        int outputs = partitions.OutputCount();
        for (int i = 0; i < partitions.InputCount(); i++)
        {
            int maxDoc = merge.segments[i].info.MaxDoc();
            int end = partitions.End(i, outputs - 1);
            if (end != maxDoc)
            {
                throw new ArgumentException("input " + i + " of the partitioning must end at doc " + maxDoc + ", got " + end);
            }

            CheckBoundariesRespectBlocks(readers[i], partitions, i);
        }
    }

    /// <summary>
    /// <para>
    /// Refuses a boundary that falls inside a document block.
    /// </para>
    /// <para>
    /// A block is a run of documents ending at its parent, and queries over it find the children by
    /// counting back from the parent. An index sort keeps a block contiguous, but says nothing about
    /// where a partition may cut, so a boundary landing between a child and its parent would put them
    /// in different segments and leave both halves quietly wrong.
    /// </para>
    /// <para>
    /// Carrying the same partitioning value on the children is not sufficient on its own: the
    /// boundary is a document offset, and whether the offset a caller derives from that value lands
    /// before the children or between them and their parent depends on whether the children carry the
    /// value at all. So the invariant is enforced here, on the offsets themselves. A policy that wants
    /// to partition a block index has the readers when it chooses its boundaries, and can align them
    /// by reading the same parent field this does.
    /// </para>
    /// </summary>
    private static void CheckBoundariesRespectBlocks(CodecReader reader, DocRangePartitions partitions, int input)
    {
        string parentField = reader.GetFieldInfos().GetParentField();
        if (parentField == null)
        {
            return;
        }

        NumericDocValues parents = reader.GetNumericDocValues(parentField);
        if (parents == null)
        {
            return;
        }

        int maxDoc = reader.MaxDoc();
        int previous = -1;
        for (int o = 1; o < partitions.OutputCount(); o++)
        {
            int boundary = partitions.Start(input, o);
            // The ends of the space are block boundaries by construction, and a repeated boundary is an
            // empty output, which cannot split anything the previous one did not.
            if (boundary == 0 || boundary == maxDoc || boundary == previous)
            {
                continue;
            }

            previous = boundary;
            // A boundary is legal exactly when the document before it ends a block.
            if (parents.AdvanceExact(boundary - 1) == false)
            {
                throw new ArgumentException("input " + input + " of the partitioning cuts inside a document block at " + boundary + ": document " + (boundary - 1) + " is not the last of its block, and a partitioned merge must not separate a " + "block's documents from their parent");
            }
        }
    }

    /// <summary>
    /// Merge producing several output segments, each holding a contiguous doc range of every input.
    /// Kept separate from <see cref="MergeMiddle"/> so the single-output path stays untouched.
    /// </summary>
    private int MultiOutputMergeMiddle(MergePolicy.OneMerge merge, MergePolicy mergePolicy)
    {
        TestPoint("mergeMiddleStart");
        merge.CheckAborted();
        Directory mergeDirectory = mergeScheduler.WrapForMerge(merge, directory);
        IOContext context = IOContext.Merge(merge.GetStoreMergeInfo());

        bool success = false;
        int totalDocs = 0;
        // Outlive the loop that creates them: the inputs are finished once for the whole merge, and
        // each output is packaged after every output has been merged.
        IList<SegmentMerger> mergers = new List<SegmentMerger>();
        // The outputs share one set of input readers, so a reader that hands out itself as its own
        // merge instance must still be finished exactly once, whichever path gets there first.
        HashSet<KnnVectorsReader> finishedVectorReaders = new HashSet<KnnVectorsReader>(ReferenceEqualityComparer.Instance);
        try
        {
            InitMergeReaders(merge, context);

            // Resolved only now, so the policy can place boundaries on real key values
            // from the actual readers rather than guessing from doc counts. They are
            // passed in rather than read back off the merge, so that a wrapping merge
            // can delegate this method.
            IList<CodecReader> rawReaders = new List<CodecReader>();
            foreach (MergePolicy.MergeReader mr in merge.GetMergeReader())
            {
                rawReaders.Add(mr.reader);
            }

            DocRangePartitions partitions = merge.GetDocRangePartitions(rawReaders);
            if (partitions == null)
            {
                throw new InvalidOperationException("OneMerge.isPartitioned() returned true but getDocRangePartitions() returned null");
            }
            // Before indexing into it: a policy that partitions a different set of segments should be
            // told so, rather than reaching this with an index out of bounds.
            if (partitions.InputCount() != merge.segments.Count)
            {
                throw new ArgumentException("the partitioning covers " + partitions.InputCount() + " input segments but the merge has " + merge.segments.Count);
            }

            merge.outputCount = partitions.OutputCount();
            ValidateDocRangePartitions(merge, partitions, rawReaders);
            int outputCount = merge.GetOutputCount();

            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "merging " + SegString(merge.segments) + " into " + outputCount + " outputs");
            }

            // Wrapped once and shared by every output. Wrapping is where a caller filters a reader, and
            // every output sees the same inputs, so doing it per output would repeat that work k times.
            // This is also where the inputs are verified: each format checksums the files it is about to
            // read when its merge begins, which costs a full read of them, and a partitioned merge runs
            // those merges once per output. Verifying here instead leaves one check per input per merge,
            // and does it before any output has written anything.
            IList<CodecReader> wrappedReaders = new List<CodecReader>(rawReaders.Count);
            foreach (MergePolicy.MergeReader mergeReader in merge.GetMergeReader())
            {
                merge.CheckAborted();
                SegmentReader reader = mergeReader.reader;
                CodecReader wrapped = merge.WrapForMerge(reader);
                ValidateMergeReader(wrapped);
                Bits hardLiveDocs = mergeReader.hardLiveDocs;
                if (softDeletesEnabled && reader != wrapped && hardLiveDocs != null)
                {
                    // A wrapper that keeps soft-deleted documents keeps hard-deleted ones with them, and
                    // those must not reach any output. Excluded here rather than per output: which
                    // documents are hard-deleted does not depend on the range.
                    Bits wrappedLiveDocs = wrapped.GetLiveDocs();
                    Counter hardDeleteCounter = Counter.NewCounter(false);
                    CountSoftDeletes(wrapped, wrappedLiveDocs, hardLiveDocs, Counter.NewCounter(false), hardDeleteCounter);
                    int hardDeleteCount = MathUtils.ToIntExact(hardDeleteCounter.Get());
                    if (hardDeleteCount > 0)
                    {
                        Bits liveDocs = wrappedLiveDocs == null ? hardLiveDocs : new AnonymousBits1(hardLiveDocs, wrappedLiveDocs);
                        wrapped = FilterCodecReader.WrapLiveDocs(wrapped, liveDocs, wrapped.NumDocs() - hardDeleteCount);
                    }
                }

                wrapped.CheckIntegrity(merge);
                wrappedReaders.Add(wrapped);
            }
            // Only now, so that the checks just above are the ones that read the files.
            merge.MarkInputsVerified();
            Executor intraMergeExecutor = mergeScheduler.GetIntraMergeExecutor(merge);
            IList<MergeState.DocMap[]> docMapsPerOutput = new List<MergeState.DocMap[]>(outputCount);
            merge.mergeStartNS = JavaSystem.NanoTime();
            IList<SegmentCommitInfo> outInfos = new List<SegmentCommitInfo>(outputCount);
            IList<TrackingDirectoryWrapper> dirWrappers = new List<TrackingDirectoryWrapper>(outputCount);
            // Phase A: merge each output.
            for (int output = 0; output < outputCount; output++)
            {
                merge.CheckAborted();
                TrackingDirectoryWrapper dirWrapper = new TrackingDirectoryWrapper(mergeDirectory);
                SegmentCommitInfo outInfo = NewMergeSegmentInfo(merge);
                merge.SetMergeInfo(output, outInfo);
                List<CodecReader> mergeReaders = new List<CodecReader>();
                Counter softDeleteCount = Counter.NewCounter(false);
                int i = 0;
                foreach (MergePolicy.MergeReader mergeReader in merge.GetMergeReader())
                {
                    // Everything outside this output's range looks deleted, so it maps to -1 in the
                    // resulting DocMap -- which is what routes concurrent deletes to the right output.
                    CodecReader wrapped = new DocRangeCodecReader(wrappedReaders[i], partitions.Start(i, output), partitions.End(i, output));
                    if (softDeletesEnabled)
                    {
                        // Count soft deletes that fall INSIDE this output's range. The
                        // single-output shortcut (softDelCount - numDeletedDocs) cannot be
                        // used here: numDeletedDocs on a range-restricted reader also counts
                        // every document belonging to the other outputs. hardLiveDocs may be
                        // null and countSoftDeletes handles that.
                        Counter hardDeleteCounter = Counter.NewCounter(false);
                        CountSoftDeletes(wrapped, wrapped.GetLiveDocs(), mergeReader.hardLiveDocs, softDeleteCount, hardDeleteCounter);
                        if (Asserts.Enabled && !(hardDeleteCounter.Get() == 0))
                            throw new InvalidOperationException("hard-deleted documents reached an output: " + hardDeleteCounter.Get());
                    }

                    mergeReaders.Add(wrapped);
                    i++;
                }

                SegmentMerger merger = new SegmentMerger(mergeReaders, outInfo.info, infoStream, dirWrapper, globalFieldNumberMap, context, intraMergeExecutor, merge);
                mergers.Add(merger);
                outInfos.Add(outInfo);
                dirWrappers.Add(dirWrapper);
                docMapsPerOutput.Add(merger.mergeState.docMaps);
                outInfo.SetSoftDelCount(MathUtils.ToIntExact(softDeleteCount.Get()));
                merge.CheckAborted();
                if (merger.ShouldMerge())
                {
                    // Each output is merged in full. Formats ordered by document -- doc values, norms,
                    // vectors, and stored fields and term vectors by random access -- narrow to the range
                    // this output owns and cost about what an ordinary merge costs. Postings and points
                    // cannot: a terms dictionary is ordered by term and a block k-d tree by value, so no
                    // part of either can be skipped by document range and every output reads all of both.
                    // That is linear in the output count. Removing it means one pass feeding every output's
                    // writer rather than a merge per output, which both formats are shaped for -- their
                    // write paths are sinks -- but which needs somewhere to hand back those sinks. Left to
                    // a follow-up so that partitioning costs no new format API.
                    merger.Merge();
                }
            }

            // Before packaging or committing: commitMerge closes the input readers, and finishing a
            // merge instance can still touch them -- the Lucene99 flat vectors reader reverts the read
            // advice on the input it kept. The single-output path finishes in the finally of its merge
            // block for the same reason.
            foreach (SegmentMerger merger in mergers)
            {
                merger.CleanupMerge(finishedVectorReaders);
            }

            // Phase B: package each output.
            for (int output = 0; output < outputCount; output++)
            {
                SegmentMerger merger = mergers[output];
                SegmentCommitInfo outInfo = outInfos[output];
                merge.CheckAborted();
                outInfo.info.SetFiles(new HashSet<string>(dirWrappers[output].GetCreatedFiles()));

                if (merger.ShouldMerge() == false)
                {
                    continue; // this output is empty; commit will drop it
                }

                totalDocs += outInfo.info.MaxDoc();

                if (PackageMergedSegment(merge, mergePolicy, outInfo, context) == false)
                {
                    return 0;
                }
            }

            if (CommitMerge(merge, merge.GetMergeInfos(), docMapsPerOutput) == false)
            {
                return 0;
            }

            success = true;
        }
        finally
        {
            // A net for the paths that did not reach the call above; the shared set makes it a no-op
            // for anything already finished.
            foreach (SegmentMerger merger in mergers)
            {
                merger.CleanupMerge(finishedVectorReaders);
            }

            if (success == false)
            {
                CloseMergeReaders(merge, true, false);
            }
        }

        return totalDocs;
    }

    private sealed class AnonymousBits1(Bits hardLiveDocs, Bits wrappedLiveDocs) : Bits
    {
        public bool Get(int index)
        {
            return hardLiveDocs.Get(index) && wrappedLiveDocs.Get(index);
        }

        public int Length()
        {
            return hardLiveDocs.Length();
        }
    }

    /// <summary>
    /// Does the actual (time-consuming) work of the merge, but without holding synchronized lock on
    /// IndexWriter instance
    /// </summary>
    private int MergeMiddle(MergePolicy.OneMerge merge, MergePolicy mergePolicy)
    {
        if (merge.IsPartitioned())
        {
            return MultiOutputMergeMiddle(merge, mergePolicy);
        }

        TestPoint("mergeMiddleStart");
        merge.CheckAborted();
        Directory mergeDirectory = mergeScheduler.WrapForMerge(merge, directory);
        IOContext context = IOContext.Merge(merge.GetStoreMergeInfo());
        TrackingDirectoryWrapper dirWrapper = new TrackingDirectoryWrapper(mergeDirectory);
        if (infoStream.IsEnabled("IW"))
        {
            infoStream.Message("IW", "merging " + SegString(merge.segments));
        }

        // This is try/finally to make sure merger's readers are
        // closed:
        bool success = false;
        try
        {
            InitMergeReaders(merge, context);
            // Let the merge wrap readers
            List<CodecReader> mergeReaders = new List<CodecReader>();
            Counter softDeleteCount = Counter.NewCounter(false);
            foreach (MergePolicy.MergeReader mergeReader in merge.GetMergeReader())
            {
                SegmentReader reader = mergeReader.reader;
                CodecReader wrappedReader = merge.WrapForMerge(reader);
                ValidateMergeReader(wrappedReader);
                if (softDeletesEnabled)
                {
                    if (reader != wrappedReader)
                    {
                        // if we don't have a wrapped reader we won't preserve any
                        // soft-deletes
                        Bits hardLiveDocs = mergeReader.hardLiveDocs;
                        // we only need to do this accounting if we have mixed deletes
                        if (hardLiveDocs != null)
                        {
                            Bits wrappedLiveDocs = wrappedReader.GetLiveDocs();
                            Counter hardDeleteCounter = Counter.NewCounter(false);
                            CountSoftDeletes(wrappedReader, wrappedLiveDocs, hardLiveDocs, softDeleteCount, hardDeleteCounter);
                            int hardDeleteCount = checked((int)hardDeleteCounter.Get());
                            // Wrap the wrapped reader again if we have excluded some hard-deleted docs
                            if (hardDeleteCount > 0)
                            {
                                Bits liveDocs = wrappedLiveDocs == null ? hardLiveDocs : new AnonymousBits(hardLiveDocs, wrappedLiveDocs);
                                wrappedReader = FilterCodecReader.WrapLiveDocs(wrappedReader, liveDocs, wrappedReader.NumDocs() - hardDeleteCount);
                            }
                        }
                        else
                        {
                            int carryOverSoftDeletes = reader.GetSegmentInfo().GetSoftDelCount() - wrappedReader.NumDeletedDocs();
                            if (Asserts.Enabled && !(carryOverSoftDeletes >= 0))
                                throw new InvalidOperationException("carry-over soft-deletes must be positive");
                            if (Asserts.Enabled && !AssertSoftDeletesCount(wrappedReader, carryOverSoftDeletes))
                                throw new InvalidOperationException("AssertSoftDeletesCount(wrappedReader,carryOverSoftDeletes)");
                            softDeleteCount.AddAndGet(carryOverSoftDeletes);
                        }
                    }
                }

                mergeReaders.Add(wrappedReader);
            }

            Executor intraMergeExecutor = mergeScheduler.GetIntraMergeExecutor(merge);
            MergeState.DocMap[] reorderDocMaps = null;
            // Don't reorder if an explicit sort is configured.
            bool hasIndexSort = config.GetIndexSort() != null;
            // Don't reorder if blocks can't be identified using the parent field.
            bool hasBlocksButNoParentField = mergeReaders.Stream().Map(v => v.GetMetaData()).AnyMatch(v => v.hasBlocks) && mergeReaders.Stream().Map(v => v.GetFieldInfos()).Map(v => v.GetParentField()).AnyMatch(Objects.IsNull);
            if (hasIndexSort == false && hasBlocksButNoParentField == false)
            {
                // Create a merged view of the input segments. This effectively does the merge.
                CodecReader mergedView = SlowCompositeCodecReaderWrapper.Wrap(mergeReaders);
                Sorter.DocMap docMap = merge.Reorder(mergedView, directory, intraMergeExecutor);
                if (docMap != null)
                {
                    reorderDocMaps = new MergeState.DocMap[mergeReaders.Count];
                    int docBase = 0;
                    int i = 0;
                    foreach (CodecReader reader in mergeReaders)
                    {
                        int currentDocBase = docBase;
                        reorderDocMaps[i] = (docID) =>
                        {
                            Objects.CheckIndex(docID, reader.MaxDoc());
                            return docMap.OldToNew(currentDocBase + docID);
                        };
                        i++;
                        docBase += reader.MaxDoc();
                    }

                    // This makes merging more expensive as it disables some bulk merging optimizations, so
                    // only do this if a non-null DocMap is returned.
                    mergeReaders = Collections.SingletonList(SortingCodecReader.Wrap(mergedView, docMap, null));
                }
            }

            SegmentMerger merger = new SegmentMerger(mergeReaders, merge.info.info, infoStream, dirWrapper, globalFieldNumberMap, context, intraMergeExecutor, merge);
            MergeState mergeState = merger.mergeState;
            MergeState.DocMap[] docMaps;
            try
            {
                merge.info.SetSoftDelCount(checked((int)softDeleteCount.Get()));
                merge.CheckAborted();
                if (reorderDocMaps == null)
                {
                    docMaps = mergeState.docMaps;
                }
                else
                {
                    // Since the reader was reordered, we passed a merged view to MergeState and from its
                    // perspective there is a single input segment to the merge and the
                    // SlowCompositeCodecReaderWrapper is effectively doing the merge.
                    if (Asserts.Enabled && !(mergeState.docMaps.Length == 1))
                        throw new InvalidOperationException("Got " + mergeState.docMaps.Length + " docMaps, but expected 1");
                    MergeState.DocMap compactionDocMap = mergeState.docMaps[0];
                    docMaps = new MergeState.DocMap[reorderDocMaps.Length];
                    for (int i = 0; i < docMaps.Length; ++i)
                    {
                        MergeState.DocMap reorderDocMap = reorderDocMaps[i];
                        docMaps[i] = (docID) => compactionDocMap(reorderDocMap(docID));
                    }
                }

                merge.mergeStartNS = JavaSystem.NanoTime();
                // This is where all the work happens:
                if (merger.ShouldMerge())
                {
                    merger.Merge();
                }
            }
            finally
            {
                merger.CleanupMerge();
            }

            if (Asserts.Enabled && !(mergeState.segmentInfo == merge.info.info))
                throw new InvalidOperationException("mergeState.segmentInfo==merge.info.info");
            merge.info.info.SetFiles(new HashSet<string>(dirWrapper.GetCreatedFiles()));
            Codec codec = config.GetCodec();
            if (infoStream.IsEnabled("IW"))
            {
                if (merger.ShouldMerge())
                {
                    string pauseInfo = merge.GetMergeProgress().GetPauseTimes().EntrySet().Stream().Filter((e) => e.GetValue() > 0).Map((e) => String.Format(Locale.ROOT, "{0:F1} sec {1}", e.GetValue() / (double)TimeUnit.SECONDS.ToNanos(1), e.GetKey().Name().ToLowerCase(Locale.ROOT))).Collect(Collectors.Joining(", "));
                    if (!pauseInfo.IsEmpty())
                    {
                        pauseInfo = " (" + pauseInfo + ")";
                    }

                    long t1 = JavaSystem.NanoTime();
                    double sec = (t1 - Interlocked.Read(ref merge.mergeStartNS)) / (double)TimeUnit.SECONDS.ToNanos(1);
                    double segmentMB = (merge.info.SizeInBytes() / 1024.0 / 1024.0);
                    infoStream.Message("IW", ("merge codec=" + codec) + (" maxDoc=" + merge.info.info.MaxDoc()) + ("; merged segment has " + (mergeState.mergeFieldInfos.HasTermVectors() ? "vectors" : "no vectors")) + ("; " + (mergeState.mergeFieldInfos.HasNorms() ? "norms" : "no norms")) + ("; " + (mergeState.mergeFieldInfos.HasDocValues() ? "docValues" : "no docValues")) + ("; " + (mergeState.mergeFieldInfos.HasProx() ? "prox" : "no prox")) + ("; " + (mergeState.mergeFieldInfos.HasFreq() ? "freqs" : "no freqs")) + ("; " + (mergeState.mergeFieldInfos.HasPointValues() ? "points" : "no points")) + ("; " + String.Format(Locale.ROOT, "{0:F1} sec{1} to merge segment [{2:F2} MB, {3:F2} MB/sec]", sec, pauseInfo, segmentMB, segmentMB / sec)));
                }
                else
                {
                    infoStream.Message("IW", "skip merging fully deleted segments");
                }
            }

            if (merger.ShouldMerge() == false)
            {
                // Merge would produce a 0-doc segment, so we do nothing except commit the merge to remove
                // all the 0-doc segments that we "merged":
                if (Asserts.Enabled && !(merge.info.info.MaxDoc() == 0))
                    throw new InvalidOperationException("merge.info.info.MaxDoc()==0");
                success = CommitMerge(merge, docMaps);
                return 0;
            }

            if (Asserts.Enabled && !(merge.info.info.MaxDoc() > 0))
                throw new InvalidOperationException("merge.info.info.MaxDoc()>0");
            merge.SetMergeInfo(merge.info);
            // So that, if we hit an exception below or in commitMerge (later), we close the
            // per-segment readers in the finally clause below:
            success = false;
            if (PackageMergedSegment(merge, mergePolicy, merge.info, context) == false)
            {
                return 0;
            }

            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", String.Format(Locale.ROOT, "merged segment size={0:F3} MB vs estimate={1:F3} MB", merge.info.SizeInBytes() / 1024.0 / 1024.0, merge.estimatedMergeBytes / 1024.0 / 1024.0));
            }

            if (!CommitMerge(merge, docMaps))
            {
                // commitMerge will return false if this merge was
                // aborted
                return 0;
            }

            success = true;
        }
        catch (Exception)
        {
            throw;
        }
        finally
        {
            // Readers are already closed in commitMerge if we didn't hit
            // an exc:
            if (success == false)
            {
                CloseMergeReaders(merge, true, false);
            }
        }

        return merge.info.info.MaxDoc();
    }

    private sealed class AnonymousBits : Bits
    {
        public bool Get(int index)
        {
            return hardLiveDocs[index] && wrappedLiveDocs[index];
        }

        public int Length()
        {
            return hardLiveDocs.Length();
        }

        private readonly // if we don't have a wrapped reader we won't preserve any
        // soft-deletes
        Bits hardLiveDocs;
        private readonly Bits wrappedLiveDocs;
        public AnonymousBits(// if we don't have a wrapped reader we won't preserve any
        // soft-deletes
        Bits hardLiveDocs, Bits wrappedLiveDocs)
        {
            this.hardLiveDocs = hardLiveDocs;
            this.wrappedLiveDocs = wrappedLiveDocs;
        }
    }

    private void AddMergeException(MergePolicy.OneMerge merge)
    {
        lock (this)
        {
            if (Asserts.Enabled && !(merge.GetException() != null))
                throw new InvalidOperationException("merge.GetException()!=null");
            if (!mergeExceptions.Contains(merge) && mergeGen == merge.mergeGen)
            {
                mergeExceptions.Add(merge);
            }
        }
    }

    // For test purposes.
    internal int GetBufferedDeleteTermsSize()
    {
        return docWriter.GetBufferedDeleteTermsSize();
    }

    // utility routines for tests
    internal virtual SegmentCommitInfo NewestSegment()
    {
        lock (this)
        {
            return segmentInfos.Count() > 0 ? segmentInfos.Info(segmentInfos.Count() - 1) : null;
        }
    }

    /// <summary>
    /// Returns a string description of all segments, for debugging.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    internal virtual string SegString()
    {
        lock (this)
        {
            return SegString(segmentInfos);
        }
    }

    internal virtual string SegString(IEnumerable<SegmentCommitInfo> infos)
    {
        lock (this)
        {
            return StreamSupport.Stream(infos.Spliterator(), false).Map(this.SegString).Collect(Collectors.Joining(" "));
        }
    }

    /// <summary>
    /// Returns a string description of the specified segment, for debugging.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    private string SegString(SegmentCommitInfo info)
    {
        lock (this)
        {
            return info.ToString(NumDeletedDocs(info) - info.GetDelCount(softDeletesEnabled));
        }
    }

    private void DoWait()
    {
        lock (this)
        {
            // NOTE: the callers of this method should in theory
            // be able to do simply wait(), but, as a defense
            // against thread timing hazards where notifyAll()
            // fails to be called, we wait for at most 1 second
            // and then return so caller can check if wait
            // conditions are satisfied:
            try
            {
                this.Wait(1000);
            }
            catch (System.Threading.ThreadInterruptedException ie)
            {
                throw new Util.ThreadInterruptedException(ie);
            }
        }
    }

    // called only from assert
    private bool FilesExist(SegmentInfos toSync)
    {
        ICollection<string> files = toSync.Files(false);
        foreach (string fileName in files)
        {
            // If this trips it means we are missing a call to
            // .checkpoint somewhere, because by the time we
            // are called, deleter should know about every
            // file referenced by the current head
            // segmentInfos:
            if (Asserts.Enabled && !deleter.Exists(fileName))
                throw new InvalidOperationException("IndexFileDeleter doesn't know about file " + fileName);
        }

        return true;
    }

    // For infoStream output
    internal virtual SegmentInfos ToLiveInfos(SegmentInfos sis)
    {
        lock (this)
        {
            SegmentInfos newSIS = new SegmentInfos(sis.GetIndexCreatedVersionMajor());
            Dictionary<SegmentCommitInfo, SegmentCommitInfo> liveSIS = new Dictionary<SegmentCommitInfo, SegmentCommitInfo>();
            foreach (SegmentCommitInfo info in segmentInfos)
            {
                liveSIS.Put(info, info);
            }

            foreach (SegmentCommitInfo sim in sis)
            {
                SegmentCommitInfo info = sim;
                SegmentCommitInfo? liveInfo = liveSIS.GetValueOrDefault(info);
                if (liveInfo != null)
                {
                    info = liveInfo;
                }

                newSIS.Add(info);
            }

            return newSIS;
        }
    }

    /// <summary>
    /// Walk through all files referenced by the current segmentInfos and ask the Directory to sync
    /// each file, if it wasn't already. If that succeeds, then we prepare a new segments_N file but do
    /// not fully commit it.
    /// </summary>
    private void StartCommit(SegmentInfos toSync)
    {
        TestPoint("startStartCommit");
        if (Asserts.Enabled && !(pendingCommit == null))
            throw new InvalidOperationException("pendingCommit==null");
        if (tragedy.Get() != null)
        {
            throw new InvalidOperationException("this writer hit an unrecoverable error; cannot commit", tragedy.Get());
        }

        try
        {
            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "startCommit(): start");
            }

            lock (this)
            {
                if (Interlocked.Read(ref lastCommitChangeCount) > changeCount.Get())
                {
                    throw new InvalidOperationException("lastCommitChangeCount=" + lastCommitChangeCount + ",changeCount=" + changeCount);
                }

                if (Interlocked.Read(ref pendingCommitChangeCount) == Interlocked.Read(ref lastCommitChangeCount))
                {
                    if (infoStream.IsEnabled("IW"))
                    {
                        infoStream.Message("IW", "  skip startCommit(): no changes pending");
                    }

                    try
                    {
                        deleter.DecRef(filesToCommit);
                    }
                    finally
                    {
                        filesToCommit = null;
                    }

                    return;
                }

                if (infoStream.IsEnabled("IW"))
                {
                    infoStream.Message("IW", "startCommit index=" + SegString(ToLiveInfos(toSync)) + " changeCount=" + changeCount);
                }

                if (Asserts.Enabled && !FilesExist(toSync))
                    throw new InvalidOperationException("FilesExist(toSync)");
            }

            TestPoint("midStartCommit");
            bool pendingCommitSet = false;
            try
            {
                TestPoint("midStartCommit2");
                lock (this)
                {
                    if (Asserts.Enabled && !(pendingCommit == null))
                        throw new InvalidOperationException("pendingCommit==null");
                    if (Asserts.Enabled && !(segmentInfos.GetGeneration() == toSync.GetGeneration()))
                        throw new InvalidOperationException("segmentInfos.GetGeneration()==toSync.GetGeneration()");
                    // Exception here means nothing is prepared
                    // (this method unwinds everything it did on
                    // an exception)
                    toSync.PrepareCommit(directory);
                    if (infoStream.IsEnabled("IW"))
                    {
                        infoStream.Message("IW", "startCommit: wrote pending segments file \"" + IndexFileNames.FileNameFromGeneration(IndexFileNames.PENDING_SEGMENTS, "", toSync.GetGeneration()) + "\"");
                    }

                    pendingCommitSet = true;
                    pendingCommit = toSync;
                }

                // This call can take a long time -- 10s of seconds
                // or more.  We do it without syncing on this:
                ICollection<string> filesToSync;
                try
                {
                    filesToSync = toSync.Files(false);
                    directory.Sync(filesToSync);
                }
                catch (Exception)
                {
                    pendingCommitSet = false;
                    pendingCommit = null;
                    toSync.RollbackCommit(directory);
                    throw;
                }

                if (infoStream.IsEnabled("IW"))
                {
                    infoStream.Message("IW", "done all syncs: " + JavaText.Format(filesToSync));
                }

                TestPoint("midStartCommitSuccess");
            }
            catch (Exception t)
            {
                lock (this)
                {
                    if (!pendingCommitSet)
                    {
                        if (infoStream.IsEnabled("IW"))
                        {
                            infoStream.Message("IW", "hit exception committing segments file");
                        }

                        try
                        {
                            // Hit exception
                            deleter.DecRef(filesToCommit);
                        }
                        catch (Exception t1)
                        {
                            t.AddSuppressed(t1);
                        }
                        finally
                        {
                            filesToCommit = null;
                        }
                    }
                }

                throw;
            }
            finally
            {
                lock (this)
                {
                    // Have our master segmentInfos record the
                    // generations we just prepared.  We do this
                    // on error or success so we don't
                    // double-write a segments_N file.
                    segmentInfos.UpdateGeneration(toSync);
                }
            }
        }
        catch (Exception tragedy) when (tragedy.IsBad())
        {
            TragicEvent(tragedy, "startCommit");
            throw;
        }

        TestPoint("finishStartCommit");
    }

    /// <summary>
    /// If <see cref="DirectoryReader.Open(IndexWriter)"/> has been called (ie, this writer is in near
    /// real-time mode), then after a merge completes, this class can be invoked to warm the reader on
    /// the newly merged segment, before the merge commits. This is not required for near real-time
    /// search, but will reduce search latency on opening a new near real-time reader after a merge
    /// completes.
    /// </summary>
    /// <remarks><para>
    /// This API is experimental and might change in incompatible ways in the next release.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: <c>Warm(LeafReader)</c> is called before any deletes have been carried
    ///     over to the merged segment.
    /// </para></remarks>
    /// <summary>
    /// Invoked on the <see cref="LeafReader"/> for the newly merged segment, before that segment is made
    /// visible to near-real-time readers.
    /// </summary>
    public delegate void IndexReaderWarmer(LeafReader reader);

    /// <summary>
    /// <para>
    /// This method should be called on a tragic event ie. if a downstream class of the writer hits an
    /// unrecoverable exception. This method does not rethrow the tragic event exception.
    /// </para>
    /// <para>
    /// Note: This method will not close the writer but can be called from any location without
    /// respecting any lock order
    /// </para>
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public virtual void OnTragicEvent(Exception tragedy, string location)
    {
        // This is not supposed to be tragic: IW is supposed to catch this and
        // ignore, because it means we asked the merge to abort:
        if (Asserts.Enabled && !(tragedy is MergePolicy.MergeAbortedException == false))
            throw new InvalidOperationException("tragedyisMergePolicy.MergeAbortedException==false");
        // How can it be a tragedy when nothing happened?
        if (Asserts.Enabled && !(tragedy != null))
            throw new InvalidOperationException("tragedy!=null");
        try
        {
            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "hit tragic " + tragedy.GetType().GetSimpleName() + " inside " + location);
            }

            // only set it once
            this.tragedy.CompareAndSet(null, tragedy);
        }
        catch (Exception t)
        {
            tragedy.AddSuppressed(t);
        }
    }

    /// <summary>
    /// This method set the tragic exception unless it's already set and closes the writer if
    /// necessary. Note this method will not rethrow the throwable passed to it.
    /// </summary>
    private void TragicEvent(Exception tragedy, string location)
    {
        try
        {
            OnTragicEvent(tragedy, location);
        }
        finally
        {
            MaybeCloseOnTragicEvent();
        }
    }

    private void MaybeCloseOnTragicEvent()
    {
        // We cannot hold IW's lock here else it can lead to deadlock:
        if (Asserts.Enabled && !(ThreadingUtils.HoldsLock(this) == false))
            throw new InvalidOperationException("Thread.HoldsLock(this)==false");
        if (Asserts.Enabled && !(ThreadingUtils.HoldsLock(fullFlushLock) == false))
            throw new InvalidOperationException("Thread.HoldsLock(fullFlushLock)==false");
        // if we are already closed (e.g. called by rollback), this will be a no-op.
        if (this.tragedy.Get() != null && ShouldClose(false))
        {
            RollbackInternal();
        }
    }

    /// <summary>
    /// If this <c>IndexWriter</c> was closed as a side-effect of a tragic exception, e.g. disk full
    /// while flushing a new segment, this returns the root cause exception. Otherwise (no tragic
    /// exception has occurred) it returns null.
    /// </summary>
    public virtual Exception GetTragicException()
    {
        return tragedy.Get();
    }

    /// <summary>
    /// Returns <c>true</c> if this <c>IndexWriter</c> is still open.
    /// </summary>
    public virtual bool IsOpen()
    {
        return closing == false && closed == false;
    }

    // Used for testing.  Current points:
    //   startDoFlush
    //   startCommitMerge
    //   startStartCommit
    //   midStartCommit
    //   midStartCommit2
    //   midStartCommitSuccess
    //   finishStartCommit
    //   startCommitMergeDeletes
    //   startMergeInit
    //   DocumentsWriterPerThread addDocuments start
    private void TestPoint(string message)
    {
        if (enableTestPoints)
        {
            // don't enable unless you need them.
            if (Asserts.Enabled && !infoStream.IsEnabled("TP"))
                throw new InvalidOperationException("infoStream.IsEnabled(\"TP\")");
            infoStream.Message("TP", message);
        }
    }

    internal virtual bool NrtIsCurrent(SegmentInfos infos)
    {
        lock (this)
        {
            EnsureOpen();
            bool isCurrent = infos.GetVersion() == segmentInfos.GetVersion() && docWriter.AnyChanges() == false && bufferedUpdatesStream.Any() == false && readerPool.AnyDocValuesChanges() == false;
            if (infoStream.IsEnabled("IW"))
            {
                if (isCurrent == false)
                {
                    infoStream.Message("IW", "nrtIsCurrent: infoVersion matches: " + (infos.GetVersion() == segmentInfos.GetVersion()) + "; DW changes: " + docWriter.AnyChanges() + "; BD changes: " + bufferedUpdatesStream.Any());
                }
            }

            return isCurrent;
        }
    }

    internal virtual bool IsClosed()
    {
        lock (this)
        {
            return closed;
        }
    }

    internal virtual bool IsDeleterClosed()
    {
        return deleter.IsClosed();
    }

    /// <summary>
    /// <para>
    /// Expert: remove any index files that are no longer used.
    /// </para>
    /// <para>
    /// IndexWriter normally deletes unused files itself, during indexing. However, on Windows,
    /// which disallows deletion of open files, if there is a reader open on the index then those files
    /// cannot be deleted. This is fine, because IndexWriter will periodically retry the deletion.
    /// </para>
    /// <para>
    /// However, IndexWriter doesn't try that often: only on open, close, flushing a new segment,
    /// and finishing a merge. If you don't do any of these actions with your IndexWriter, you'll see
    /// the unused files linger. If that's a problem, call this method to delete them (once you've
    /// closed the open readers that were preventing their deletion).
    /// </para>
    /// <para>
    /// In addition, you can call this method to delete unreferenced index commits. This might be
    /// useful if you are using an <see cref="IndexDeletionPolicy"/> which holds onto index commits until
    /// some criteria are met, but those commits are no longer needed. Otherwise, those commits will be
    /// deleted the next time commit() is called.
    /// </para>
    /// </summary>
    public virtual void DeleteUnusedFiles()
    {
        lock (this)
        {
            // TODO: should we remove this method now that it's the Directory's job to retry deletions?
            // Except, for the super expert IDP use case
            // it's still needed?
            EnsureOpen(false);
            deleter.RevisitPolicy();
        }
    }

    /// <summary>
    /// NOTE: this method creates a compound file for all files returned by info.files(). While,
    /// generally, this may include separate norms and deletion files, this SegmentInfo must not
    /// reference such files when this method is called, because they are not allowed within a compound
    /// file.
    /// </summary>
    internal static void CreateCompoundFile(InfoStream infoStream, TrackingDirectoryWrapper directory, SegmentInfo info, IOContext context, IOConsumer<ICollection<string>> deleteFiles)
    {
        // maybe this check is not needed, but why take the risk?
        if (!directory.GetCreatedFiles().IsEmpty())
        {
            throw new InvalidOperationException("pass a clean trackingdir for CFS creation");
        }

        if (infoStream.IsEnabled("IW"))
        {
            infoStream.Message("IW", "create compound file");
        }

        // Now merge all added files
        try
        {
            info.GetCodec().CompoundFormat().Write(directory, info, context);
        }
        catch (Exception)
        {
            // Safe: these files must exist
            deleteFiles(directory.GetCreatedFiles());
            throw;
        }

        // Replace all previous files with the CFS/CFE files:
        info.SetFiles(new HashSet<string>(directory.GetCreatedFiles()));
    }

    /// <summary>
    /// Tries to delete the given files if unreferenced
    /// </summary>
    /// <param name="files">the files to delete</param>
    /// <exception cref="IOException">if an <see cref="IOException"/> occurs</exception>
    /// <seealso cref="IndexFileDeleter.DeleteNewFiles(ICollection{string})"/>
    private void DeleteNewFiles(ICollection<string> files)
    {
        lock (this)
        {
            deleter.DeleteNewFiles(files);
        }
    }

    /// <summary>
    /// Cleans up residuals from a segment that could not be entirely flushed due to an error
    /// </summary>
    private void FlushFailed(SegmentInfo info)
    {
        lock (this)
        {
            // TODO: this really should be a tragic
            ICollection<string> files;
            try
            {
                files = info.Files();
            }
            catch (InvalidOperationException)
            {
                // OK
                files = null;
            }

            if (files != null)
            {
                deleter.DeleteNewFiles(files);
            }
        }
    }

    /// <summary>
    /// Publishes the flushed segment, segment-private deletes (if any) and its associated global
    /// delete (if present) to IndexWriter. The actual publishing operation is synced on <c>IW -&gt; BDS</c> so that the <see cref="SegmentInfo"/>'s delete generation is always
    /// GlobalPacket_deleteGeneration + 1
    /// </summary>
    /// <param name="forced">if <c>true</c> this call will block on the ticket queue if the lock is held
    ///     by another thread. if <c>false</c> the call will try to acquire the queue lock and
    ///     exits if it's held by another thread.</param>
    private void PublishFlushedSegments(bool forced)
    {
        docWriter.PurgeFlushTickets(forced, (IOConsumer<DocumentsWriterFlushQueue.FlushTicket>)((ticket) =>
        {
            DocumentsWriterPerThread.FlushedSegment newSegment = ticket.GetFlushedSegment();
            FrozenBufferedUpdates bufferedUpdates = ticket.GetFrozenUpdates();
            ticket.MarkPublished();
            if (newSegment == null)
            {
                // this is a flushed global deletes package - not a segments
                if (bufferedUpdates != null && bufferedUpdates.Any())
                {
                    // TODO why can this be null?
                    PublishFrozenUpdates(bufferedUpdates);
                    if (infoStream.IsEnabled("IW"))
                    {
                        infoStream.Message("IW", "flush: push buffered updates: " + bufferedUpdates);
                    }
                }
            }
            else
            {
                if (Asserts.Enabled && !(newSegment.segmentInfo != null))
                    throw new InvalidOperationException("newSegment.segmentInfo!=null");
                if (infoStream.IsEnabled("IW"))
                {
                    infoStream.Message("IW", "publishFlushedSegment seg-private updates=" + newSegment.segmentUpdates);
                }

                if (newSegment.segmentUpdates != null && infoStream.IsEnabled("DW"))
                {
                    infoStream.Message("IW", "flush: push buffered seg private updates: " + newSegment.segmentUpdates);
                }

                // now publish!
                PublishFlushedSegment(newSegment.segmentInfo, newSegment.fieldInfos, newSegment.segmentUpdates, bufferedUpdates, newSegment.sortMap);
            }
        }));
    }

    /// <summary>
    /// Record that the files referenced by this <see cref="SegmentInfos"/> are still in use.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public virtual void IncRefDeleter(SegmentInfos segmentInfos)
    {
        lock (this)
        {
            EnsureOpen();
            deleter.IncRef(segmentInfos, false);
            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "incRefDeleter for NRT reader version=" + segmentInfos.GetVersion() + " segments=" + SegString(segmentInfos));
            }
        }
    }

    /// <summary>
    /// Record that the files referenced by this <see cref="SegmentInfos"/> are no longer in use. Only call
    /// this if you are sure you previously called <see cref="IncRefDeleter"/>.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public virtual void DecRefDeleter(SegmentInfos segmentInfos)
    {
        lock (this)
        {
            EnsureOpen();
            deleter.DecRef(segmentInfos);
            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "decRefDeleter for NRT reader version=" + segmentInfos.GetVersion() + " segments=" + SegString(segmentInfos));
            }
        }
    }

    /// <summary>
    /// Processes all events and might trigger a merge if the given seqNo is negative
    /// </summary>
    /// <param name = "seqNo">if the seqNo is less than 0 this method will process events otherwise it's a
    ///     no-op.</param>
    /// <returns>the given seqId inverted if negative.</returns>
    private long MaybeProcessEvents(long seqNo)
    {
        if (seqNo < 0)
        {
            seqNo = -seqNo;
            ProcessEvents(true);
        }

        return seqNo;
    }

    private void ProcessEvents(bool triggerMerge)
    {
        if (tragedy.Get() == null)
        {
            eventQueue.ProcessEvents();
        }

        if (triggerMerge)
        {
            MaybeMerge(GetConfig().GetMergePolicy(), MergeTrigger.SEGMENT_FLUSH, UNBOUNDED_MAX_MERGE_SEGMENTS);
        }
    }

    /// <summary>
    /// Anything that will add N docs to the index should reserve first to make sure it's allowed. This
    /// will throw <c>IllegalArgumentException</c> if it's not allowed.
    /// </summary>
    private void ReserveDocs(long addedNumDocs)
    {
        if (Asserts.Enabled && !(addedNumDocs >= 0))
            throw new InvalidOperationException("addedNumDocs>=0");
        if (AdjustPendingNumDocs(addedNumDocs) > actualMaxDocs)
        {
            // Reserve failed: put the docs back and throw exc:
            AdjustPendingNumDocs(-addedNumDocs);
            TooManyDocs(addedNumDocs);
        }
    }

    /// <summary>
    /// Does a best-effort check, that the current index would accept this many additional docs, but
    /// does not actually reserve them.
    /// </summary>
    /// <exception cref="ArgumentException">if there would be too many docs</exception>
    private void TestReserveDocs(long addedNumDocs)
    {
        if (Asserts.Enabled && !(addedNumDocs >= 0))
            throw new InvalidOperationException("addedNumDocs>=0");
        if (pendingNumDocs.Get() + addedNumDocs > actualMaxDocs)
        {
            TooManyDocs(addedNumDocs);
        }
    }

    private void TooManyDocs(long addedNumDocs)
    {
        if (Asserts.Enabled && !(addedNumDocs >= 0))
            throw new InvalidOperationException("addedNumDocs>=0");
        throw new ArgumentException("number of documents in the index cannot exceed " + actualMaxDocs + " (current document count is " + pendingNumDocs.Get() + "; added numDocs is " + addedNumDocs + ")");
    }

    /// <summary>
    /// Returns the number of documents in the index including documents are being added (i.e.,
    /// reserved).
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual long GetPendingNumDocs()
    {
        return pendingNumDocs.Get();
    }

    /// <summary>
    /// Returns the highest sequence number across all completed
    /// operations, or 0 if no operations have finished yet. Still in-flight operations (in other
    /// threads) are not counted until they finish.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual long GetMaxCompletedSequenceNumber()
    {
        EnsureOpen();
        return docWriter.GetMaxCompletedSequenceNumber();
    }

    private long AdjustPendingNumDocs(long numDocs)
    {
        long count = pendingNumDocs.AddAndGet(numDocs);
        if (Asserts.Enabled && !(count >= 0))
            throw new InvalidOperationException("pendingNumDocs is negative: " + count);
        return count;
    }

    internal bool IsFullyDeleted(ReadersAndUpdates readersAndUpdates)
    {
        if (readersAndUpdates.IsFullyDeleted())
        {
            if (Asserts.Enabled && !ThreadingUtils.HoldsLock(this))
                throw new InvalidOperationException("Thread.HoldsLock(this)");
            return readersAndUpdates.KeepFullyDeletedSegment(config.GetMergePolicy()) == false;
        }

        return false;
    }

    /// <summary>
    /// Returns the number of deletes a merge would claim back if the given segment is merged.
    /// </summary>
    /// <param name="info">the segment to get the number of deletes for</param>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    /// <seealso cref="MergePolicy.NumDeletesToMerge(SegmentCommitInfo, int, IOSupplier{CodecReader})"/>
    public int NumDeletesToMerge(SegmentCommitInfo info)
    {
        EnsureOpen(false);
        Validate(info);
        MergePolicy mergePolicy = config.GetMergePolicy();
        ReadersAndUpdates rld = GetPooledInstance(info, false);
        int numDeletesToMerge;
        if (rld != null)
        {
            numDeletesToMerge = rld.NumDeletesToMerge(mergePolicy);
        }
        else
        {
            // if we don't have a pooled instance let's just return the hard deletes, this is safe!
            numDeletesToMerge = info.GetDelCount();
        }

        if (Asserts.Enabled && !(numDeletesToMerge <= info.info.MaxDoc()))
            throw new InvalidOperationException("numDeletesToMerge: " + numDeletesToMerge + " > maxDoc: " + info.info.MaxDoc());
        return numDeletesToMerge;
    }

    internal virtual void Release(ReadersAndUpdates readersAndUpdates)
    {
        Release(readersAndUpdates, true);
    }

    private void Release(ReadersAndUpdates readersAndUpdates, bool assertLiveInfo)
    {
        if (Asserts.Enabled && !ThreadingUtils.HoldsLock(this))
            throw new InvalidOperationException("Thread.HoldsLock(this)");
        if (readerPool.Release(readersAndUpdates, assertLiveInfo))
        {
            // if we write anything here we have to hold the lock otherwise IDF will delete files
            // underneath us
            if (Asserts.Enabled && !ThreadingUtils.HoldsLock(this))
                throw new InvalidOperationException("Thread.HoldsLock(this)");
            CheckpointNoSIS();
        }
    }

    internal virtual ReadersAndUpdates GetPooledInstance(SegmentCommitInfo info, bool create)
    {
        EnsureOpen(false);
        return readerPool.Get(info, create);
    }

    // FrozenBufferedUpdates
    /// <summary>
    /// Translates a frozen packet of delete term/query, or doc values updates, into their actual
    /// docIDs in the index, and applies the change. This is a heavy operation and is done concurrently
    /// by incoming indexing threads. This method will return immediately without blocking if another
    /// thread is currently applying the package. In order to ensure the packet has been applied,
    /// <see cref="IndexWriter.ForceApply(FrozenBufferedUpdates)"/> must be called.
    /// </summary>
    internal bool TryApply(FrozenBufferedUpdates updates)
    {
        if (updates.TryLock())
        {
            try
            {
                ForceApply(updates);
                return true;
            }
            finally
            {
                updates.Unlock();
            }
        }

        return false;
    }

    /// <summary>
    /// Translates a frozen packet of delete term/query, or doc values updates, into their actual
    /// docIDs in the index, and applies the change. This is a heavy operation and is done concurrently
    /// by incoming indexing threads.
    /// </summary>
    internal void ForceApply(FrozenBufferedUpdates updates)
    {
        updates.Lock();
        try
        {
            if (updates.IsApplied())
            {
                // already done
                return;
            }

            long startNS = JavaSystem.NanoTime();
            if (Asserts.Enabled && !updates.Any())
                throw new InvalidOperationException("updates.Any()");
            HashSet<SegmentCommitInfo> seenSegments = new HashSet<SegmentCommitInfo>();
            int iter = 0;
            int totalSegmentCount = 0;
            long totalDelCount = 0;
            bool finished = false;
            // Optimistic concurrency: assume we are free to resolve the deletes against all current
            // segments in the index, despite that
            // concurrent merges are running.  Once we are done, we check to see if a merge completed
            // while we were running.  If so, we must retry
            // resolving against the newly merged segment(s).  Eventually no merge finishes while we were
            // running and we are done.
            while (true)
            {
                string messagePrefix;
                if (iter == 0)
                {
                    messagePrefix = "";
                }
                else
                {
                    messagePrefix = "iter " + iter;
                }

                long iterStartNS = JavaSystem.NanoTime();
                long mergeGenStart = mergeFinishedGen.Get();
                HashSet<string> delFiles = new HashSet<string>();
                BufferedUpdatesStream.SegmentState[] segStates;
                lock (this)
                {
                    IList<SegmentCommitInfo> infos = GetInfosToApply(updates);
                    if (infos == null)
                    {
                        break;
                    }

                    foreach (SegmentCommitInfo info in infos)
                    {
                        delFiles.AddAll(info.Files());
                    }

                    // Must open while holding IW lock so that e.g. segments are not merged
                    // away, dropped from 100% deletions, etc., before we can open the readers
                    segStates = OpenSegmentStates(infos, seenSegments, updates.DelGen());
                    if (segStates.Length == 0)
                    {
                        if (infoStream.IsEnabled("BD"))
                        {
                            infoStream.Message("BD", "packet matches no segments");
                        }

                        break;
                    }

                    if (infoStream.IsEnabled("BD"))
                    {
                        infoStream.Message("BD", String.Format(Locale.ROOT, messagePrefix + "now apply del packet ({0}) to {1} segments, mergeGen {2}", this, segStates.Length, mergeGenStart));
                    }

                    totalSegmentCount += segStates.Length;
                    // Important, else IFD may try to delete our files while we are still using them,
                    // if e.g. a merge finishes on some of the segments we are resolving on:
                    deleter.IncRef(delFiles);
                }

                long delCount;
                try
                {
                    // don't hold IW monitor lock here so threads are free concurrently resolve
                    // deletes/updates:
                    delCount = updates.Apply(segStates);
                }
                catch (Exception)
                {
                    FinishApply(segStates, false, delFiles);
                    throw;
                }

                FinishApply(segStates, true, delFiles);
                // Since we just resolved some more deletes/updates, now is a good time to write them:
                WriteSomeDocValuesUpdates();
                // It's OK to add this here, even if the while loop retries, because delCount only includes
                // newly
                // deleted documents, on the segments we didn't already do in previous iterations:
                totalDelCount += delCount;
                if (infoStream.IsEnabled("BD"))
                {
                    infoStream.Message("BD", String.Format(Locale.ROOT, messagePrefix + "done inner apply del packet ({0}) to {1} segments; {2} new deletes/updates; took {3:F3} sec", this, segStates.Length, delCount, (JavaSystem.NanoTime() - iterStartNS) / (double)TimeUnit.SECONDS.ToNanos(1)));
                }

                if (updates.privateSegment != null)
                {
                    break;
                }

                // Must sync on writer here so that IW.mergeCommit is not running concurrently, so that if
                // we exit, we know mergeCommit will succeed
                // in pulling all our delGens into a merge:
                lock (this)
                {
                    long mergeGenCur = mergeFinishedGen.Get();
                    if (mergeGenCur == mergeGenStart)
                    {
                        // Must do this while still holding IW lock else a merge could finish and skip carrying
                        // over our updates:
                        // Record that this packet is finished:
                        bufferedUpdatesStream.Finished(updates);
                        finished = true;
                        // No merge finished while we were applying, so we are done!
                        break;
                    }
                }

                if (infoStream.IsEnabled("BD"))
                {
                    infoStream.Message("BD", messagePrefix + "concurrent merges finished; move to next iter");
                }

                iter++;
            }

            if (finished == false)
            {
                // Record that this packet is finished:
                bufferedUpdatesStream.Finished(updates);
            }

            if (infoStream.IsEnabled("BD"))
            {
                string message = String.Format(Locale.ROOT, "done apply del packet ({0}) to {1} segments; {2} new deletes/updates; took {3:F3} sec", this, totalSegmentCount, totalDelCount, (JavaSystem.NanoTime() - startNS) / (double)TimeUnit.SECONDS.ToNanos(1));
                if (iter > 0)
                {
                    message += "; " + (iter + 1) + " iters due to concurrent merges";
                }

                message += "; " + bufferedUpdatesStream.GetPendingUpdatesCount() + " packets remain";
                infoStream.Message("BD", message);
            }
        }
        finally
        {
            updates.Unlock();
        }
    }

    /// <summary>
    /// Returns the <see cref="SegmentCommitInfo"/> that this packet is supposed to apply its deletes to, or
    /// null if the private segment was already merged away.
    /// </summary>
    private IList<SegmentCommitInfo> GetInfosToApply(FrozenBufferedUpdates updates)
    {
        lock (this)
        {
            IList<SegmentCommitInfo> infos;
            if (updates.privateSegment != null)
            {
                if (segmentInfos.Contains(updates.privateSegment))
                {
                    infos = Collections.SingletonList(updates.privateSegment);
                }
                else
                {
                    if (infoStream.IsEnabled("BD"))
                    {
                        infoStream.Message("BD", "private segment already gone; skip processing updates");
                    }

                    infos = null;
                }
            }
            else
            {
                infos = segmentInfos.AsList();
            }

            return infos;
        }
    }

    private void FinishApply(BufferedUpdatesStream.SegmentState[] segStates, bool success, HashSet<string> delFiles)
    {
        lock (this)
        {
            BufferedUpdatesStream.ApplyDeletesResult result;
            try
            {
                result = CloseSegmentStates(segStates, success);
            }
            finally
            {
                // Matches the incRef we did above, but we must do the decRef after closing segment states
                // else
                // IFD can't delete still-open files
                deleter.DecRef(delFiles);
            }

            if (result.anyDeletes)
            {
                maybeMerge.Set(true);
                Checkpoint();
            }

            if (result.allDeleted != null)
            {
                if (infoStream.IsEnabled("IW"))
                {
                    infoStream.Message("IW", "drop 100% deleted segments: " + SegString(result.allDeleted));
                }

                foreach (SegmentCommitInfo info in result.allDeleted)
                {
                    DropDeletedSegment(info);
                }

                Checkpoint();
            }
        }
    }

    /// <summary>
    /// Close segment states previously opened with openSegmentStates.
    /// </summary>
    private BufferedUpdatesStream.ApplyDeletesResult CloseSegmentStates(BufferedUpdatesStream.SegmentState[] segStates, bool success)
    {
        IList<SegmentCommitInfo> allDeleted = null;
        long totDelCount = 0;
        try
        {
            foreach (BufferedUpdatesStream.SegmentState segState in segStates)
            {
                if (success)
                {
                    totDelCount += segState.rld.GetDelCount() - segState.startDelCount;
                    int fullDelCount = segState.rld.GetDelCount();
                    if (Asserts.Enabled && !(fullDelCount <= segState.rld.info.info.MaxDoc()))
                        throw new InvalidOperationException(fullDelCount + " > " + segState.rld.info.info.MaxDoc());
                    if (segState.rld.IsFullyDeleted() && GetConfig().GetMergePolicy().KeepFullyDeletedSegment(() => segState.reader) == false)
                    {
                        if (allDeleted == null)
                        {
                            allDeleted = new List<SegmentCommitInfo>();
                        }

                        allDeleted.Add(segState.reader.GetOriginalSegmentInfo());
                    }
                }
            }
        }
        finally
        {
            IOUtils.Dispose(segStates);
        }

        if (infoStream.IsEnabled("BD"))
        {
            infoStream.Message("BD", "closeSegmentStates: " + totDelCount + " new deleted documents; pool " + bufferedUpdatesStream.GetPendingUpdatesCount() + " packets; bytesUsed=" + readerPool.RamBytesUsed());
        }

        return new BufferedUpdatesStream.ApplyDeletesResult(totDelCount > 0, allDeleted);
    }

    /// <summary>
    /// Opens SegmentReader and inits SegmentState for each segment.
    /// </summary>
    private BufferedUpdatesStream.SegmentState[] OpenSegmentStates(IList<SegmentCommitInfo> infos, HashSet<SegmentCommitInfo> alreadySeenSegments, long delGen)
    {
        IList<BufferedUpdatesStream.SegmentState> segStates = new List<BufferedUpdatesStream.SegmentState>();
        try
        {
            foreach (SegmentCommitInfo info in infos)
            {
                if (info.GetBufferedDeletesGen() <= delGen && alreadySeenSegments.Contains(info) == false)
                {
                    segStates.Add(new BufferedUpdatesStream.SegmentState(GetPooledInstance(info, true), this.Release, info));
                    alreadySeenSegments.Add(info);
                }
            }
        }
        catch (Exception t)
        {
            try
            {
                IOUtils.Dispose(segStates);
            }
            catch (Exception t1)
            {
                t.AddSuppressed(t1);
            }

            throw;
        }

        return segStates.ToArray();
    }

    /// <summary>
    /// Tests should override this to enable test points. Default is <c>false</c>.
    /// </summary>
    protected virtual bool IsEnableTestPoints()
    {
        return false;
    }

    private void Validate(SegmentCommitInfo info)
    {
        if (info.info.dir != directoryOrig)
        {
            throw new ArgumentException("SegmentCommitInfo must be from the same directory");
        }
    }

    /// <summary>
    /// Tests should use this method to snapshot the current segmentInfos to have a consistent view
    /// </summary>
    internal SegmentInfos CloneSegmentInfos()
    {
        lock (this)
        {
            return segmentInfos.Clone();
        }
    }

    /// <summary>
    /// Returns accurate <see cref="DocStats"/> for this writer. The numDoc for instance can change after
    /// maxDoc is fetched that causes numDocs to be greater than maxDoc which makes it hard to get
    /// accurate document stats from IndexWriter.
    /// </summary>
    public virtual DocStats GetDocStats()
    {
        lock (this)
        {
            EnsureOpen();
            int numDocs = docWriter.GetNumDocs();
            int maxDoc = numDocs;
            foreach (SegmentCommitInfo info in segmentInfos)
            {
                maxDoc += info.info.MaxDoc();
                numDocs += info.info.MaxDoc() - NumDeletedDocs(info);
            }

            if (Asserts.Enabled && !(maxDoc >= numDocs))
                throw new InvalidOperationException("maxDoc is less than numDocs: " + maxDoc + " < " + numDocs);
            return new DocStats(maxDoc, numDocs);
        }
    }

    /// <summary>
    /// DocStats for this index
    /// </summary>
    public sealed class DocStats
    {
        /// <summary>
        /// The total number of docs in this index, counting docs not yet flushed (still in the RAM
        /// buffer), and also counting deleted docs. <b>NOTE:</b> buffered deletions are not counted. If
        /// you really need these to be counted you should call <see cref="IndexWriter.Commit()"/> first.
        /// </summary>
        public readonly int maxDoc;
        /// <summary>
        /// The total number of docs in this index, counting docs not yet flushed (still in the RAM
        /// buffer), but not counting deleted docs.
        /// </summary>
        public readonly int numDocs;
        internal DocStats(int maxDoc, int numDocs)
        {
            this.maxDoc = maxDoc;
            this.numDocs = numDocs;
        }
    }

    private record IndexWriterMergeSource(IndexWriter writer) : MergeScheduler.MergeSource
    {
        public virtual MergePolicy.OneMerge GetNextMerge()
        {
            MergePolicy.OneMerge nextMerge = writer.GetNextMerge();
            if (nextMerge != null)
            {
                if (writer.mergeScheduler.Verbose())
                {
                    writer.mergeScheduler.Message("  checked out merge " + writer.SegString(nextMerge.segments));
                }
            }

            return nextMerge;
        }

        public virtual void OnMergeFinished(MergePolicy.OneMerge merge)
        {
            writer.MergeFinish(merge);
        }

        public virtual bool HasPendingMerges()
        {
            return writer.HasPendingMerges();
        }

        public virtual void Merge(MergePolicy.OneMerge merge)
        {
            if (Asserts.Enabled && !(ThreadingUtils.HoldsLock(writer) == false))
                throw new InvalidOperationException("Thread.HoldsLock(writer)==false");
            writer.Merge(merge);
        }

        public override string ToString()
        {
            return writer.SegString();
        }
    }

    private class Merges
    {
        private bool mergesEnabled = true;
        public Merges(IndexWriter pclass)
        {
            this.pclass = pclass;
        }

        internal virtual bool AreEnabled()
        {
            if (Asserts.Enabled && !ThreadingUtils.HoldsLock(this.pclass))
                throw new InvalidOperationException("Thread.HoldsLock(this)");
            return mergesEnabled;
        }

        internal virtual void Disable()
        {
            if (Asserts.Enabled && !ThreadingUtils.HoldsLock(this.pclass))
                throw new InvalidOperationException("Thread.HoldsLock(this)");
            mergesEnabled = false;
        }

        internal virtual void Enable()
        {
            this.pclass.EnsureOpen();
            if (Asserts.Enabled && !ThreadingUtils.HoldsLock(this.pclass))
                throw new InvalidOperationException("Thread.HoldsLock(this)");
            mergesEnabled = true;
        }

        private readonly IndexWriter pclass;
    }

    static IndexWriter()
    {
        TestSecrets.SetIndexWriterAccess(new AnonymousIndexWriterAccess());
        // Piggyback general package-scope accessors.
        TestSecrets.SetIndexPackageAccess(new AnonymousIndexPackageAccess());
    }

    private sealed class AnonymousIndexWriterAccess : IndexWriterAccess
    {
        public string SegString(IndexWriter iw)
        {
            return iw.SegString();
        }

        public int GetSegmentCount(IndexWriter iw)
        {
            return iw.GetSegmentCount();
        }

        public bool IsClosed(IndexWriter iw)
        {
            return iw.IsClosed();
        }

        public DirectoryReader GetReader(IndexWriter iw, bool applyDeletions, bool writeAllDeletes)
        {
            return iw.GetReader(applyDeletions, writeAllDeletes);
        }

        public int GetDocWriterThreadPoolSize(IndexWriter iw)
        {
            return iw.docWriter.perThreadPool.Count();
        }

        public bool IsDeleterClosed(IndexWriter iw)
        {
            return iw.IsDeleterClosed();
        }

        public SegmentCommitInfo NewestSegment(IndexWriter iw)
        {
            return iw.NewestSegment();
        }
    }

    private sealed class AnonymousFieldInfosBuilder : IndexPackageAccess.FieldInfosBuilder
    {
        private readonly FieldInfos.Builder builder;
        public IndexPackageAccess.FieldInfosBuilder Add(FieldInfo fi)
        {
            builder.Add(fi);
            return this;
        }

        public FieldInfos Finish()
        {
            return builder.Finish();
        }

        public AnonymousFieldInfosBuilder(string softDeletesFieldName, string parentFieldName)
        {
            builder = new FieldInfos.Builder(new FieldInfos.FieldNumbers(softDeletesFieldName, parentFieldName));
        }
    }

    private sealed class AnonymousIndexPackageAccess : IndexPackageAccess
    {
        public IndexReader.CacheKey NewCacheKey()
        {
            return new IndexReader.CacheKey();
        }

        public void SetIndexWriterMaxDocs(int limit)
        {
            IndexWriter.SetMaxDocs(limit);
        }

        public IndexPackageAccess.FieldInfosBuilder NewFieldInfosBuilder(string softDeletesFieldName, string parentFieldName)
        {
            return new AnonymousFieldInfosBuilder(softDeletesFieldName, parentFieldName);
        }

        public void CheckImpacts(Impacts impacts, int max)
        {
            CheckIndex.CheckImpacts(impacts, max);
        }
    }
}
