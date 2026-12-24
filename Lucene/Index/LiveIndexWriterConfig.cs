using System.Text;
using Lucene.Analysis;
using Lucene.Codecs;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Util;
using static Lucene.Index.IndexWriterConfig;

namespace Lucene.Index;

/// <summary>
/// Holds all the configuration used by <see cref="IndexWriter"/> with few setters for settings that can be
/// changed on an <see cref="IndexWriter"/> instance "live".
/// </summary>
/// <remarks>Since: 4.0</remarks>
public class LiveIndexWriterConfig
{
    private readonly Analyzer analyzer;
    private volatile int maxBufferedDocs;
    private /*volatile*/ double ramBufferSizeMB;
    private volatile IndexWriter.IndexReaderWarmer mergedSegmentWarmer;
    // modified by IndexWriterConfig
    /// <summary>
    /// <see cref="IndexDeletionPolicy"/> controlling when commit points are deleted.
    /// </summary>
    protected volatile IndexDeletionPolicy delPolicy;
    /// <summary>
    /// <see cref="IndexCommit"/> that <see cref="IndexWriter"/> is opened on.
    /// </summary>
    protected volatile IndexCommit commit;
    /// <summary>
    /// <see cref="OpenMode"/> that <see cref="IndexWriter"/> is opened with.
    /// </summary>
    protected volatile IndexWriterConfig.OpenMode openMode;
    /// <summary>
    /// Compatibility version to use for this index.
    /// </summary>
    protected int createdVersionMajor = Version.LATEST.major;
    /// <summary>
    /// <see cref="Similarity"/> to use when encoding norms.
    /// </summary>
    protected volatile Similarity similarity;
    /// <summary>
    /// <see cref="MergeScheduler"/> to use for running merges.
    /// </summary>
    protected volatile MergeScheduler mergeScheduler;
    /// <summary>
    /// <see cref="Codec"/> used to write new segments.
    /// </summary>
    protected volatile Codec codec;
    /// <summary>
    /// <see cref="InfoStream"/> for debugging messages.
    /// </summary>
    protected volatile InfoStream infoStream;
    /// <summary>
    /// <see cref="MergePolicy"/> for selecting merges.
    /// </summary>
    internal volatile MergePolicy mergePolicy;
    /// <summary>
    /// True if readers should be pooled.
    /// </summary>
    protected volatile bool readerPooling;
    /// <summary>
    /// <see cref="FlushPolicy"/> to control when segments are flushed.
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
    /// True if calls to <see cref="IndexWriter.Dispose()"/> should first do a commit.
    /// </summary>
    protected bool commitOnClose = IndexWriterConfig.DEFAULT_COMMIT_ON_CLOSE;
    /// <summary>
    /// Maximum number of sparse doc-values overlays a field keeps before they are folded into one;
    /// <c>0</c> disables the feature. See <see cref="IndexWriterConfig.SetMaxDocValuesOverlays"/>.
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
    /// <para>
    /// Determines the amount of RAM that may be used for buffering added documents and deletions
    /// before they are flushed to the Directory. Generally for faster indexing performance it's best
    /// to flush by RAM usage instead of document count and use as large a RAM buffer as you can.
    /// </para>
    /// <para>
    /// When this is set, the writer will flush whenever buffered documents and deletions use this
    /// much RAM. Pass in <see cref="IndexWriterConfig.DISABLE_AUTO_FLUSH"/> to prevent triggering a flush
    /// due to RAM usage. Note that if flushing by document count is also enabled, then the flush will
    /// be triggered by whichever comes first.
    /// </para>
    /// <para>
    /// The maximum RAM limit is inherently determined by the JVMs available memory. Yet, an <see cref="IndexWriter"/> session can consume a significantly larger amount of memory than the given RAM
    /// limit since this limit is just an indicator when to flush memory resident documents to the
    /// Directory. Flushes are likely to happen concurrently while other threads adding documents to
    /// the writer. For application stability the available memory in the JVM should be significantly
    /// larger than the RAM buffer used for indexing.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: the account of RAM usage for pending deletions is only approximate.
    /// Specifically, if you delete by Query, Lucene currently has no way to measure the RAM usage of
    /// individual Queries so the accounting will under-estimate and you should compensate by either
    /// calling commit() or refresh() periodically yourself.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: It's not guaranteed that all memory resident documents are flushed once this
    /// limit is exceeded. Depending on the configured <see cref="FlushPolicy"/> only a subset of the
    /// buffered documents are flushed and therefore only parts of the RAM buffer is released.
    /// </para>
    /// <para>
    /// The default value is <see cref="IndexWriterConfig.DEFAULT_RAM_BUFFER_SIZE_MB"/>.
    /// </para>
    /// <para>
    /// Takes effect immediately, but only the next time a document is added, updated or deleted.
    /// </para>
    /// </summary>
    /// <exception cref="ArgumentException">if ramBufferSize is enabled but non-positive, or it disables
    ///     ramBufferSize when maxBufferedDocs is already disabled</exception>
    /// <seealso cref="IndexWriterConfig.SetRAMPerThreadHardLimitMB(int)"/>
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
    /// Returns the value set by <see cref="SetRAMBufferSizeMB(double)"/> if enabled.
    /// </summary>
    public virtual double GetRAMBufferSizeMB()
    {
        return Volatile.Read(ref ramBufferSizeMB);
    }

    /// <summary>
    /// <para>
    /// Determines the minimal number of documents required before the buffered in-memory documents are
    /// flushed as a new Segment. Large values generally give faster indexing.
    /// </para>
    /// <para>
    /// When this is set, the writer will flush every maxBufferedDocs added documents. Pass in
    /// <see cref="IndexWriterConfig.DISABLE_AUTO_FLUSH"/> to prevent triggering a flush due to number of
    /// buffered documents. Note that if flushing by RAM usage is also enabled, then the flush will be
    /// triggered by whichever comes first.
    /// </para>
    /// <para>
    /// Disabled by default (writer flushes by RAM usage).
    /// </para>
    /// <para>
    /// Takes effect immediately, but only the next time a document is added, updated or deleted.
    /// </para>
    /// </summary>
    /// <exception cref="ArgumentException">if maxBufferedDocs is enabled but smaller than 2, or it
    ///     disables maxBufferedDocs when ramBufferSize is already disabled</exception>
    /// <seealso cref="SetRAMBufferSizeMB(double)"/>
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
    /// <seealso cref="SetMaxBufferedDocs(int)"/>
    public virtual int GetMaxBufferedDocs()
    {
        return maxBufferedDocs;
    }

    /// <summary>
    /// <para>
    /// Expert: <see cref="MergePolicy"/> is invoked whenever there are changes to the segments in the index.
    /// Its role is to select which merges to do, if any, and return a <see cref="Lucene.Index.MergePolicy.MergeSpecification"/> describing the merges. It also selects merges to do for
    /// forceMerge.
    /// </para>
    /// <para>
    /// Takes effect on subsequent merge selections. Any merges in flight or any merges already
    /// registered by the previous <see cref="MergePolicy"/> are not affected.
    /// </para>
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
    /// <para>
    /// Set the merged segment warmer. See <see cref="Lucene.Index.IndexWriter.IndexReaderWarmer"/>.
    /// </para>
    /// <para>
    /// Takes effect on the next merge.
    /// </para>
    /// </summary>
    public virtual LiveIndexWriterConfig SetMergedSegmentWarmer(IndexWriter.IndexReaderWarmer mergeSegmentWarmer)
    {
        this.mergedSegmentWarmer = mergeSegmentWarmer;
        return this;
    }

    /// <summary>
    /// Returns the current merged segment warmer. See <see cref="Lucene.Index.IndexWriter.IndexReaderWarmer"/>.
    /// </summary>
    public virtual IndexWriter.IndexReaderWarmer GetMergedSegmentWarmer()
    {
        return mergedSegmentWarmer;
    }

    /// <summary>
    /// Returns the <see cref="OpenMode"/> set by <see cref="IndexWriterConfig.SetOpenMode(IndexWriterConfig.OpenMode)"/>.
    /// </summary>
    public virtual IndexWriterConfig.OpenMode GetOpenMode()
    {
        return openMode;
    }

    /// <summary>
    /// Return the compatibility version to use for this index.
    /// </summary>
    /// <seealso cref="IndexWriterConfig.SetIndexCreatedVersionMajor"/>
    public virtual int GetIndexCreatedVersionMajor()
    {
        return createdVersionMajor;
    }

    /// <summary>
    /// Returns the <see cref="IndexDeletionPolicy"/> specified in <see cref="IndexWriterConfig.SetIndexDeletionPolicy(IndexDeletionPolicy)"/> or the default <see cref="KeepOnlyLastCommitDeletionPolicy"/>/
    /// </summary>
    public virtual IndexDeletionPolicy GetIndexDeletionPolicy()
    {
        return delPolicy;
    }

    /// <summary>
    /// Returns the <see cref="IndexCommit"/> as specified in <see cref="IndexWriterConfig.SetIndexCommit(IndexCommit)"/> or the default, <c>null</c> which specifies to
    /// open the latest index commit point.
    /// </summary>
    public virtual IndexCommit GetIndexCommit()
    {
        return commit;
    }

    /// <summary>
    /// Expert: returns the <see cref="Similarity"/> implementation used by this <see cref="IndexWriter"/>.
    /// </summary>
    public virtual Similarity GetSimilarity()
    {
        return similarity;
    }

    /// <summary>
    /// Returns the <see cref="MergeScheduler"/> that was set by <see cref="IndexWriterConfig.SetMergeScheduler(MergeScheduler)"/>.
    /// </summary>
    public virtual MergeScheduler GetMergeScheduler()
    {
        return mergeScheduler;
    }

    /// <summary>
    /// Returns the current <see cref="Codec"/>.
    /// </summary>
    public virtual Codec GetCodec()
    {
        return codec;
    }

    /// <summary>
    /// Returns the current MergePolicy in use by this writer.
    /// </summary>
    /// <seealso cref="IndexWriterConfig.SetMergePolicy(MergePolicy)"/>
    public virtual MergePolicy GetMergePolicy()
    {
        return mergePolicy;
    }

    /// <summary>
    /// Returns <c>true</c> if <see cref="IndexWriter"/> should pool readers even if <see cref="DirectoryReader.Open(IndexWriter)"/> has not been called.
    /// </summary>
    public virtual bool GetReaderPooling()
    {
        return readerPooling;
    }

    /// <summary>
    /// Returns the max amount of memory each <see cref="DocumentsWriterPerThread"/> can consume until
    /// forcefully flushed.
    /// </summary>
    /// <seealso cref="IndexWriterConfig.SetRAMPerThreadHardLimitMB(int)"/>
    public virtual int GetRAMPerThreadHardLimitMB()
    {
        return perThreadHardLimitMB;
    }

    /// <seealso cref="IndexWriterConfig.SetFlushPolicy(FlushPolicy)"/>
    internal virtual FlushPolicy GetFlushPolicy()
    {
        return flushPolicy;
    }

    /// <summary>
    /// Returns <see cref="InfoStream"/> used for debugging.
    /// </summary>
    /// <seealso cref="IndexWriterConfig.SetInfoStream(InfoStream)"/>
    public virtual InfoStream GetInfoStream()
    {
        return infoStream;
    }

    /// <summary>
    /// <para>
    /// Sets if the <see cref="IndexWriter"/> should pack newly written segments in a compound file. Default
    /// is <c>true</c>.
    /// </para>
    /// <para>
    /// Use <c>false</c> for batch indexing with very large ram buffer settings.
    /// </para>
    /// <para>
    /// <b>Note: To control compound file usage during segment merges. More here: <see cref="CompoundFormat"/></b>.
    /// </para>
    /// </summary>
    public virtual LiveIndexWriterConfig SetUseCompoundFile(bool useCompoundFile)
    {
        this.useCompoundFile = useCompoundFile;
        return this;
    }

    /// <summary>
    /// Returns <c>true</c> iff the <see cref="IndexWriter"/> packs newly written segments in a
    /// compound file. Default is <c>true</c>.
    /// </summary>
    public virtual bool GetUseCompoundFile()
    {
        return useCompoundFile;
    }

    /// <summary>
    /// Returns the maximum number of sparse doc-values overlays a field keeps before they are folded
    /// into one, or <c>0</c> if the feature is disabled.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual int GetMaxDocValuesOverlays()
    {
        return maxDocValuesOverlays;
    }

    /// <summary>
    /// Returns <c>true</c> if <see cref="IndexWriter.Dispose()"/> should first commit before closing.
    /// </summary>
    public virtual bool GetCommitOnClose()
    {
        return commitOnClose;
    }

    /// <summary>
    /// Get the index-time <see cref="Sort"/> order, applied to all (flushed and merged) segments.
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
    /// Returns a comparator for sorting leaf readers. If not <c>null</c>, this comparator is used to
    /// sort leaf readers within <c>DirectoryReader</c> opened from the <c>IndexWriter</c> of this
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
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual bool IsCheckPendingFlushOnUpdate()
    {
        return checkPendingFlushOnUpdate;
    }

    /// <summary>
    /// Expert: sets if indexing threads check for pending flushes on update in order to help our
    /// flushing indexing buffers to disk. As a consequence, threads calling <see cref="DirectoryReader.OpenIfChanged(DirectoryReader, IndexWriter)"/> or <see cref="IndexWriter.Flush()"/>
    /// will be the only thread writing segments to disk unless flushes are falling behind. If indexing
    /// is stalled due to too many pending flushes indexing threads will help our writing pending
    /// segment flushes to disk.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual LiveIndexWriterConfig SetCheckPendingFlushUpdate(bool checkPendingFlushOnUpdate)
    {
        this.checkPendingFlushOnUpdate = checkPendingFlushOnUpdate;
        return this;
    }

    /// <summary>
    /// Returns the soft deletes field or <c>null</c> if soft-deletes are disabled. See <see cref="IndexWriterConfig.SetSoftDeletesField(string)"/> for details.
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
