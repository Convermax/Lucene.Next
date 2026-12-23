using Lucene.Analysis;
using Lucene.Analysis.Standard;
using Lucene.Codecs;
using Lucene.Document;
using static Lucene.Index.IndexWriter;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Util;
using static Lucene.Util.SetOnce<object>;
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
public sealed class IndexWriterConfig : LiveIndexWriterConfig
{
    /// <summary>
    /// Specifies the open mode for {@link IndexWriter}.
    /// </summary>
    public enum OpenMode
    {
        /// <summary>
        /// Creates a new index or overwrites an existing one.
        /// </summary>
        CREATE,
        /// <summary>
        /// Opens an existing index.
        /// </summary>
        APPEND,
        /// <summary>
        /// Creates a new index, if one does not exist, otherwise opens the index and documents will be
        /// appended.
        /// </summary>
        CREATE_OR_APPEND
    }

    /// <summary>
    /// Denotes a flush trigger is disabled.
    /// </summary>
    public static readonly int DISABLE_AUTO_FLUSH = -1;
    /// <summary>
    /// Disabled by default (because IndexWriter flushes by RAM usage by default).
    /// </summary>
    public static readonly int DEFAULT_MAX_BUFFERED_DELETE_TERMS = DISABLE_AUTO_FLUSH;
    /// <summary>
    /// Disabled by default (because IndexWriter flushes by RAM usage by default).
    /// </summary>
    public static readonly int DEFAULT_MAX_BUFFERED_DOCS = DISABLE_AUTO_FLUSH;
    /// <summary>
    /// Default value is 16 MB (which means flush when buffered docs consume approximately 16 MB RAM).
    /// </summary>
    public static readonly double DEFAULT_RAM_BUFFER_SIZE_MB = 16.0;
    /// <summary>
    /// Default setting (true) for {@link #setReaderPooling}.
    /// </summary>
     // We changed this default to true with concurrent deletes/updates (LUCENE-7868),
    // because we will otherwise need to open and close segment readers more frequently.
    // False is still supported, but will have worse performance since readers will
    // be forced to aggressively move all state to disk.
    public static readonly bool DEFAULT_READER_POOLING = true;
    /// <summary>
    /// Default value is 1945. Change using {@link #setRAMPerThreadHardLimitMB(int)}
    /// </summary>
    public static readonly int DEFAULT_RAM_PER_THREAD_HARD_LIMIT_MB = 1945;
    /// <summary>
    /// Default value for compound file system for newly written segments (set to <code>true</code>).
    /// For batch indexing with very large ram buffers use <code>false</code>
    /// </summary>
    public static readonly bool DEFAULT_USE_COMPOUND_FILE_SYSTEM = true;
    /// <summary>
    /// Default value for whether calls to {@link IndexWriter#close()} include a commit.
    /// </summary>
    public static readonly bool DEFAULT_COMMIT_ON_CLOSE = true;
    /// <summary>
    /// Default value for time to wait for merges on commit or getReader (when using a {@link
    /// MergePolicy} that implements {@link MergePolicy#findFullFlushMerges}).
    /// </summary>
    public static readonly long DEFAULT_MAX_FULL_FLUSH_MERGE_WAIT_MILLIS = 500;

    /// <summary>
    /// Default maximum number of sparse doc-values overlays a field keeps before they are folded into
    /// one: {@code 8}. {@code 0} disables the feature (classic full-column rewrite); higher values
    /// lower write amplification but keep more overlays (hence more files) live to merge at read time.
    /// </summary>
    public static readonly int DEFAULT_MAX_DOC_VALUES_OVERLAYS = 8;

    // indicates whether this config instance is already attached to a writer.
    // not final so that it can be cloned properly.
    private SetOnce<Lucene.Index.IndexWriter> writer = new SetOnce<Lucene.Index.IndexWriter>();
    /// <summary>
    /// Sets the {@link IndexWriter} this config is attached to.
    /// </summary>
    /// <exception cref = "AlreadySetException">if this config is already attached to a writer.</exception>
    internal Lucene.Index.IndexWriterConfig SetIndexWriter(Lucene.Index.IndexWriter writer)
    {
        if (this.writer.TryGet(out IndexWriter? dummy) != null)
        {
            throw new InvalidOperationException("do not share IndexWriterConfig instances across IndexWriters");
        }

        this.writer.Set(writer);
        return this;
    }

    /// <summary>
    /// Creates a new config, using {@link StandardAnalyzer} as the analyzer. By default, {@link
    /// TieredMergePolicy} is used for merging; Note that {@link TieredMergePolicy} is free to select
    /// non-contiguous merges, which means docIDs may not remain monotonic over time. If this is a
    /// problem you should switch to {@link LogByteSizeMergePolicy} or {@link LogDocMergePolicy}.
    /// </summary>
    public IndexWriterConfig() : this(new StandardAnalyzer())
    {
    }

    /// <summary>
    /// Creates a new config that with the provided {@link Analyzer}. By default, {@link
    /// TieredMergePolicy} is used for merging; Note that {@link TieredMergePolicy} is free to select
    /// non-contiguous merges, which means docIDs may not remain monotonic over time. If this is a
    /// problem you should switch to {@link LogByteSizeMergePolicy} or {@link LogDocMergePolicy}.
    /// </summary>
    public IndexWriterConfig(Analyzer analyzer) : base(analyzer)
    {
    }

    /// <summary>
    /// Specifies {@link OpenMode} of the index.
    /// 
    /// <p>Only takes effect when IndexWriter is first created.
    /// </summary>
    public Lucene.Index.IndexWriterConfig SetOpenMode(Lucene.Index.IndexWriterConfig.OpenMode openMode)
    {
        if (openMode == null)
        {
            throw new ArgumentException("openMode must not be null");
        }

        this.openMode = openMode;
        return this;
    }

    public override Lucene.Index.IndexWriterConfig.OpenMode GetOpenMode()
    {
        return openMode;
    }

    /// <summary>
    /// Expert: set the compatibility version to use for this index. In case the index is created, it
    /// will use the given major version for compatibility. It is sometimes useful to set the previous
    /// major version for compatibility due to the fact that {@link IndexWriter#addIndexes} only
    /// accepts indices that have been written with the same major version as the current index. If the
    /// index already exists, then this value is ignored. Default value is the {@link Version#major
    /// major} of the {@link Version#LATEST latest version}.
    /// 
    /// <p><b>NOTE</b>: Changing the creation version reduces backward compatibility guarantees. The
    /// value must be between {@link Version#MIN_SUPPORTED_MAJOR} and the major of {@link
    /// Version#LATEST}, inclusive. A lower creation version means the index will become unopenable
    /// sooner when {@link Version#MIN_SUPPORTED_MAJOR} is later bumped.
    /// </summary>
    /// <param name = "indexCreatedVersionMajor">the major version to use for compatibility</param>
    public Lucene.Index.IndexWriterConfig SetIndexCreatedVersionMajor(int indexCreatedVersionMajor)
    {
        if (indexCreatedVersionMajor > Util.Version.LATEST.major)
        {
            throw new ArgumentException("indexCreatedVersionMajor may not be in the future: current major version is " + Util.Version.LATEST.major + ", but got: " + indexCreatedVersionMajor);
        }

        if (indexCreatedVersionMajor < Util.Version.MIN_SUPPORTED_MAJOR)
        {
            throw new ArgumentException("indexCreatedVersionMajor may not be less than the minimum supported version: " + (Util.Version.MIN_SUPPORTED_MAJOR) + ", but got: " + indexCreatedVersionMajor);
        }

        this.createdVersionMajor = indexCreatedVersionMajor;
        return this;
    }

    /// <summary>
    /// Expert: allows an optional {@link IndexDeletionPolicy} implementation to be specified. You can
    /// use this to control when prior commits are deleted from the index. The default policy is {@link
    /// KeepOnlyLastCommitDeletionPolicy} which removes all prior commits as soon as a new commit is
    /// done (this matches behavior before 2.2). Creating your own policy can allow you to explicitly
    /// keep previous "point in time" commits alive in the index for some time, to allow readers to
    /// refresh to the new commit without having the old commit deleted out from under them. This is
    /// necessary on filesystems like NFS that do not support "delete on last close" semantics, which
    /// Lucene's "point in time" search normally relies on.
    /// 
    /// <p><b>NOTE:</b> the deletion policy must not be null.
    /// 
    /// <p>Only takes effect when IndexWriter is first created.
    /// </summary>
    public Lucene.Index.IndexWriterConfig SetIndexDeletionPolicy(IndexDeletionPolicy delPolicy)
    {
        if (delPolicy == null)
        {
            throw new ArgumentException("indexDeletionPolicy must not be null");
        }

        this.delPolicy = delPolicy;
        return this;
    }

    public override IndexDeletionPolicy GetIndexDeletionPolicy()
    {
        return delPolicy;
    }

    /// <summary>
    /// Expert: allows to open a certain commit point. The default is null which opens the latest
    /// commit point. This can also be used to open {@link IndexWriter} from a near-real-time reader,
    /// if you pass the reader's {@link DirectoryReader#getIndexCommit}.
    /// 
    /// <p>Only takes effect when IndexWriter is first created.
    /// </summary>
    public Lucene.Index.IndexWriterConfig SetIndexCommit(IndexCommit commit)
    {
        this.commit = commit;
        return this;
    }

    public override IndexCommit GetIndexCommit()
    {
        return commit;
    }

    /// <summary>
    /// Expert: set the {@link Similarity} implementation used by this IndexWriter.
    /// 
    /// <p><b>NOTE:</b> the similarity must not be null.
    /// 
    /// <p>Only takes effect when IndexWriter is first created.
    /// </summary>
    public Lucene.Index.IndexWriterConfig SetSimilarity(Similarity similarity)
    {
        if (similarity == null)
        {
            throw new ArgumentException("similarity must not be null");
        }

        this.similarity = similarity;
        return this;
    }

    public override Similarity GetSimilarity()
    {
        return similarity;
    }

    /// <summary>
    /// Expert: sets the merge scheduler used by this writer. The default is {@link
    /// ConcurrentMergeScheduler}.
    /// 
    /// <p><b>NOTE:</b> the merge scheduler must not be null.
    /// 
    /// <p>Only takes effect when IndexWriter is first created.
    /// </summary>
    public Lucene.Index.IndexWriterConfig SetMergeScheduler(MergeScheduler mergeScheduler)
    {
        if (mergeScheduler == null)
        {
            throw new ArgumentException("mergeScheduler must not be null");
        }

        this.mergeScheduler = mergeScheduler;
        return this;
    }

    public override MergeScheduler GetMergeScheduler()
    {
        return mergeScheduler;
    }

    /// <summary>
    /// Set the {@link Codec}.
    /// 
    /// <p>Only takes effect when IndexWriter is first created.
    /// </summary>
    public Lucene.Index.IndexWriterConfig SetCodec(Codec codec)
    {
        if (codec == null)
        {
            throw new ArgumentException("codec must not be null");
        }

        this.codec = codec;
        return this;
    }

    public override Codec GetCodec()
    {
        return codec;
    }

    public override MergePolicy GetMergePolicy()
    {
        return mergePolicy;
    }

    /// <summary>
    /// By default, IndexWriter does not pool the SegmentReaders it must open for deletions and
    /// merging, unless a near-real-time reader has been obtained by calling {@link
    /// DirectoryReader#open(IndexWriter)}. This method lets you enable pooling without getting a
    /// near-real-time reader. NOTE: if you set this to false, IndexWriter will still pool readers once
    /// {@link DirectoryReader#open(IndexWriter)} is called.
    /// 
    /// <p>Only takes effect when IndexWriter is first created.
    /// </summary>
    public Lucene.Index.IndexWriterConfig SetReaderPooling(bool readerPooling)
    {
        this.readerPooling = readerPooling;
        return this;
    }

    public override bool GetReaderPooling()
    {
        return readerPooling;
    }

    /// <summary>
    /// Sets the maximum number of sparse doc-values overlays a field may accumulate before they are
    /// folded into a single overlay, which also enables or disables the feature. When enabled, a
    /// doc-values update that only sets values (no removals) is written as a sparse "delta" holding
    /// just the updated documents and overlaid on the existing column at read time, rather than
    /// rewriting the whole column. This trades some read cost for much lower write amplification on
    /// frequently updated fields. Pass {@code 0} to disable the feature and keep the classic
    /// full-column rewrite; any value {@code > 0} enables it, keeping up to that many overlays before
    /// a fold. Enabled by default (see {@link #DEFAULT_MAX_DOC_VALUES_OVERLAYS}).
    ///
    /// <p>Only takes effect when IndexWriter is first created.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public Lucene.Index.IndexWriterConfig SetMaxDocValuesOverlays(int maxDocValuesOverlays)
    {
        if (maxDocValuesOverlays < 0)
        {
            throw new ArgumentException("maxDocValuesOverlays must be >= 0; got " + maxDocValuesOverlays);
        }

        this.maxDocValuesOverlays = maxDocValuesOverlays;
        return this;
    }

    /// <summary>
    /// Expert: Controls when segments are flushed to disk during indexing. The {@link FlushPolicy}
    /// initialized during {@link IndexWriter} instantiation and once initialized the given instance is
    /// bound to this {@link IndexWriter} and should not be used with another writer.
    /// </summary>
    /// <remarks>
    /// @see#setMaxBufferedDocs(int)
    /// @see#setRAMBufferSizeMB(double)
    /// </remarks>
    internal Lucene.Index.IndexWriterConfig SetFlushPolicy(FlushPolicy flushPolicy)
    {
        if (flushPolicy == null)
        {
            throw new ArgumentException("flushPolicy must not be null");
        }

        this.flushPolicy = flushPolicy;
        return this;
    }

    /// <summary>
    /// Expert: Sets the maximum memory consumption per thread triggering a forced flush if exceeded. A
    /// {@link DocumentsWriterPerThread} is forcefully flushed once it exceeds this limit even if the
    /// {@link #getRAMBufferSizeMB()} has not been exceeded. This is a safety limit to prevent a {@link
    /// DocumentsWriterPerThread} from address space exhaustion due to its internal 32 bit signed
    /// integer based memory addressing. The given value must be less that 2GB (2048MB)
    /// </summary>
    /// <remarks>@see#DEFAULT_RAM_PER_THREAD_HARD_LIMIT_MB</remarks>
    public Lucene.Index.IndexWriterConfig SetRAMPerThreadHardLimitMB(int perThreadHardLimitMB)
    {
        if (perThreadHardLimitMB <= 0 || perThreadHardLimitMB >= 2048)
        {
            throw new ArgumentException("PerThreadHardLimit must be greater than 0 and less than 2048MB");
        }

        this.perThreadHardLimitMB = perThreadHardLimitMB;
        return this;
    }

    public override int GetRAMPerThreadHardLimitMB()
    {
        return perThreadHardLimitMB;
    }

    internal override FlushPolicy GetFlushPolicy()
    {
        return flushPolicy;
    }

    public override InfoStream GetInfoStream()
    {
        return infoStream;
    }

    public override Analyzer GetAnalyzer()
    {
        return base.GetAnalyzer();
    }

    public override int GetMaxBufferedDocs()
    {
        return base.GetMaxBufferedDocs();
    }

    public override Lucene.Index.IndexWriter.IndexReaderWarmer GetMergedSegmentWarmer()
    {
        return base.GetMergedSegmentWarmer();
    }

    public override double GetRAMBufferSizeMB()
    {
        return base.GetRAMBufferSizeMB();
    }

    /// <summary>
    /// Information about merges, deletes and a message when maxFieldLength is reached will be printed
    /// to this. Must not be null, but {@link InfoStream#NO_OUTPUT} may be used to suppress output.
    /// </summary>
    public Lucene.Index.IndexWriterConfig SetInfoStream(InfoStream infoStream)
    {
        if (infoStream == null)
        {
            throw new ArgumentException("Cannot set InfoStream implementation to null. " + "To disable logging use InfoStream.NO_OUTPUT");
        }

        this.infoStream = infoStream;
        return this;
    }

    /// <summary>
    /// Convenience method that uses {@link PrintStreamInfoStream}. Must not be null.
    /// </summary>
    public Lucene.Index.IndexWriterConfig SetInfoStream(TextWriter printStream)
    {
        if (printStream == null)
        {
            throw new ArgumentException("printStream must not be null");
        }

        return SetInfoStream(new PrintStreamInfoStream(printStream));
    }

    public override Lucene.Index.IndexWriterConfig SetMergePolicy(MergePolicy mergePolicy)
    {
        return (Lucene.Index.IndexWriterConfig)(base.SetMergePolicy(mergePolicy));
    }

    public override Lucene.Index.IndexWriterConfig SetMaxBufferedDocs(int maxBufferedDocs)
    {
        return (Lucene.Index.IndexWriterConfig)(base.SetMaxBufferedDocs(maxBufferedDocs));
    }

    public override Lucene.Index.IndexWriterConfig SetMergedSegmentWarmer(Lucene.Index.IndexWriter.IndexReaderWarmer mergeSegmentWarmer)
    {
        return (Lucene.Index.IndexWriterConfig)(base.SetMergedSegmentWarmer(mergeSegmentWarmer));
    }

    public override Lucene.Index.IndexWriterConfig SetRAMBufferSizeMB(double ramBufferSizeMB)
    {
        return (Lucene.Index.IndexWriterConfig)(base.SetRAMBufferSizeMB(ramBufferSizeMB));
    }

    public override Lucene.Index.IndexWriterConfig SetUseCompoundFile(bool useCompoundFile)
    {
        return (Lucene.Index.IndexWriterConfig)(base.SetUseCompoundFile(useCompoundFile));
    }

    /// <summary>
    /// Sets if calls {@link IndexWriter#close()} should first commit before closing. Use <code>true
    /// </code> to match behavior of Lucene 4.x.
    /// </summary>
    public Lucene.Index.IndexWriterConfig SetCommitOnClose(bool commitOnClose)
    {
        this.commitOnClose = commitOnClose;
        return this;
    }

    /// <summary>
    /// Expert: sets the amount of time to wait for merges (during {@link IndexWriter#commit} or {@link
    /// IndexWriter#getReader(boolean, boolean)}) returned by MergePolicy.findFullFlushMerges(...). If
    /// this time is reached, we proceed with the commit based on segments merged up to that point. The
    /// merges are not aborted, and will still run to completion independent of the commit or getReader
    /// call, like natural segment merges. The default is <code>
    /// {@value IndexWriterConfig#DEFAULT_MAX_FULL_FLUSH_MERGE_WAIT_MILLIS}</code>.
    /// 
    /// <p>Note: Which segments would get merged depends on the implementation of {@link
    /// MergePolicy#findFullFlushMerges(MergeTrigger, SegmentInfos, MergePolicy.MergeContext)}
    /// 
    /// <p>Note: Set to 0 to disable merging on full flush.
    /// 
    /// <p>Note: If {@link SerialMergeScheduler} is used and a non-zero timeout is configured,
    /// full-flush merges will always wait for the merge to finish without honoring the configured
    /// timeout.
    /// </summary>
    public Lucene.Index.IndexWriterConfig SetMaxFullFlushMergeWaitMillis(long maxFullFlushMergeWaitMillis)
    {
        this.maxFullFlushMergeWaitMillis = maxFullFlushMergeWaitMillis;
        return this;
    }

    /// <summary>
    /// Set the {@link Sort} order to use for all (flushed and merged) segments.
    /// </summary>
    public Lucene.Index.IndexWriterConfig SetIndexSort(Sort sort)
    {
        foreach (SortField sortField in sort.GetSort())
        {
            if (sortField.GetIndexSorter() == null)
            {
                throw new ArgumentException("Cannot sort index with sort field " + sortField);
            }
        }

        this.indexSort = sort;
        this.indexSortFields = DummyArrays.Stream(sort.GetSort()).Map(v=>v.GetField()).Collect(Collectors.ToSet<string>());
        return this;
    }

    /// <summary>
    /// Set the comparator for sorting leaf readers. A DirectoryReader opened from a IndexWriter with
    /// this configuration will have its leaf readers sorted with the provided leaf sorter.
    /// </summary>
    /// <param name = "leafSorter">– a comparator for sorting leaf readers</param>
    /// <returns>IndexWriterConfig with leafSorter set.</returns>
    public Lucene.Index.IndexWriterConfig SetLeafSorter(IComparer<LeafReader> leafSorter)
    {
        this.leafSorter = leafSorter;
        return this;
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder(base.ToString());
        sb.Append("writer=").Append(writer.TryGet(out IndexWriter? dummy)).Append("\n");
        return sb.ToString();
    }

    public override Lucene.Index.IndexWriterConfig SetCheckPendingFlushUpdate(bool checkPendingFlushOnUpdate)
    {
        return (Lucene.Index.IndexWriterConfig)(base.SetCheckPendingFlushUpdate(checkPendingFlushOnUpdate));
    }

    /// <summary>
    /// Sets the soft-deletes field. A soft-delete field in Lucene is a doc-values field that marks a
    /// document as soft-deleted, if a document has at least one value in that field. If a document is
    /// marked as soft-deleted, the document is treated as if it has been hard-deleted through the
    /// IndexWriter API ({@link IndexWriter#deleteDocuments(Term...)}. Merges will reclaim soft-deleted
    /// as well as hard-deleted documents, and index readers obtained from the IndexWriter will reflect
    /// all deleted documents in its live docs. If soft-deletes are used, documents must be indexed via
    /// {@link IndexWriter#softUpdateDocument(Term, Iterable, Field...)}. Deletes are applied via
    /// {@link IndexWriter#updateDocValues(Term, Field...)}.
    /// 
    /// <p>Soft deletes allow to retain documents across merges if the merge policy modifies the live
    /// docs of a merge reader. {@link SoftDeletesRetentionMergePolicy} for instance allows to specify
    /// an arbitrary query to mark all documents that should survive the merge. This can be used, for
    /// example, to keep all document modifications for a certain time interval or the last N
    /// operations if some kind of sequence ID is available in the index.
    /// 
    /// <p>Currently there is no API support to un-delete a soft-deleted document. In order to
    /// un-delete a document, it must be re-indexed using {@link IndexWriter#softUpdateDocument(Term,
    /// Iterable, Field...)}.
    /// 
    /// <p>The default value for this is <code>null</code>, which disables soft-deletes. If
    /// soft-deletes are enabled, documents can still be hard-deleted. Hard-deleted documents won't be
    /// considered as soft-deleted even if they have a value in the soft-deletes field.
    /// </summary>
    /// <remarks>@see#getSoftDeletesField()</remarks>
    public Lucene.Index.IndexWriterConfig SetSoftDeletesField(string softDeletesField)
    {
        this.softDeletesField = softDeletesField;
        return this;
    }

    /// <summary>
    /// Set event listener to record key events in IndexWriter
    /// </summary>
    public Lucene.Index.IndexWriterConfig SetIndexWriterEventListener(IndexWriterEventListener eventListener)
    {
        this.eventListener = eventListener;
        return this;
    }

    /// <summary>
    /// Sets the parent document field. If this optional property is set, IndexWriter will add an
    /// internal field to every root document added to the index writer. A document is considered a
    /// parent document if it's the last document in a document block indexed via {@link
    /// IndexWriter#addDocuments(Iterable)} or {@link IndexWriter#updateDocuments(Term, Iterable)} and
    /// its relatives. Additionally, all individual documents added via the single document methods
    /// ({@link IndexWriter#addDocuments(Iterable)} etc.) are also considered parent documents. This
    /// property is optional for all indices that don't use document blocks in combination with index
    /// sorting. In order to maintain the API guarantee that the document order of a block is not
    /// altered by the {@link IndexWriter} a marker for parent documents is required.
    /// </summary>
    public Lucene.Index.IndexWriterConfig SetParentField(string parentField)
    {
        this.parentField = parentField;
        return this;
    }
}