using Lucene.Analysis;
using Lucene.Codecs;
using static Lucene.Index.IndexWriter;
using static Lucene.Index.IndexWriterConfig;
using Lucene.Search;
using Lucene.Search.Similarities;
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
public class LiveIndexWriterConfig
{
    private readonly Analyzer analyzer;
    private volatile int maxBufferedDocs;
    private /*volatile*/ double ramBufferSizeMB;
    private volatile Lucene.Index.IndexWriter.IndexReaderWarmer mergedSegmentWarmer;
    // modified by IndexWriterConfig
    /// <summary>
    /// {@link IndexDeletionPolicy} controlling when commit points are deleted.
    /// </summary>
    protected volatile IndexDeletionPolicy delPolicy;
    /// <summary>
    /// {@link IndexCommit} that {@link IndexWriter} is opened on.
    /// </summary>
    protected volatile IndexCommit commit;
    /// <summary>
    /// {@link OpenMode} that {@link IndexWriter} is opened with.
    /// </summary>
    protected volatile Lucene.Index.IndexWriterConfig.OpenMode openMode;
    /// <summary>
    /// Compatibility version to use for this index.
    /// </summary>
    protected int createdVersionMajor = Util.Version.LATEST.major;
    /// <summary>
    /// {@link Similarity} to use when encoding norms.
    /// </summary>
    protected volatile Similarity similarity;
    /// <summary>
    /// {@link MergeScheduler} to use for running merges.
    /// </summary>
    protected volatile MergeScheduler mergeScheduler;
    /// <summary>
    /// {@link Codec} used to write new segments.
    /// </summary>
    protected volatile Codec codec;
    /// <summary>
    /// {@link InfoStream} for debugging messages.
    /// </summary>
    protected volatile InfoStream infoStream;
    /// <summary>
    /// {@link MergePolicy} for selecting merges.
    /// </summary>
    internal volatile MergePolicy mergePolicy;
    /// <summary>
    /// True if readers should be pooled.
    /// </summary>
    protected volatile bool readerPooling;
    /// <summary>
    /// {@link FlushPolicy} to control when segments are flushed.
    /// </summary>
    internal volatile FlushPolicy flushPolicy;
    /// <summary>
    /// Sets the hard upper bound on RAM usage for a single segment, after which the segment is forced
    /// to flush.
    /// </summary>
    protected volatile int perThreadHardLimitMB;
    /// <summary>
    /// True if segment flushes should use compound file format
    /// </summary>
    protected volatile bool useCompoundFile;
    /// <summary>
    /// True if calls to {@link IndexWriter#close()} should first do a commit.
    /// </summary>
    protected bool commitOnClose = IndexWriterConfig.DEFAULT_COMMIT_ON_CLOSE;
    /// <summary>
    /// Maximum number of sparse doc-values overlays a field keeps before they are folded into one;
    /// {@code 0} disables the feature. See {@link IndexWriterConfig#setMaxDocValuesOverlays}.
    /// </summary>
    protected int maxDocValuesOverlays;

    /// <summary>
    /// The sort order to use to write merged segments.
    /// </summary>
    protected Sort indexSort = null;
    /// <summary>
    /// The comparator for sorting leaf readers.
    /// </summary>
    protected IComparer<LeafReader> leafSorter;
    /// <summary>
    /// The field names involved in the index sort
    /// </summary>
    protected ISet<string> indexSortFields = Collections.EmptySet<string>();
    /// <summary>
    /// parent document field
    /// </summary>
    protected string parentField = null;
    /// <summary>
    /// if an indexing thread should check for pending flushes on update in order to help out on a full
    /// flush
    /// </summary>
    internal volatile bool checkPendingFlushOnUpdate = true;
    /// <summary>
    /// soft deletes field
    /// </summary>
    internal string softDeletesField = null;
    /// <summary>
    /// Amount of time to wait for merges returned by MergePolicy.findFullFlushMerges(...)
    /// </summary>
    protected /*volatile*/ long maxFullFlushMergeWaitMillis;
    /// <summary>
    /// The IndexWriter event listener to record key events *
    /// </summary>
    protected IndexWriterEventListener eventListener;
    // used by IndexWriterConfig
    internal LiveIndexWriterConfig(Analyzer analyzer)
    {
        this.analyzer = analyzer;
        Volatile.Write(ref ramBufferSizeMB, IndexWriterConfig.DEFAULT_RAM_BUFFER_SIZE_MB);
        maxBufferedDocs = IndexWriterConfig.DEFAULT_MAX_BUFFERED_DOCS;
        mergedSegmentWarmer = null;
        delPolicy = new KeepOnlyLastCommitDeletionPolicy();
        commit = null;
        useCompoundFile = IndexWriterConfig.DEFAULT_USE_COMPOUND_FILE_SYSTEM;
        openMode = OpenMode.CREATE_OR_APPEND;
        similarity = IndexSearcher.GetDefaultSimilarity();
        mergeScheduler = new ConcurrentMergeScheduler();
        codec = Codec.GetDefault();
        if (codec == null)
        {
            throw new NullReferenceException();
        }

        infoStream = InfoStream.GetDefault();
        mergePolicy = new TieredMergePolicy();
        flushPolicy = new FlushByRamOrCountsPolicy();
        readerPooling = IndexWriterConfig.DEFAULT_READER_POOLING;
        maxDocValuesOverlays = IndexWriterConfig.DEFAULT_MAX_DOC_VALUES_OVERLAYS;
        perThreadHardLimitMB = IndexWriterConfig.DEFAULT_RAM_PER_THREAD_HARD_LIMIT_MB;
        Interlocked.Exchange(ref maxFullFlushMergeWaitMillis, IndexWriterConfig.DEFAULT_MAX_FULL_FLUSH_MERGE_WAIT_MILLIS);
        eventListener = IndexWriterEventListener.NO_OP_LISTENER;
    }

    /// <summary>
    /// Returns the default analyzer to use for indexing documents.
    /// </summary>
    public virtual Analyzer GetAnalyzer()
    {
        return analyzer;
    }

    /// <summary>
    /// Determines the amount of RAM that may be used for buffering added documents and deletions
    /// before they are flushed to the Directory. Generally for faster indexing performance it's best
    /// to flush by RAM usage instead of document count and use as large a RAM buffer as you can.
    /// 
    /// <p>When this is set, the writer will flush whenever buffered documents and deletions use this
    /// much RAM. Pass in {@link IndexWriterConfig#DISABLE_AUTO_FLUSH} to prevent triggering a flush
    /// due to RAM usage. Note that if flushing by document count is also enabled, then the flush will
    /// be triggered by whichever comes first.
    /// 
    /// <p>The maximum RAM limit is inherently determined by the JVMs available memory. Yet, an {@link
    /// IndexWriter} session can consume a significantly larger amount of memory than the given RAM
    /// limit since this limit is just an indicator when to flush memory resident documents to the
    /// Directory. Flushes are likely to happen concurrently while other threads adding documents to
    /// the writer. For application stability the available memory in the JVM should be significantly
    /// larger than the RAM buffer used for indexing.
    /// 
    /// <p><b>NOTE</b>: the account of RAM usage for pending deletions is only approximate.
    /// Specifically, if you delete by Query, Lucene currently has no way to measure the RAM usage of
    /// individual Queries so the accounting will under-estimate and you should compensate by either
    /// calling commit() or refresh() periodically yourself.
    /// 
    /// <p><b>NOTE</b>: It's not guaranteed that all memory resident documents are flushed once this
    /// limit is exceeded. Depending on the configured {@link FlushPolicy} only a subset of the
    /// buffered documents are flushed and therefore only parts of the RAM buffer is released.
    /// 
    /// <p>The default value is {@link IndexWriterConfig#DEFAULT_RAM_BUFFER_SIZE_MB}.
    /// 
    /// <p>Takes effect immediately, but only the next time a document is added, updated or deleted.
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if ramBufferSize is enabled but non-positive, or it disables
    ///     ramBufferSize when maxBufferedDocs is already disabled</exception>
    /// <remarks>@seeIndexWriterConfig#setRAMPerThreadHardLimitMB(int)</remarks>
    public virtual LiveIndexWriterConfig SetRAMBufferSizeMB(double ramBufferSizeMB)
    {
        lock (this)
        {
            if (ramBufferSizeMB != IndexWriterConfig.DISABLE_AUTO_FLUSH && ramBufferSizeMB <= 0.0)
            {
                throw new ArgumentException("ramBufferSize should be > 0.0 MB when enabled");
            }

            if (ramBufferSizeMB == IndexWriterConfig.DISABLE_AUTO_FLUSH && maxBufferedDocs == IndexWriterConfig.DISABLE_AUTO_FLUSH)
            {
                throw new ArgumentException("at least one of ramBufferSize and maxBufferedDocs must be enabled");
            }

            Volatile.Write(ref this.ramBufferSizeMB, ramBufferSizeMB);
            return this;
        }
    }

    /// <summary>
    /// Returns the value set by {@link #setRAMBufferSizeMB(double)} if enabled.
    /// </summary>
    public virtual double GetRAMBufferSizeMB()
    {
        return Volatile.Read(ref ramBufferSizeMB);
    }

    /// <summary>
    /// Determines the minimal number of documents required before the buffered in-memory documents are
    /// flushed as a new Segment. Large values generally give faster indexing.
    /// 
    /// <p>When this is set, the writer will flush every maxBufferedDocs added documents. Pass in
    /// {@link IndexWriterConfig#DISABLE_AUTO_FLUSH} to prevent triggering a flush due to number of
    /// buffered documents. Note that if flushing by RAM usage is also enabled, then the flush will be
    /// triggered by whichever comes first.
    /// 
    /// <p>Disabled by default (writer flushes by RAM usage).
    /// 
    /// <p>Takes effect immediately, but only the next time a document is added, updated or deleted.
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if maxBufferedDocs is enabled but smaller than 2, or it
    ///     disables maxBufferedDocs when ramBufferSize is already disabled</exception>
    /// <remarks>@see#setRAMBufferSizeMB(double)</remarks>
    public virtual LiveIndexWriterConfig SetMaxBufferedDocs(int maxBufferedDocs)
    {
        lock (this)
        {
            if (maxBufferedDocs != IndexWriterConfig.DISABLE_AUTO_FLUSH && maxBufferedDocs < 2)
            {
                throw new ArgumentException("maxBufferedDocs must at least be 2 when enabled");
            }

            if (maxBufferedDocs == IndexWriterConfig.DISABLE_AUTO_FLUSH && Volatile.Read(ref ramBufferSizeMB) == IndexWriterConfig.DISABLE_AUTO_FLUSH)
            {
                throw new ArgumentException("at least one of ramBufferSize and maxBufferedDocs must be enabled");
            }

            this.maxBufferedDocs = maxBufferedDocs;
            return this;
        }
    }

    /// <summary>
    /// Returns the number of buffered added documents that will trigger a flush if enabled.
    /// </summary>
    /// <remarks>@see#setMaxBufferedDocs(int)</remarks>
    public virtual int GetMaxBufferedDocs()
    {
        return maxBufferedDocs;
    }

    /// <summary>
    /// Expert: {@link MergePolicy} is invoked whenever there are changes to the segments in the index.
    /// Its role is to select which merges to do, if any, and return a {@link
    /// MergePolicy.MergeSpecification} describing the merges. It also selects merges to do for
    /// forceMerge.
    /// 
    /// <p>Takes effect on subsequent merge selections. Any merges in flight or any merges already
    /// registered by the previous {@link MergePolicy} are not affected.
    /// </summary>
    public virtual LiveIndexWriterConfig SetMergePolicy(MergePolicy mergePolicy)
    {
        if (mergePolicy == null)
        {
            throw new ArgumentException("mergePolicy must not be null");
        }

        this.mergePolicy = mergePolicy;
        return this;
    }

    /// <summary>
    /// Set the merged segment warmer. See {@link IndexReaderWarmer}.
    /// 
    /// <p>Takes effect on the next merge.
    /// </summary>
    public virtual LiveIndexWriterConfig SetMergedSegmentWarmer(Lucene.Index.IndexWriter.IndexReaderWarmer mergeSegmentWarmer)
    {
        this.mergedSegmentWarmer = mergeSegmentWarmer;
        return this;
    }

    /// <summary>
    /// Returns the current merged segment warmer. See {@link IndexReaderWarmer}.
    /// </summary>
    public virtual Lucene.Index.IndexWriter.IndexReaderWarmer GetMergedSegmentWarmer()
    {
        return mergedSegmentWarmer;
    }

    /// <summary>
    /// Returns the {@link OpenMode} set by {@link IndexWriterConfig#setOpenMode(OpenMode)}.
    /// </summary>
    public virtual Lucene.Index.IndexWriterConfig.OpenMode GetOpenMode()
    {
        return openMode;
    }

    /// <summary>
    /// Return the compatibility version to use for this index.
    /// </summary>
    /// <remarks>@seeIndexWriterConfig#setIndexCreatedVersionMajor</remarks>
    public virtual int GetIndexCreatedVersionMajor()
    {
        return createdVersionMajor;
    }

    /// <summary>
    /// Returns the {@link IndexDeletionPolicy} specified in {@link
    /// IndexWriterConfig#setIndexDeletionPolicy(IndexDeletionPolicy)} or the default {@link
    /// KeepOnlyLastCommitDeletionPolicy}/
    /// </summary>
    public virtual IndexDeletionPolicy GetIndexDeletionPolicy()
    {
        return delPolicy;
    }

    /// <summary>
    /// Returns the {@link IndexCommit} as specified in {@link
    /// IndexWriterConfig#setIndexCommit(IndexCommit)} or the default, {@code null} which specifies to
    /// open the latest index commit point.
    /// </summary>
    public virtual IndexCommit GetIndexCommit()
    {
        return commit;
    }

    /// <summary>
    /// Expert: returns the {@link Similarity} implementation used by this {@link IndexWriter}.
    /// </summary>
    public virtual Similarity GetSimilarity()
    {
        return similarity;
    }

    /// <summary>
    /// Returns the {@link MergeScheduler} that was set by {@link
    /// IndexWriterConfig#setMergeScheduler(MergeScheduler)}.
    /// </summary>
    public virtual MergeScheduler GetMergeScheduler()
    {
        return mergeScheduler;
    }

    /// <summary>
    /// Returns the current {@link Codec}.
    /// </summary>
    public virtual Codec GetCodec()
    {
        return codec;
    }

    /// <summary>
    /// Returns the current MergePolicy in use by this writer.
    /// </summary>
    /// <remarks>@seeIndexWriterConfig#setMergePolicy(MergePolicy)</remarks>
    public virtual MergePolicy GetMergePolicy()
    {
        return mergePolicy;
    }

    /// <summary>
    /// Returns {@code true} if {@link IndexWriter} should pool readers even if {@link
    /// DirectoryReader#open(IndexWriter)} has not been called.
    /// </summary>
    public virtual bool GetReaderPooling()
    {
        return readerPooling;
    }

    /// <summary>
    /// Returns the max amount of memory each {@link DocumentsWriterPerThread} can consume until
    /// forcefully flushed.
    /// </summary>
    /// <remarks>@seeIndexWriterConfig#setRAMPerThreadHardLimitMB(int)</remarks>
    public virtual int GetRAMPerThreadHardLimitMB()
    {
        return perThreadHardLimitMB;
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeIndexWriterConfig#setFlushPolicy(FlushPolicy)</remarks>
    internal virtual FlushPolicy GetFlushPolicy()
    {
        return flushPolicy;
    }

    /// <summary>
    /// Returns {@link InfoStream} used for debugging.
    /// </summary>
    /// <remarks>@seeIndexWriterConfig#setInfoStream(InfoStream)</remarks>
    public virtual InfoStream GetInfoStream()
    {
        return infoStream;
    }

    /// <summary>
    /// Sets if the {@link IndexWriter} should pack newly written segments in a compound file. Default
    /// is <code>true</code>.
    /// 
    /// <p>Use <code>false</code> for batch indexing with very large ram buffer settings.
    /// 
    /// <p><b>Note: To control compound file usage during segment merges. More here: {@link
    /// CompoundFormat}</b>.
    /// </summary>
    public virtual LiveIndexWriterConfig SetUseCompoundFile(bool useCompoundFile)
    {
        this.useCompoundFile = useCompoundFile;
        return this;
    }

    /// <summary>
    /// Returns <code>true</code> iff the {@link IndexWriter} packs newly written segments in a
    /// compound file. Default is <code>true</code>.
    /// </summary>
    public virtual bool GetUseCompoundFile()
    {
        return useCompoundFile;
    }

    /// <summary>
    /// Returns the maximum number of sparse doc-values overlays a field keeps before they are folded
    /// into one, or {@code 0} if the feature is disabled.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public virtual int GetMaxDocValuesOverlays()
    {
        return maxDocValuesOverlays;
    }

    /// <summary>
    /// Returns <code>true</code> if {@link IndexWriter#close()} should first commit before closing.
    /// </summary>
    public virtual bool GetCommitOnClose()
    {
        return commitOnClose;
    }

    /// <summary>
    /// Get the index-time {@link Sort} order, applied to all (flushed and merged) segments.
    /// </summary>
    public virtual Sort GetIndexSort()
    {
        return indexSort;
    }

    /// <summary>
    /// Returns the field names involved in the index sort
    /// </summary>
    public virtual ISet<string> GetIndexSortFields()
    {
        return indexSortFields;
    }

    /// <summary>
    /// Returns a comparator for sorting leaf readers. If not {@code null}, this comparator is used to
    /// sort leaf readers within {@code DirectoryReader} opened from the {@code IndexWriter} of this
    /// configuration.
    /// </summary>
    /// <returns>a comparator for sorting leaf readers</returns>
    public virtual IComparer<LeafReader> GetLeafSorter()
    {
        return leafSorter;
    }

    /// <summary>
    /// Expert: Returns if indexing threads check for pending flushes on update in order to help our
    /// flushing indexing buffers to disk
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public virtual bool IsCheckPendingFlushOnUpdate()
    {
        return checkPendingFlushOnUpdate;
    }

    /// <summary>
    /// Expert: sets if indexing threads check for pending flushes on update in order to help our
    /// flushing indexing buffers to disk. As a consequence, threads calling {@link
    /// DirectoryReader#openIfChanged(DirectoryReader, IndexWriter)} or {@link IndexWriter#flush()}
    /// will be the only thread writing segments to disk unless flushes are falling behind. If indexing
    /// is stalled due to too many pending flushes indexing threads will help our writing pending
    /// segment flushes to disk.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public virtual LiveIndexWriterConfig SetCheckPendingFlushUpdate(bool checkPendingFlushOnUpdate)
    {
        this.checkPendingFlushOnUpdate = checkPendingFlushOnUpdate;
        return this;
    }

    /// <summary>
    /// Returns the soft deletes field or <code>null</code> if soft-deletes are disabled. See {@link
    /// IndexWriterConfig#setSoftDeletesField(String)} for details.
    /// </summary>
    public virtual string GetSoftDeletesField()
    {
        return softDeletesField;
    }

    /// <summary>
    /// Expert: return the amount of time to wait for merges returned by by
    /// MergePolicy.findFullFlushMerges(...). If this time is reached, we proceed with the commit based
    /// on segments merged up to that point. The merges are not cancelled, and may still run to
    /// completion independent of the commit.
    /// </summary>
    public virtual long GetMaxFullFlushMergeWaitMillis()
    {
        return Interlocked.Read(ref maxFullFlushMergeWaitMillis);
    }

    /// <summary>
    /// Returns the IndexWriterEventListener callback that tracks the key IndexWriter operations.
    /// </summary>
    public virtual IndexWriterEventListener GetIndexWriterEventListener()
    {
        return eventListener;
    }

    /// <summary>
    /// Returns the parent document field name if configured.
    /// </summary>
    public virtual string GetParentField()
    {
        return parentField;
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("analyzer=").Append(analyzer == null ? "null" : analyzer.GetType().GetName()).Append("\n");
        sb.Append("ramBufferSizeMB=").Append(JavaText.Format(GetRAMBufferSizeMB())).Append("\n");
        sb.Append("maxBufferedDocs=").Append(GetMaxBufferedDocs()).Append("\n");
        sb.Append("mergedSegmentWarmer=").Append(GetMergedSegmentWarmer()).Append("\n");
        sb.Append("delPolicy=").Append(GetIndexDeletionPolicy().GetType().GetName()).Append("\n");
        IndexCommit commit = GetIndexCommit();
        sb.Append("commit=").Append(commit == null ? "null" : commit).Append("\n");
        sb.Append("openMode=").Append(GetOpenMode()).Append("\n");
        sb.Append("similarity=").Append(GetSimilarity().GetType().GetName()).Append("\n");
        sb.Append("mergeScheduler=").Append(GetMergeScheduler()).Append("\n");
        sb.Append("codec=").Append(GetCodec()).Append("\n");
        sb.Append("infoStream=").Append(GetInfoStream().GetType().GetName()).Append("\n");
        sb.Append("mergePolicy=").Append(GetMergePolicy()).Append("\n");
        sb.Append("readerPooling=").Append(JavaText.Format(GetReaderPooling())).Append("\n");
        sb.Append("perThreadHardLimitMB=").Append(GetRAMPerThreadHardLimitMB()).Append("\n");
        sb.Append("useCompoundFile=").Append(JavaText.Format(GetUseCompoundFile())).Append("\n");
        sb.Append("maxDocValuesOverlays=").Append(GetMaxDocValuesOverlays()).Append("\n");
        sb.Append("commitOnClose=").Append(JavaText.Format(GetCommitOnClose())).Append("\n");
        sb.Append("indexSort=").Append(GetIndexSort()).Append("\n");
        sb.Append("checkPendingFlushOnUpdate=").Append(JavaText.Format(IsCheckPendingFlushOnUpdate())).Append("\n");
        sb.Append("softDeletesField=").Append(GetSoftDeletesField()).Append("\n");
        sb.Append("maxFullFlushMergeWaitMillis=").Append(GetMaxFullFlushMergeWaitMillis()).Append("\n");
        sb.Append("leafSorter=").Append(GetLeafSorter()).Append("\n");
        sb.Append("eventListener=").Append(GetIndexWriterEventListener()).Append("\n");
        sb.Append("parentField=").Append(GetParentField()).Append("\n");
        return sb.ToString();
    }
}