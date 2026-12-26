using System.Text;
using Lucene.Analysis;
using Lucene.Analysis.Standard;
using Lucene.Codecs;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// <para>
/// Holds all the configuration that is used to create an <see cref="IndexWriter"/>. Once <see cref="IndexWriter"/> has been created with this object, changes to this object will not affect the <see cref="IndexWriter"/> instance. For that, use <see cref="LiveIndexWriterConfig"/> that is returned from <see cref="IndexWriter.Config"/>.
/// </para>
/// </summary>
/// <remarks>Since: 3.1</remarks>
/// <seealso cref="IndexWriter.Config"/>
public sealed class IndexWriterConfig : LiveIndexWriterConfig
{
    /// <summary>
    /// Denotes a flush trigger is disabled.
    /// </summary>
    public static readonly int DisableAutoFlush = -1;
    /// <summary>
    /// Disabled by default (because IndexWriter flushes by RAM usage by default).
    /// </summary>
    public static readonly int DefaultMaxBufferedDeleteTerms = DisableAutoFlush;
    /// <summary>
    /// Disabled by default (because IndexWriter flushes by RAM usage by default).
    /// </summary>
    public static readonly int DefaultMaxBufferedDocs = DisableAutoFlush;
    /// <summary>
    /// Default value is 16 MB (which means flush when buffered docs consume approximately 16 MB RAM).
    /// </summary>
    public static readonly double DefaultRamBufferSizeMb = 16.0;
    // We changed this default to true with concurrent deletes/updates (LUCENE-7868),
    // because we will otherwise need to open and close segment readers more frequently.
    // False is still supported, but will have worse performance since readers will
    // be forced to aggressively move all state to disk.
    /// <summary>
    /// Default setting (true) for <see cref="ReaderPooling"/>.
    /// </summary>
    public static readonly bool DefaultReaderPooling = true;
    /// <summary>
    /// Default value is 1945. Change using <see cref="RAMPerThreadHardLimitMB"/>.
    /// </summary>
    public static readonly int DefaultRamPerThreadHardLimitMb = 1945;
    /// <summary>
    /// Default value for compound file system for newly written segments (set to <c>true</c>).
    /// For batch indexing with very large ram buffers use <c>false</c>
    /// </summary>
    public static readonly bool DefaultUseCompoundFileSystem = true;
    /// <summary>
    /// Default value for whether calls to <see cref="IndexWriter.Dispose()"/> include a commit.
    /// </summary>
    public static readonly bool DefaultCommitOnClose = true;
    /// <summary>
    /// Default value for time to wait for merges on commit or getReader (when using a <see cref="MergePolicy"/> that implements <see cref="MergePolicy.FindFullFlushMerges"/>).
    /// </summary>
    public static readonly long DefaultMaxFullFlushMergeWaitMillis = 500;

    /// <summary>
    /// Default maximum number of sparse doc-values overlays a field keeps before they are folded into
    /// one: <c>8</c>. <c>0</c> disables the feature (classic full-column rewrite); higher values
    /// lower write amplification but keep more overlays (hence more files) live to merge at read time.
    /// </summary>
    public static readonly int DefaultMaxDocValuesOverlays = 8;

    // indicates whether this config instance is already attached to a writer.
    // not final so that it can be cloned properly.
    private SetOnce<IndexWriter> writer = new SetOnce<IndexWriter>();
    /// <summary>
    /// Sets the <see cref="IndexWriter"/> this config is attached to.
    /// </summary>
    /// <exception cref="InvalidOperationException">if this config is already attached to a writer.</exception>
    internal void SetIndexWriter(IndexWriter writer)
    {
        if (this.writer.TryGet(out IndexWriter? dummy) != null)
        {
            throw new InvalidOperationException("do not share IndexWriterConfig instances across IndexWriters");
        }

        this.writer.Set(writer);
    }

    /// <summary>
    /// Creates a new config, using <see cref="StandardAnalyzer"/> as the analyzer. By default, <see cref="TieredMergePolicy"/> is used for merging; Note that <see cref="TieredMergePolicy"/> is free to select
    /// non-contiguous merges, which means docIDs may not remain monotonic over time. If this is a
    /// problem you should switch to <see cref="LogByteSizeMergePolicy"/> or <see cref="LogDocMergePolicy"/>.
    /// </summary>
    public IndexWriterConfig() : this(new StandardAnalyzer())
    {
    }

    /// <summary>
    /// Creates a new config that with the provided <see cref="Analyzer"/>. By default, <see cref="TieredMergePolicy"/> is used for merging; Note that <see cref="TieredMergePolicy"/> is free to select
    /// non-contiguous merges, which means docIDs may not remain monotonic over time. If this is a
    /// problem you should switch to <see cref="LogByteSizeMergePolicy"/> or <see cref="LogDocMergePolicy"/>.
    /// </summary>
    public IndexWriterConfig(Analyzer analyzer) : base(analyzer)
    {
    }

    /// <summary>
    /// <para>
    /// Specifies <see cref="OpenMode"/> of the index.
    /// </para>
    /// <para>
    /// Only takes effect when IndexWriter is first created.
    /// </para>
    /// </summary>
    new public OpenMode OpenMode
    {
        get => openMode;
        set => this.openMode = value;
    }

    /// <summary>
    /// <para>
    /// Expert: set the compatibility version to use for this index. In case the index is created, it
    /// will use the given major version for compatibility. It is sometimes useful to set the previous
    /// major version for compatibility due to the fact that <see cref="IndexWriter.AddIndexes(Directory[])"/> only
    /// accepts indices that have been written with the same major version as the current index. If the
    /// index already exists, then this value is ignored. Default value is the major of the latest version.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: Changing the creation version reduces backward compatibility guarantees. The
    /// value must be between <c>Version.MinSupportedMajor</c> and the major of <c>Version.LATEST</c>, inclusive. A lower creation version means the index will become unopenable
    /// sooner when <c>Version.MinSupportedMajor</c> is later bumped.
    /// </para>
    /// </summary>
    new public int IndexCreatedVersionMajor
    {
        get => createdVersionMajor;
        set
        {
            if (value > Version.Latest.Major)
            {
                throw new ArgumentException("indexCreatedVersionMajor may not be in the future: current major version is " + Version.Latest.Major + ", but got: " + value);
            }

            if (value < Version.MinSupportedMajor)
            {
                throw new ArgumentException("indexCreatedVersionMajor may not be less than the minimum supported version: " + Version.MinSupportedMajor + ", but got: " + value);
            }

            this.createdVersionMajor = value;
        }
    }

    /// <summary>
    /// <para>
    /// Expert: allows an optional <see cref="IndexDeletionPolicy"/> implementation to be specified. You can
    /// use this to control when prior commits are deleted from the index. The default policy is <see cref="KeepOnlyLastCommitDeletionPolicy"/> which removes all prior commits as soon as a new commit is
    /// done (this matches behavior before 2.2). Creating your own policy can allow you to explicitly
    /// keep previous "point in time" commits alive in the index for some time, to allow readers to
    /// refresh to the new commit without having the old commit deleted out from under them. This is
    /// necessary on filesystems like NFS that do not support "delete on last close" semantics, which
    /// Lucene's "point in time" search normally relies on.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> the deletion policy must not be null.
    /// </para>
    /// <para>
    /// Only takes effect when IndexWriter is first created.
    /// </para>
    /// </summary>
    new public IndexDeletionPolicy IndexDeletionPolicy
    {
        get => delPolicy;
        set
        {
            if (value == null)
            {
                throw new ArgumentException("indexDeletionPolicy must not be null");
            }

            this.delPolicy = value;
        }
    }

    /// <summary>
    /// <para>
    /// Expert: allows to open a certain commit point. The default is null which opens the latest
    /// commit point. This can also be used to open <see cref="IndexWriter"/> from a near-real-time reader,
    /// if you pass the reader's <see cref="DirectoryReader.IndexCommit"/>.
    /// </para>
    /// <para>
    /// Only takes effect when IndexWriter is first created.
    /// </para>
    /// </summary>
    new public IndexCommit IndexCommit
    {
        get => commit;
        set => this.commit = value;
    }

    /// <summary>
    /// <para>
    /// Expert: set the <see cref="Similarity"/> implementation used by this IndexWriter.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> the similarity must not be null.
    /// </para>
    /// <para>
    /// Only takes effect when IndexWriter is first created.
    /// </para>
    /// </summary>
    new public Similarity Similarity
    {
        get => similarity;
        set
        {
            if (value == null)
            {
                throw new ArgumentException("similarity must not be null");
            }

            this.similarity = value;
        }
    }

    /// <summary>
    /// <para>
    /// Expert: sets the merge scheduler used by this writer. The default is <see cref="ConcurrentMergeScheduler"/>.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> the merge scheduler must not be null.
    /// </para>
    /// <para>
    /// Only takes effect when IndexWriter is first created.
    /// </para>
    /// </summary>
    new public MergeScheduler MergeScheduler
    {
        get => mergeScheduler;
        set
        {
            if (value == null)
            {
                throw new ArgumentException("mergeScheduler must not be null");
            }

            this.mergeScheduler = value;
        }
    }

    /// <summary>
    /// <para>
    /// Set the <see cref="Codec"/>.
    /// </para>
    /// <para>
    /// Only takes effect when IndexWriter is first created.
    /// </para>
    /// </summary>
    new public Codec Codec
    {
        get => codec;
        set
        {
            if (value == null)
            {
                throw new ArgumentException("codec must not be null");
            }

            this.codec = value;
        }
    }

    /// <summary>
    /// <para>
    /// By default, IndexWriter does not pool the SegmentReaders it must open for deletions and
    /// merging, unless a near-real-time reader has been obtained by calling <see cref="DirectoryReader.Open(IndexWriter)"/>. This method lets you enable pooling without getting a
    /// near-real-time reader. NOTE: if you set this to false, IndexWriter will still pool readers once
    /// <see cref="DirectoryReader.Open(IndexWriter)"/> is called.
    /// </para>
    /// <para>
    /// Only takes effect when IndexWriter is first created.
    /// </para>
    /// </summary>
    new public bool ReaderPooling
    {
        get => readerPooling;
        set => this.readerPooling = value;
    }

    /// <summary>
    /// <para>
    /// Sets the maximum number of sparse doc-values overlays a field may accumulate before they are
    /// folded into a single overlay, which also enables or disables the feature. When enabled, a
    /// doc-values update that only sets values (no removals) is written as a sparse "delta" holding
    /// just the updated documents and overlaid on the existing column at read time, rather than
    /// rewriting the whole column. This trades some read cost for much lower write amplification on
    /// frequently updated fields. Pass <c>0</c> to disable the feature and keep the classic
    /// full-column rewrite; any value <c>&gt; 0</c> enables it, keeping up to that many overlays before
    /// a fold. Enabled by default (see <see cref="DefaultMaxDocValuesOverlays"/>).
    /// </para>
    /// <para>
    /// Only takes effect when IndexWriter is first created.
    /// </para>
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    new public int MaxDocValuesOverlays
    {
        get => maxDocValuesOverlays;
        set
        {
            if (value < 0)
            {
                throw new ArgumentException("maxDocValuesOverlays must be >= 0; got " + value);
            }

            this.maxDocValuesOverlays = value;
        }
    }

    /// <summary>
    /// Expert: Controls when segments are flushed to disk during indexing. The <see cref="FlushPolicy"/>
    /// initialized during <see cref="IndexWriter"/> instantiation and once initialized the given instance is
    /// bound to this <see cref="IndexWriter"/> and should not be used with another writer.
    /// </summary>
    /// <seealso cref="LiveIndexWriterConfig.MaxBufferedDocs"/>
    /// <seealso cref="LiveIndexWriterConfig.RAMBufferSizeMB"/>
    new internal FlushPolicy FlushPolicy
    {
        get => flushPolicy;
        set
        {
            if (value == null)
            {
                throw new ArgumentException("flushPolicy must not be null");
            }

            this.flushPolicy = value;
        }
    }

    /// <summary>
    /// Expert: Sets the maximum memory consumption per thread triggering a forced flush if exceeded. A
    /// <see cref="DocumentsWriterPerThread"/> is forcefully flushed once it exceeds this limit even if the
    /// <see cref="LiveIndexWriterConfig.RAMBufferSizeMB"/> has not been exceeded. This is a safety limit to prevent a <see cref="DocumentsWriterPerThread"/> from address space exhaustion due to its internal 32 bit signed
    /// integer based memory addressing. The given value must be less that 2GB (2048MB)
    /// </summary>
    /// <seealso cref="DefaultRamPerThreadHardLimitMb"/>
    new public int RAMPerThreadHardLimitMB
    {
        get => perThreadHardLimitMB;
        set
        {
            if (value <= 0 || value >= 2048)
            {
                throw new ArgumentException("PerThreadHardLimit must be greater than 0 and less than 2048MB");
            }

            this.perThreadHardLimitMB = value;
        }
    }

    /// <summary>
    /// Information about merges, deletes and a message when maxFieldLength is reached will be printed
    /// to this. Must not be null, but <c>InfoStream.noOutput</c> may be used to suppress output.
    /// </summary>
    new public InfoStream InfoStream
    {
        get => infoStream;
        set
        {
            if (value == null)
            {
                throw new ArgumentException("Cannot set InfoStream implementation to null. " + "To disable logging use InfoStream.NO_OUTPUT");
            }

            this.infoStream = value;
        }
    }

    /// <summary>
    /// Sets if calls <see cref="IndexWriter.Dispose()"/> should first commit before closing. Use <c>true</c> to match behavior of Lucene 4.x.
    /// </summary>
    new public bool CommitOnClose
    {
        get => commitOnClose;
        set => this.commitOnClose = value;
    }

    /// <summary>
    /// <para>
    /// Expert: sets the amount of time to wait for merges (during <see cref="IndexWriter.Commit"/> or <see cref="IndexWriter.GetReader(bool, bool)"/>) returned by MergePolicy.findFullFlushMerges(...). If
    /// this time is reached, we proceed with the commit based on segments merged up to that point. The
    /// merges are not aborted, and will still run to completion independent of the commit or getReader
    /// call, like natural segment merges. The default is <c><see cref="Lucene.Index.IndexWriterConfig.DefaultMaxFullFlushMergeWaitMillis"/></c>.
    /// </para>
    /// <para>
    /// Note: Which segments would get merged depends on the implementation of <c>MergePolicy.FindFullFlushMerges(MergeTrigger, SegmentInfos, MergeContext)</c>
    /// </para>
    /// <para>
    /// Note: Set to 0 to disable merging on full flush.
    /// </para>
    /// <para>
    /// Note: If <see cref="SerialMergeScheduler"/> is used and a non-zero timeout is configured,
    /// full-flush merges will always wait for the merge to finish without honoring the configured
    /// timeout.
    /// </para>
    /// </summary>
    new public long MaxFullFlushMergeWaitMillis
    {
        get => Interlocked.Read(ref maxFullFlushMergeWaitMillis);
        set => Volatile.Write(ref this.maxFullFlushMergeWaitMillis, value);
    }

    /// <summary>
    /// Set the <see cref="Sort"/> order to use for all (flushed and merged) segments.
    /// </summary>
    new public Sort IndexSort
    {
        get => indexSort;
        set
        {
            foreach (SortField sortField in value.GetSort())
            {
                if (sortField.GetIndexSorter() == null)
                {
                    throw new ArgumentException("Cannot sort index with sort field " + sortField);
                }
            }

            this.indexSort = value;
            this.indexSortFields = Arrays.Stream(value.GetSort()).Map(v => v.Field).Collect(Collectors.ToSet<string>());
        }
    }

    /// <summary>
    /// Set the comparator for sorting leaf readers. A DirectoryReader opened from a IndexWriter with
    /// this configuration will have its leaf readers sorted with the provided leaf sorter.
    /// </summary>
    new public IComparer<LeafReader> LeafSorter
    {
        get => leafSorter;
        set => this.leafSorter = value;
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder(base.ToString());
        sb.Append("writer=").Append(writer.TryGet(out IndexWriter? dummy)).Append("\n");
        return sb.ToString();
    }

    /// <summary>
    /// <para>
    /// Sets the soft-deletes field. A soft-delete field in Lucene is a doc-values field that marks a
    /// document as soft-deleted, if a document has at least one value in that field. If a document is
    /// marked as soft-deleted, the document is treated as if it has been hard-deleted through the
    /// IndexWriter API (<see cref="IndexWriter.DeleteDocuments(Term[])"/>. Merges will reclaim soft-deleted
    /// as well as hard-deleted documents, and index readers obtained from the IndexWriter will reflect
    /// all deleted documents in its live docs. If soft-deletes are used, documents must be indexed via
    /// <c>IndexWriter.SoftUpdateDocument(Term, IEnumerable{IndexableField}, Field[])</c>. Deletes are applied via
    /// <c>IndexWriter.UpdateDocValues(Term, Field[])</c>.
    /// </para>
    /// <para>
    /// Soft deletes allow to retain documents across merges if the merge policy modifies the live
    /// docs of a merge reader. <see cref="SoftDeletesRetentionMergePolicy"/> for instance allows to specify
    /// an arbitrary query to mark all documents that should survive the merge. This can be used, for
    /// example, to keep all document modifications for a certain time interval or the last N
    /// operations if some kind of sequence ID is available in the index.
    /// </para>
    /// <para>
    /// Currently there is no API support to un-delete a soft-deleted document. In order to
    /// un-delete a document, it must be re-indexed using <c>IndexWriter.SoftUpdateDocument(Term, IEnumerable{IndexableField}, Field[])</c>.
    /// </para>
    /// <para>
    /// The default value for this is <c>null</c>, which disables soft-deletes. If
    /// soft-deletes are enabled, documents can still be hard-deleted. Hard-deleted documents won't be
    /// considered as soft-deleted even if they have a value in the soft-deletes field.
    /// </para>
    /// </summary>
    /// <remarks>See <c>SoftDeletesField</c></remarks>
    new public string SoftDeletesField
    {
        get => softDeletesField;
        set => this.softDeletesField = value;
    }

    /// <summary>
    /// Set event listener to record key events in IndexWriter
    /// </summary>
    new public IIndexWriterEventListener IndexWriterEventListener
    {
        get => eventListener;
        set => this.eventListener = value;
    }

    /// <summary>
    /// Sets the parent document field. If this optional property is set, IndexWriter will add an
    /// internal field to every root document added to the index writer. A document is considered a
    /// parent document if it's the last document in a document block indexed via <see cref="IndexWriter.AddDocuments(IEnumerable{IEnumerable{IIndexableField}})"/> or <c>IndexWriter.UpdateDocuments(Term, ColumnBatch)</c> and
    /// its relatives. Additionally, all individual documents added via the single document methods
    /// (<see cref="IndexWriter.AddDocuments(IEnumerable{IEnumerable{IIndexableField}})"/> etc.) are also considered parent documents. This
    /// property is optional for all indices that don't use document blocks in combination with index
    /// sorting. In order to maintain the API guarantee that the document order of a block is not
    /// altered by the <see cref="IndexWriter"/> a marker for parent documents is required.
    /// </summary>
    new public string ParentField
    {
        get => parentField;
        set => this.parentField = value;
    }
}

/// <summary>
/// Specifies the open mode for <see cref="IndexWriter"/>.
/// </summary>
public enum OpenMode
{
    /// <summary>
    /// Creates a new index or overwrites an existing one.
    /// </summary>
    Create,
    /// <summary>
    /// Opens an existing index.
    /// </summary>
    Append,
    /// <summary>
    /// Creates a new index, if one does not exist, otherwise opens the index and documents will be
    /// appended.
    /// </summary>
    CreateOrAppend
}
