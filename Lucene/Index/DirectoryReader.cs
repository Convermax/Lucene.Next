namespace Lucene.Index;

/// <summary>
/// <para>
/// DirectoryReader is an implementation of <see cref="CompositeReader"/> that can read indexes in a <see cref="Lucene.Store.Directory"/>.
/// </para>
/// <para>
/// DirectoryReader instances are usually constructed with a call to one of the static <c>open()</c> methods, e.g. <c>Open(Directory)</c>.
/// </para>
/// <para>
/// For efficiency, in this API documents are often referred to via <i>document numbers</i>,
/// non-negative integers which each name a unique document in the index. These document numbers are
/// ephemeral -- they may change as documents are added to and deleted from an index. Clients should
/// thus not rely on a given document having the same number between sessions.
/// </para>
/// <para>
/// <b>NOTE</b>: <see cref="IndexReader"/> instances are completely thread safe, meaning multiple
/// threads can call any of its methods, concurrently. If your application requires external
/// synchronization, you should <b>not</b> synchronize on the <c>IndexReader</c> instance; use
/// your own (non-Lucene) objects instead.
/// </para>
/// </summary>
public abstract class DirectoryReader : BaseCompositeReader<LeafReader>
{
    /// <summary>
    /// The index directory.
    /// </summary>
    protected readonly Directory directory;
    /// <summary>
    /// Returns a IndexReader reading the index in the given Directory
    /// </summary>
    /// <param name = "directory">the index directory</param>
    /// <exception cref = "IOException">if there is a low-level IO error</exception>
    public static DirectoryReader Open(Directory directory)
    {
        return StandardDirectoryReader.Open(directory, null, null);
    }

    /// <summary>
    /// Returns a IndexReader reading the index in the given Directory
    /// </summary>
    /// <param name = "directory">the index directory</param>
    /// <param name = "executorService">used to open segment readers in parallel</param>
    /// <exception cref = "IOException">if there is a low-level IO error</exception>
    public static DirectoryReader Open(Directory directory, ExecutorService executorService)
    {
        return StandardDirectoryReader.Open(directory, null, null, executorService);
    }

    /// <summary>
    /// Returns a IndexReader for the index in the given Directory
    /// </summary>
    /// <param name="directory">the index directory</param>
    /// <param name="leafSorter">a comparator for sorting leaf readers. Providing leafSorter is useful for
    ///     indices on which it is expected to run many queries with particular sort criteria (e.g. for
    ///     time-based indices this is usually a descending sort on timestamp). In this case <c>leafSorter</c> should sort leaves according to this sort criteria. Providing leafSorter allows
    ///     to speed up this particular type of sort queries by early terminating while iterating
    ///     through segments and segments' documents.</param>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    public static DirectoryReader Open(Directory directory, IComparer<LeafReader> leafSorter)
    {
        return StandardDirectoryReader.Open(directory, null, leafSorter, null);
    }

    /// <summary>
    /// Returns a IndexReader for the index in the given Directory
    /// </summary>
    /// <param name="directory">the index directory</param>
    /// <param name="leafSorter">a comparator for sorting leaf readers. Providing leafSorter is useful for
    ///     indices on which it is expected to run many queries with particular sort criteria (e.g. for
    ///     time-based indices this is usually a descending sort on timestamp). In this case <c>leafSorter</c> should sort leaves according to this sort criteria. Providing leafSorter allows
    ///     to speed up this particular type of sort queries by early terminating while iterating
    ///     through segments and segments' documents.</param>
    /// <param name="executorService">used to open segment readers in parallel</param>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    public static DirectoryReader Open(Directory directory, IComparer<LeafReader> leafSorter, ExecutorService executorService)
    {
        return StandardDirectoryReader.Open(directory, null, leafSorter, executorService);
    }

    /// <summary>
    /// Open a near real time IndexReader from the <c>lucene.index.IndexWriter</c>.
    /// </summary>
    /// <param name="writer">The IndexWriter to open from</param>
    /// <returns>The new IndexReader</returns>
    /// <exception cref="CorruptIndexException">if the index is corrupt</exception>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    /// <seealso cref="OpenIfChanged(DirectoryReader, IndexWriter, bool)"/>
    public static DirectoryReader Open(IndexWriter writer)
    {
        return Open(writer, true, false);
    }

    /// <summary>
    /// Expert: open a near real time IndexReader from the <c>lucene.index.IndexWriter</c>,
    /// controlling whether past deletions should be applied.
    /// </summary>
    /// <param name="writer">The IndexWriter to open from</param>
    /// <param name="applyAllDeletes">If true, all buffered deletes will be applied (made visible) in the
    ///     returned reader. If false, the deletes are not applied but remain buffered (in IndexWriter)
    ///     so that they will be applied in the future. Applying deletes can be costly, so if your app
    ///     can tolerate deleted documents being returned you might gain some performance by passing
    ///     false.</param>
    /// <param name="writeAllDeletes">If true, new deletes will be written down to index files instead of
    ///     carried over from writer to reader directly in heap</param>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    /// <seealso cref="Open(IndexWriter)"/>
    public static DirectoryReader Open(IndexWriter writer, bool applyAllDeletes, bool writeAllDeletes)
    {
        return writer.GetReader(applyAllDeletes, writeAllDeletes);
    }

    /// <summary>
    /// Expert: returns an IndexReader reading the index in the given <see cref="IndexCommit"/>.
    /// </summary>
    /// <param name="commit">the commit point to open</param>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    public static DirectoryReader Open(IndexCommit commit)
    {
        return StandardDirectoryReader.Open(commit.Directory, commit, null, null);
    }

    /// <summary>
    /// Expert: returns an IndexReader reading the index in the given <see cref="IndexCommit"/>.
    /// </summary>
    /// <param name="commit">the commit point to open</param>
    /// <param name="executorService">used to open segment readers in parallel</param>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    public static DirectoryReader Open(IndexCommit commit, ExecutorService executorService)
    {
        return StandardDirectoryReader.Open(commit.Directory, commit, null, executorService);
    }

    /// <summary>
    /// Expert: returns an IndexReader reading the index on the given <see cref="IndexCommit"/>. This method
    /// allows to open indices that were created with a Lucene version older than <c>Lucene.Util.Version.MinSupportedMajor</c> provided that all codecs for this index are
    /// available in the classpath and the segment file format used was created with Lucene 7 or newer.
    /// Users of this API must be aware that Lucene doesn't guarantee semantic compatibility for
    /// indices created with versions older than <c>Lucene.Util.Version.MinSupportedMajor</c>. All backwards compatibility aside from the
    /// file format is optional and applied on a best effort basis.
    /// </summary>
    /// <param name="commit">the commit point to open</param>
    /// <param name="minSupportedMajorVersion">the minimum supported major index version</param>
    /// <param name="leafSorter">a comparator for sorting leaf readers. Providing leafSorter is useful for
    ///     indices on which it is expected to run many queries with particular sort criteria (e.g. for
    ///     time-based indices, this is usually a descending sort on timestamp). In this case <c>leafSorter</c> should sort leaves according to this sort criteria. Providing leafSorter allows
    ///     to speed up this particular type of sort queries by early terminating while iterating
    ///     through segments and segments' documents</param>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    public static DirectoryReader Open(IndexCommit commit, int minSupportedMajorVersion, IComparer<LeafReader> leafSorter)
    {
        return StandardDirectoryReader.Open(commit.Directory, minSupportedMajorVersion, commit, leafSorter, null);
    }

    /// <summary>
    /// Expert: returns an IndexReader reading the index on the given <see cref="IndexCommit"/>. This method
    /// allows to open indices that were created with a Lucene version older than <c>Lucene.Util.Version.MinSupportedMajor</c> provided that all codecs for this index are
    /// available in the classpath and the segment file format used was created with Lucene 7 or newer.
    /// Users of this API must be aware that Lucene doesn't guarantee semantic compatibility for
    /// indices created with versions older than <c>Lucene.Util.Version.MinSupportedMajor</c>. All backwards compatibility aside from the
    /// file format is optional and applied on a best effort basis.
    /// </summary>
    /// <param name="commit">the commit point to open</param>
    /// <param name="minSupportedMajorVersion">the minimum supported major index version</param>
    /// <param name="leafSorter">a comparator for sorting leaf readers. Providing leafSorter is useful for
    ///     indices on which it is expected to run many queries with particular sort criteria (e.g. for
    ///     time-based indices, this is usually a descending sort on timestamp). In this case <c>leafSorter</c> should sort leaves according to this sort criteria. Providing leafSorter allows
    ///     to speed up this particular type of sort queries by early terminating while iterating
    ///     through segments and segments' documents</param>
    /// <param name="executorService">used to open segment readers in parallel</param>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    public static DirectoryReader Open(IndexCommit commit, int minSupportedMajorVersion, IComparer<LeafReader> leafSorter, ExecutorService executorService)
    {
        return StandardDirectoryReader.Open(commit.Directory, minSupportedMajorVersion, commit, leafSorter, executorService);
    }

    /// <summary>
    /// <para>
    /// If the index has changed since the provided reader was opened, open and return a new reader;
    /// else, return null. The new reader, if not null, will be the same type of reader as the previous
    /// one, ie an NRT reader will open a new NRT reader etc.
    /// </para>
    /// <para>
    /// This method is typically far less costly than opening a fully new <c>DirectoryReader</c> as it shares resources (for example sub-readers) with the provided <c>DirectoryReader</c>, when possible.
    /// </para>
    /// <para>
    /// The provided reader is not closed (you are responsible for doing so); if a new reader is
    /// returned you also must eventually close it. Be sure to never close a reader while other threads
    /// are still using it; see <see cref="Lucene.Search.SearcherManager"/> to simplify managing this.
    /// </para>
    /// </summary>
    /// <exception cref="CorruptIndexException">if the index is corrupt</exception>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    /// <returns>null if there are no changes; else, a new DirectoryReader instance which you must
    ///     eventually close</returns>
    public static DirectoryReader OpenIfChanged(DirectoryReader oldReader)
    {
        DirectoryReader newReader = oldReader.DoOpenIfChanged();
        if (Asserts.Enabled && !(newReader != oldReader))
            throw new InvalidOperationException("newReader!=oldReader");
        return newReader;
    }

    /// <summary>
    /// <para>
    /// If the index has changed since the provided reader was opened, open and return a new reader;
    /// else, return null. The new reader, if not null, will be the same type of reader as the previous
    /// one, ie an NRT reader will open a new NRT reader etc.
    /// </para>
    /// <para>
    /// This method is typically far less costly than opening a fully new <c>DirectoryReader</c> as it shares resources (for example sub-readers) with the provided <c>DirectoryReader</c>, when possible.
    /// </para>
    /// <para>
    /// The provided reader is not closed (you are responsible for doing so); if a new reader is
    /// returned you also must eventually close it. Be sure to never close a reader while other threads
    /// are still using it; see <see cref="Lucene.Search.SearcherManager"/> to simplify managing this.
    /// </para>
    /// </summary>
    /// <exception cref="CorruptIndexException">if the index is corrupt</exception>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    /// <returns>null if there are no changes; else, a new DirectoryReader instance which you must
    ///     eventually close</returns>
    public static DirectoryReader OpenIfChanged(DirectoryReader oldReader, ExecutorService executorService)
    {
        DirectoryReader newReader = oldReader.DoOpenIfChanged(executorService);
        if (Asserts.Enabled && !(newReader != oldReader))
            throw new InvalidOperationException("newReader!=oldReader");
        return newReader;
    }

    /// <summary>
    /// If the IndexCommit differs from what the provided reader is searching, open and return a new
    /// reader; else, return null.
    /// </summary>
    /// <seealso cref="OpenIfChanged(DirectoryReader)"/>
    public static DirectoryReader OpenIfChanged(DirectoryReader oldReader, IndexCommit commit)
    {
        DirectoryReader newReader = oldReader.DoOpenIfChanged(commit);
        if (Asserts.Enabled && !(newReader != oldReader))
            throw new InvalidOperationException("newReader!=oldReader");
        return newReader;
    }

    /// <summary>
    /// If the IndexCommit differs from what the provided reader is searching, open and return a new
    /// reader; else, return null. Executor service used to open segment readers in parallel.
    /// </summary>
    /// <seealso cref="OpenIfChanged(DirectoryReader)"/>
    public static DirectoryReader OpenIfChanged(DirectoryReader oldReader, IndexCommit commit, ExecutorService executorService)
    {
        DirectoryReader newReader = oldReader.DoOpenIfChanged(commit, executorService);
        if (Asserts.Enabled && !(newReader != oldReader))
            throw new InvalidOperationException("newReader!=oldReader");
        return newReader;
    }

    /// <summary>
    /// <para>
    /// Expert: If there changes (committed or not) in the <see cref="IndexWriter"/> versus what the provided
    /// reader is searching, then open and return a new IndexReader searching both committed and
    /// uncommitted changes from the writer; else, return null (though, the current implementation
    /// never returns null).
    /// </para>
    /// <para>
    /// This provides "near real-time" searching, in that changes made during an <see cref="IndexWriter"/>
    /// session can be quickly made available for searching without closing the writer or calling
    /// <see cref="IndexWriter.Commit"/>.
    /// </para>
    /// <para>
    /// It's <i>near</i> real-time because there is no hard guarantee on how quickly you can get a
    /// new reader after making changes with IndexWriter. You'll have to experiment in your situation
    /// to determine if it's fast enough. As this is a new and experimental feature, please report back
    /// on your findings so we can learn, improve and iterate.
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
    /// However, if you attempt to reopen any of those readers, you'll hit an <c>lucene.store.AlreadyClosedException</c>.
    /// </para>
    /// </summary>
    /// <returns>DirectoryReader that covers entire index plus all changes made so far by this
    ///     IndexWriter instance, or null if there are no new changes</returns>
    /// <param name="writer">The IndexWriter to open from</param>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public static DirectoryReader OpenIfChanged(DirectoryReader oldReader, IndexWriter writer)
    {
        return OpenIfChanged(oldReader, writer, true);
    }

    /// <summary>
    /// <para>
    /// Expert: If there changes (committed or not) in the <see cref="IndexWriter"/> versus what the provided
    /// reader is searching, then open and return a new IndexReader searching both committed and
    /// uncommitted changes from the writer; else, return null (though, the current implementation
    /// never returns null).
    /// </para>
    /// <para>
    /// This provides "near real-time" searching, in that changes made during an <see cref="IndexWriter"/>
    /// session can be quickly made available for searching without closing the writer or calling
    /// <see cref="IndexWriter.Commit"/>.
    /// </para>
    /// <para>
    /// It's <i>near</i> real-time because there is no hard guarantee on how quickly you can get a
    /// new reader after making changes with IndexWriter. You'll have to experiment in your situation
    /// to determine if it's fast enough. As this is a new and experimental feature, please report back
    /// on your findings so we can learn, improve and iterate.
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
    /// However, if you attempt to reopen any of those readers, you'll hit an <c>Lucene.store.AlreadyClosedException</c>.
    /// </para>
    /// </summary>
    /// <returns>DirectoryReader that covers entire index plus all changes made so far by this
    ///     IndexWriter instance, or null if there are no new changes</returns>
    /// <param name="writer">The IndexWriter to open from</param>
    /// <param name="executorService">used to open segment readers in parallel</param>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public static DirectoryReader OpenIfChanged(DirectoryReader oldReader, IndexWriter writer, ExecutorService executorService)
    {
        return OpenIfChanged(oldReader, writer, true, executorService);
    }

    /// <summary>
    /// Expert: Opens a new reader, if there are any changes, controlling whether past deletions should
    /// be applied.
    /// </summary>
    /// <param name="writer">The IndexWriter to open from</param>
    /// <param name="applyAllDeletes">If true, all buffered deletes will be applied (made visible) in the
    ///     returned reader. If false, the deletes are not applied but remain buffered (in IndexWriter)
    ///     so that they will be applied in the future. Applying deletes can be costly, so if your app
    ///     can tolerate deleted documents being returned you might gain some performance by passing
    ///     false.</param>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    /// <seealso cref="OpenIfChanged(DirectoryReader, IndexWriter)"/>
    public static DirectoryReader OpenIfChanged(DirectoryReader oldReader, IndexWriter writer, bool applyAllDeletes)
    {
        DirectoryReader newReader = oldReader.DoOpenIfChanged(writer, applyAllDeletes);
        if (Asserts.Enabled && !(newReader != oldReader))
            throw new InvalidOperationException("newReader!=oldReader");
        return newReader;
    }

    /// <summary>
    /// Expert: Opens a new reader, if there are any changes, controlling whether past deletions should
    /// be applied.
    /// </summary>
    /// <param name="writer">The IndexWriter to open from</param>
    /// <param name="applyAllDeletes">If true, all buffered deletes will be applied (made visible) in the
    ///     returned reader. If false, the deletes are not applied but remain buffered (in IndexWriter)
    ///     so that they will be applied in the future. Applying deletes can be costly, so if your app
    ///     can tolerate deleted documents being returned you might gain some performance by passing
    ///     false.</param>
    /// <param name="executorService">used to open segment readers in parallel</param>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    /// <seealso cref="OpenIfChanged(DirectoryReader, IndexWriter)"/>
    public static DirectoryReader OpenIfChanged(DirectoryReader oldReader, IndexWriter writer, bool applyAllDeletes, ExecutorService executorService)
    {
        DirectoryReader newReader = oldReader.DoOpenIfChanged(writer, applyAllDeletes, executorService);
        if (Asserts.Enabled && !(newReader != oldReader))
            throw new InvalidOperationException("newReader!=oldReader");
        return newReader;
    }

    /// <summary>
    /// Returns all commit points that exist in the Directory. Normally, because the default is <see cref="KeepOnlyLastCommitDeletionPolicy"/>, there would be only one commit point. But if you're using a
    /// custom <see cref="IndexDeletionPolicy"/> then there could be many commits. Once you have a given
    /// commit, you can open a reader on it by calling <see cref="Lucene.Index.DirectoryReader.Open(IndexCommit)"/> There
    /// must be at least one commit in the Directory, else this method throws <see cref="IndexNotFoundException"/>. Note that if a commit is in progress while this method is running,
    /// that commit may or may not be returned.
    /// </summary>
    /// <returns>a sorted list of <see cref="IndexCommit"/>s, from oldest to latest.</returns>
    public static IList<IndexCommit> ListCommits(Directory dir)
    {
        string[] files = dir.ListAll();
        IList<IndexCommit> commits = new List<IndexCommit>();
        SegmentInfos latest = SegmentInfos.ReadLatestCommit(dir, 0);
        long currentGen = latest.Generation;
        commits.Add(new StandardDirectoryReader.ReaderCommit(null, latest, dir));
        for (int i = 0; i < files.Length; i++)
        {
            string fileName = files[i];
            if (fileName.StartsWith(IndexFileNames.Segments, StringComparison.Ordinal) && SegmentInfos.GenerationFromSegmentsFileName(fileName) < currentGen)
            {
                SegmentInfos sis = null;
                try
                {
                    // IOException allowed to throw there, in case
                    // segments_N is corrupt
                    sis = SegmentInfos.ReadCommit(dir, fileName, 0);
                }
                catch (FileNotFoundException)
                {
                }

                if (sis != null)
                {
                    commits.Add(new StandardDirectoryReader.ReaderCommit(null, sis, dir));
                }
            }
        }

        // Ensure that the commit points are sorted in ascending order.
        Collections.Sort(commits);
        return commits;
    }

    /// <summary>
    /// Returns <c>true</c> if an index likely exists at the specified directory. Note that if a
    /// corrupt index exists, or if an index in the process of committing the return value is not
    /// reliable.
    /// </summary>
    /// <param name="directory">the directory to check for an index</param>
    /// <returns><c>true</c> if an index exists; <c>false</c> otherwise</returns>
    public static bool IndexExists(Directory directory)
    {
        // LUCENE-2812, LUCENE-2727, LUCENE-4738: this logic will
        // return true in cases that should arguably be false,
        // such as only IW.prepareCommit has been called, or a
        // corrupt first commit, but it's too deadly to make
        // this logic "smarter" and risk accidentally returning
        // false due to various cases like file description
        // exhaustion, access denied, etc., because in that
        // case IndexWriter may delete the entire index.  It's
        // safer to err towards "index exists" than try to be
        // smart about detecting not-yet-fully-committed or
        // corrupt indices.  This means that IndexWriter will
        // throw an exception on such indices and the app must
        // resolve the situation manually:
        string[] files = directory.ListAll();
        string prefix = IndexFileNames.Segments + "_";
        foreach (string file in files)
        {
            if (file.StartsWith(prefix, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Expert: Constructs a <c>DirectoryReader</c> on the given subReaders.
    /// </summary>
    /// <param name="segmentReaders">the wrapped atomic index segment readers. This array is returned by
    ///     <c>GetSequentialSubReaders</c> and used to resolve the correct subreader for docID-based
    ///     methods. <b>Please note:</b> This array is <b>not</b> cloned and not protected for
    ///     modification outside of this reader. Subclasses of <c>DirectoryReader</c> should take care
    ///     to not allow modification of this internal array, e.g. <see cref="DoOpenIfChanged()"/>.</param>
    /// <param name="leafSorter">– a comparator for sorting leaf readers. If not <c>null</c>, this comparator
    ///     is used for sorting leaf readers.</param>
    protected DirectoryReader(Directory directory, LeafReader[] segmentReaders, IComparer<LeafReader> leafSorter) : base(segmentReaders, leafSorter)
    {
        this.directory = directory;
    }

    /// <summary>
    /// Returns the directory this index resides in.
    /// </summary>
    public Directory Directory
    {
        get
        {
            // Don't ensureOpen here -- in certain cases, when a
            // cloned/reopened reader needs to commit, it may call
            // this method on the closed original reader
            return directory;
        }
    }

    /// <summary>
    /// Implement this method to support <see cref="OpenIfChanged(DirectoryReader)"/>. If this reader does
    /// not support reopen, return <c>null</c>, so client code is happy. This should be consistent
    /// with <see cref="IsCurrent"/> (should always return <c>true</c>) if reopen is not supported.
    /// </summary>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    /// <returns>null if there are no changes; else, a new DirectoryReader instance.</returns>
    internal abstract DirectoryReader DoOpenIfChanged();
    /// <summary>
    /// Implement this method to support <see cref="OpenIfChanged(DirectoryReader)"/>. If this reader does
    /// not support reopen, return <c>null</c>, so client code is happy. This should be consistent
    /// with <see cref="IsCurrent"/> (should always return <c>true</c>) if reopen is not supported.
    /// ExecutorService provides intra-opening concurrency.
    /// </summary>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    /// <returns>null if there are no changes; else, a new DirectoryReader instance.</returns>
    internal abstract DirectoryReader DoOpenIfChanged(ExecutorService executorService);
    /// <summary>
    /// Implement this method to support <see cref="OpenIfChanged(DirectoryReader, IndexCommit)"/>. If this
    /// reader does not support reopen from a specific <see cref="IndexCommit"/>, throw <see cref="NotSupportedException"/>.
    /// </summary>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    /// <returns>null if there are no changes; else, a new DirectoryReader instance.</returns>
    internal abstract DirectoryReader DoOpenIfChanged(IndexCommit commit);
    /// <summary>
    /// Implement this method to support <see cref="OpenIfChanged(DirectoryReader, IndexCommit)"/>. If this
    /// reader does not support reopen from a specific <see cref="IndexCommit"/>, throw <see cref="NotSupportedException"/>. ExecutorService provides intra-opening concurrency.
    /// </summary>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    /// <returns>null if there are no changes; else, a new DirectoryReader instance.</returns>
    internal abstract DirectoryReader DoOpenIfChanged(IndexCommit commit, ExecutorService executorService);
    /// <summary>
    /// Implement this method to support <see cref="OpenIfChanged(DirectoryReader, IndexWriter, bool)"/>.
    /// If this reader does not support reopen from <see cref="IndexWriter"/>, throw <see cref="NotSupportedException"/>.
    /// </summary>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    /// <returns>null if there are no changes; else, a new DirectoryReader instance.</returns>
    internal abstract DirectoryReader DoOpenIfChanged(IndexWriter writer, bool applyAllDeletes);
    /// <summary>
    /// Implement this method to support <see cref="OpenIfChanged(DirectoryReader, IndexWriter, bool)"/>.
    /// If this reader does not support reopen from <see cref="IndexWriter"/>, throw <see cref="NotSupportedException"/>. ExecutorService used to open segment readers in parallel.
    /// </summary>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    /// <returns>null if there are no changes; else, a new DirectoryReader instance.</returns>
    internal abstract DirectoryReader DoOpenIfChanged(IndexWriter writer, bool applyAllDeletes, ExecutorService executorService);
    /// <summary>
    /// <para>
    /// Version number when this IndexReader was opened.
    /// </para>
    /// <para>
    /// This method returns the version recorded in the commit that the reader opened. This version
    /// is advanced every time a change is made with <see cref="IndexWriter"/>.
    /// </para>
    /// </summary>
    public abstract long Version { get; }
    /// <summary>
    /// <para>
    /// Check whether any new changes have occurred to the index since this reader was opened.
    /// </para>
    /// <para>
    /// If this reader was created by calling <see cref="Open(Directory)"/>, then this method checks if any further
    /// commits (see <see cref="IndexWriter.Commit"/>) have occurred in the directory.
    /// </para>
    /// <para>
    /// If instead this reader is a near real-time reader (ie, obtained by a call to <see cref="Lucene.Index.DirectoryReader.Open(IndexWriter)"/>, or by calling <see cref="OpenIfChanged(DirectoryReader)"/> on a near real-time
    /// reader), then this method checks if either a new commit has occurred, or any new uncommitted
    /// changes have taken place via the writer. Note that even if the writer has only performed
    /// merging, this method will still return false.
    /// </para>
    /// <para>
    /// In any event, if this returns false, you should call <see cref="OpenIfChanged(DirectoryReader)"/> to get a new
    /// reader that sees the changes.
    /// </para>
    /// </summary>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    public abstract bool IsCurrent();
    /// <summary>
    /// Expert: return the IndexCommit that this reader has opened.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public abstract IndexCommit IndexCommit { get; }
}
