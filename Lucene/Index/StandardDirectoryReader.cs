using System.Text;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// Default implementation of <see cref="DirectoryReader"/>.
/// </summary>
public sealed class StandardDirectoryReader : DirectoryReader
{
    internal readonly IndexWriter writer;
    internal readonly SegmentInfos segmentInfos;
    private readonly bool applyAllDeletes;
    private readonly bool writeAllDeletes;
    /// <summary>
    /// package private constructor, called only from static open() methods.
    /// </summary>
    internal StandardDirectoryReader(Directory directory, IReadOnlyList<LeafReader> readers, IndexWriter writer, SegmentInfos sis, IComparer<LeafReader> leafSorter, bool applyAllDeletes, bool writeAllDeletes) : base(directory, readers.ToArray(), leafSorter)
    {
        this.writer = writer;
        this.segmentInfos = sis;
        this.applyAllDeletes = applyAllDeletes;
        this.writeAllDeletes = writeAllDeletes;
        cacheHelper = new AnonymousCacheHelper(this);
    }

    internal static DirectoryReader Open(Directory directory, IndexCommit commit, IComparer<LeafReader> leafSorter, ExecutorService executor)
    {
        return Open(directory, Lucene.Util.Version.MinSupportedMajor, commit, leafSorter, executor);
    }

    /// <summary>
    /// called from DirectoryReader.open(...) methods
    /// </summary>
    internal static DirectoryReader Open(Directory directory, int minSupportedMajorVersion, IndexCommit commit, IComparer<LeafReader> leafSorter, ExecutorService executor)
    {
        return new AnonymousFindSegmentsFile(directory, minSupportedMajorVersion, executor, leafSorter).Run(commit);
    }

    private sealed class AnonymousFindSegmentsFile : SegmentInfos.FindSegmentsFile<DirectoryReader>
    {
        protected override DirectoryReader DoBody(string segmentFileName)
        {
            if (minSupportedMajorVersion > Lucene.Util.Version.Latest.Major || minSupportedMajorVersion < 0)
            {
                throw new ArgumentException("minSupportedMajorVersion must be positive and <= " + Lucene.Util.Version.Latest.Major + " but was: " + minSupportedMajorVersion);
            }

            SegmentInfos sis = SegmentInfos.ReadCommit(directory, segmentFileName, minSupportedMajorVersion);
            SegmentReader[] readers = CreateSegmentReaders(sis, null, executor);
            try
            {
                // This may throw CorruptIndexException if there are too many docs, so
                // it must be inside try clause so we close readers in that case:
                return new StandardDirectoryReader(directory, readers, null, sis, leafSorter, false, false);
            }
            catch (Exception t)
            {
                IOUtils.CloseWhileSuppressingExceptions(t, readers);
                throw;
            }
        }

        private new readonly Directory directory;
        private readonly int minSupportedMajorVersion;
        private readonly ExecutorService executor;
        private readonly IComparer<LeafReader> leafSorter;
        public AnonymousFindSegmentsFile(Directory directory, int minSupportedMajorVersion, ExecutorService executor, IComparer<LeafReader> leafSorter) : base(directory)
        {
            this.directory = directory;
            this.minSupportedMajorVersion = minSupportedMajorVersion;
            this.executor = executor;
            this.leafSorter = leafSorter;
        }
    }

    /// <summary>
    /// Used by near real-time search
    /// </summary>
    internal static StandardDirectoryReader Open(IndexWriter writer, IOFunction<SegmentCommitInfo, SegmentReader> readerFunction, SegmentInfos infos, bool applyAllDeletes, bool writeAllDeletes)
    {
        // IndexWriter synchronizes externally before calling
        // us, which ensures infos will not change; so there's
        // no need to process segments in reverse order
        int numSegments = infos.Count();
        IList<SegmentReader> readers = new List<SegmentReader>(numSegments);
        Directory dir = writer.Directory;
        SegmentInfos segmentInfos = infos.Clone();
        int infosUpto = 0;
        try
        {
            for (int i = 0; i < numSegments; i++)
            {
                // NOTE: important that we use infos not
                // segmentInfos here, so that we are passing the
                // actual instance of SegmentInfoPerCommit in
                // IndexWriter's segmentInfos:
                SegmentCommitInfo info = infos.GetInfo(i);
                if (Asserts.Enabled && !(info.Info.Dir == dir))
                    throw new InvalidOperationException("info.info.dir==dir");
                SegmentReader reader = readerFunction(info);
                if (reader.NumDocs > 0 || writer.Config.mergePolicy.KeepFullyDeletedSegment(() => reader))
                {
                    // Steal the ref:
                    readers.Add(reader);
                    infosUpto++;
                }
                else
                {
                    reader.DecRef();
                    segmentInfos.Remove(infosUpto);
                }
            }

            writer.IncRefDeleter(segmentInfos);
            return new StandardDirectoryReader(dir, readers.ToArray(), writer, segmentInfos, writer.Config.LeafSorter, applyAllDeletes, writeAllDeletes);
        }
        catch (Exception t)
        {
            try
            {
                IOUtils.ApplyToAll(readers, v => v.DecRef());
            }
            catch (Exception t1)
            {
                t.AddSuppressed(t1);
            }

            throw;
        }
    }

    /// <summary>
    /// This constructor is only used for <see cref="DoOpenIfChanged(SegmentInfos, ExecutorService)"/> and
    /// NRT replication
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public static DirectoryReader Open(Directory directory, SegmentInfos infos, IReadOnlyList<LeafReader> oldReaders, IComparer<LeafReader> leafSorter, ExecutorService executor)
    {
        SegmentReader[] newReaders = CreateSegmentReaders(infos, oldReaders, executor);
        return new StandardDirectoryReader(directory, newReaders, null, infos, leafSorter, false, false);
    }

    /// <summary>
    /// Creates segment readers, will prefer to reuse existing segment readers if possible *
    /// </summary>
    private static SegmentReader[] CreateSegmentReaders(SegmentInfos sis, IReadOnlyList<LeafReader> oldReaders, ExecutorService executor)
    {
        // we put the old SegmentReaders in a map, that allows us
        // to lookup a reader using its segment name
        IDictionary<string, int> previousSegmentReaders = MapPreviousReaders(oldReaders);
        SegmentReader[] readers = new SegmentReader[sis.Count()];
        if (executor != null)
        {
            IList<IFuture<SegmentReader>> futures = new List<IFuture<SegmentReader>>();
            for (int i = sis.Count() - 1; i >= 0; i--)
            {
                SegmentCommitInfo commitInfo = sis.GetInfo(i);
                SegmentReader oldReader = GetOldSegmentReader(oldReaders, previousSegmentReaders.TryGetValue(commitInfo.Info.Name, out int oldReaderIndex) ? oldReaderIndex : (int?)null, commitInfo);
                futures.Add(executor.Submit(() => CreateOrReuseSegmentReader(commitInfo, oldReader, sis.IndexCreatedVersionMajor)));
            }

            Exception firstException = null;
            for (int i = 0; i < futures.Count; i++)
            {
                try
                {
                    readers[sis.Count() - 1 - i] = futures[i].Get();
                }
                catch (Exception e) when (e is ExecutionException or System.Threading.ThreadInterruptedException)
                {
                    // If there is an exception creating the reader we still process
                    // the rest of the completed futures to allow us to close created readers
                    if (firstException == null)
                        firstException = new Exception(e.Message, e);
                }
            }

            if (firstException != null)
            {
                // If its a new reader decRef should close... otherwise old readers we will remove the new
                // refs that were created
                DecRefWhileSuppressingException(firstException, readers);
                // Unwrap IOExceptions
                Exception cause = firstException.GetCause();
                if (cause is ExecutionException && cause.GetCause() is IOException)
                {
                    throw (IOException)cause.GetCause();
                }

                throw firstException;
            }
        }
        else
        {
            // No Executor Service has been passed in fallback to sequentially processing on the caller
            // thread
            try
            {
                for (int i = sis.Count() - 1; i >= 0; i--)
                {
                    SegmentCommitInfo commitInfo = sis.GetInfo(i);
                    SegmentReader oldReader = GetOldSegmentReader(oldReaders, previousSegmentReaders.TryGetValue(commitInfo.Info.Name, out int oldReaderIndex) ? oldReaderIndex : (int?)null, commitInfo);
                    readers[i] = CreateOrReuseSegmentReader(commitInfo, oldReader, sis.IndexCreatedVersionMajor);
                }
            }
            catch (Exception t)
            {
                DecRefWhileSuppressingException(t, readers);
                throw;
            }
        }

        return readers;
    }

    private static IDictionary<string, int> MapPreviousReaders(IReadOnlyList<LeafReader> oldReaders)
    {
        IDictionary<string, int> previousSegmentReaders = Collections.EmptyMap<string, int>();
        if (oldReaders != null)
        {
            previousSegmentReaders = new Dictionary<string, int>(oldReaders.Count);
            // create a Map SegmentName->SegmentReader
            for (int i = 0, c = oldReaders.Count; i < c; i++)
            {
                SegmentReader sr = (SegmentReader)oldReaders[i];
                previousSegmentReaders.Put(sr.SegmentName, i);
            }
        }

        return previousSegmentReaders;
    }

    private static SegmentReader GetOldSegmentReader(IReadOnlyList<LeafReader> oldReaders, int? oldReaderIndex, SegmentCommitInfo commitInfo)
    {
        SegmentReader oldReader;
        if (oldReaderIndex == null)
        {
            // this is a new segment, no old SegmentReader can be reused
            oldReader = null;
        }
        else
        {
            // there is an old reader for this segment - we'll try to reopen it
            oldReader = (SegmentReader)oldReaders[oldReaderIndex.IntValue()];
        }

        // Make a best effort to detect when the app illegally "rm -rf" their
        // index while a reader was open, and then called openIfChanged:
        if (oldReader != null && Arrays.Equals(commitInfo.Info.Id, oldReader.SegmentInfo.Info.Id) == false)
        {
            throw new InvalidOperationException("same segment " + commitInfo.Info.Name + " has invalid doc count change; likely you are re-opening a reader after illegally removing index files yourself and building a new index in their place.  Use IndexWriter.deleteAll or open a new IndexWriter using OpenMode.CREATE instead");
        }

        return oldReader;
    }

    private static SegmentReader CreateOrReuseSegmentReader(SegmentCommitInfo commitInfo, SegmentReader oldReader, int indexCreatedVersionMajor)
    {
        SegmentReader newReader;
        if (oldReader == null || commitInfo.Info.UseCompoundFile != oldReader.SegmentInfo.Info.UseCompoundFile)
        {
            // this is a new reader; in case we hit an exception we can decRef it safely
            newReader = new SegmentReader(commitInfo, indexCreatedVersionMajor, IOContext.Default);
        }
        else
        {
            if (oldReader.isNRT)
            {
                // We must load liveDocs/DV updates from disk:
                IBits liveDocs = commitInfo.HasDeletions ? commitInfo.Info.Codec.LiveDocsFormat.ReadLiveDocs(commitInfo.Info.Dir, commitInfo, IOContext.Readonce) : null;
                newReader = new SegmentReader(commitInfo, oldReader, liveDocs, liveDocs, commitInfo.Info.MaxDoc - commitInfo.DelCount, false);
            }
            else
            {
                if (oldReader.SegmentInfo.DelGen == commitInfo.DelGen && oldReader.SegmentInfo.FieldInfosGen == commitInfo.FieldInfosGen)
                {
                    // No change; this reader will be shared between
                    // the old and the new one, so we must incRef
                    // it:
                    oldReader.IncRef();
                    newReader = oldReader;
                }
                else
                {
                    // Steal the ref returned by SegmentReader ctor:
                    if (Asserts.Enabled && !(commitInfo.Info.Dir == oldReader.SegmentInfo.Info.Dir))
                        throw new InvalidOperationException("commitInfo.info.dir==oldReader.GetSegmentInfo().info.dir");
                    if (oldReader.SegmentInfo.DelGen == commitInfo.DelGen)
                    {
                        // only DV updates
                        newReader = new SegmentReader(commitInfo, oldReader, oldReader.LiveDocs, oldReader.HardLiveDocs, oldReader.NumDocs, false); // this is not an NRT reader!
                    }
                    else
                    {
                        // both DV and liveDocs have changed
                        IBits liveDocs = commitInfo.HasDeletions ? commitInfo.Info.Codec.LiveDocsFormat.ReadLiveDocs(commitInfo.Info.Dir, commitInfo, IOContext.Readonce) : null;
                        newReader = new SegmentReader(commitInfo, oldReader, liveDocs, liveDocs, commitInfo.Info.MaxDoc - commitInfo.DelCount, false);
                    }
                }
            }
        }

        return newReader;
    }

    // TODO: move somewhere shared if it's useful elsewhere
    private static void DecRefWhileSuppressingException(Exception t, SegmentReader[] readers)
    {
        foreach (SegmentReader reader in readers)
        {
            if (reader != null)
            {
                try
                {
                    reader.DecRef();
                }
                catch (Exception rt)
                {
                    t.AddSuppressed(rt);
                }
            }
        }
    }

    public override string ToString()
    {
        StringBuilder buffer = new StringBuilder();
        buffer.Append(GetType().GetSimpleName());
        buffer.Append('(');
        string segmentsFile = segmentInfos.SegmentsFileName;
        if (segmentsFile != null)
        {
            buffer.Append(segmentsFile).Append(":").Append(segmentInfos.Version);
        }

        if (writer != null)
        {
            buffer.Append(":nrt");
        }

        foreach (LeafReader r in SequentialSubReaders)
        {
            buffer.Append(' ');
            buffer.Append(r);
        }

        buffer.Append(')');
        return buffer.ToString();
    }

    internal override DirectoryReader DoOpenIfChanged()
    {
        return DoOpenIfChanged((IndexCommit)null, null);
    }

    internal override DirectoryReader DoOpenIfChanged(ExecutorService executorService)
    {
        return DoOpenIfChanged((IndexCommit)null, executorService);
    }

    internal override DirectoryReader DoOpenIfChanged(IndexCommit commit)
    {
        EnsureOpen();
        // If we were obtained by writer.getReader(), re-ask the
        // writer to get a new reader.
        if (writer != null)
        {
            return DoOpenFromWriter(commit, null);
        }
        else
        {
            return DoOpenNoWriter(commit, null);
        }
    }

    internal override DirectoryReader DoOpenIfChanged(IndexCommit commit, ExecutorService executorService)
    {
        EnsureOpen();
        // If we were obtained by writer.getReader(), re-ask the
        // writer to get a new reader.
        if (writer != null)
        {
            return DoOpenFromWriter(commit, executorService);
        }
        else
        {
            return DoOpenNoWriter(commit, executorService);
        }
    }

    internal override DirectoryReader DoOpenIfChanged(IndexWriter writer, bool applyAllDeletes)
    {
        EnsureOpen();
        if (writer == this.writer && applyAllDeletes == this.applyAllDeletes)
        {
            return DoOpenFromWriter(null, null);
        }
        else
        {
            return writer.GetReader(applyAllDeletes, writeAllDeletes);
        }
    }

    internal override DirectoryReader DoOpenIfChanged(IndexWriter writer, bool applyAllDeletes, ExecutorService executorService)
    {
        EnsureOpen();
        if (writer == this.writer && applyAllDeletes == this.applyAllDeletes)
        {
            return DoOpenFromWriter(null, executorService);
        }
        else
        {
            return writer.GetReader(applyAllDeletes, writeAllDeletes);
        }
    }

    private DirectoryReader DoOpenFromWriter(IndexCommit commit, ExecutorService executorService)
    {
        if (commit != null)
        {
            return DoOpenFromCommit(commit, executorService);
        }

        if (writer.NrtIsCurrent(segmentInfos))
        {
            return null;
        }

        DirectoryReader reader = writer.GetReader(applyAllDeletes, writeAllDeletes);
        // If in fact no changes took place, return null:
        if (reader.Version == segmentInfos.Version)
        {
            reader.DecRef();
            return null;
        }

        return reader;
    }

    private DirectoryReader DoOpenNoWriter(IndexCommit commit, ExecutorService executorService)
    {
        if (commit == null)
        {
            if (IsCurrent())
            {
                return null;
            }
        }
        else
        {
            if (directory != commit.Directory)
            {
                throw new IOException("the specified commit does not match the specified Directory");
            }

            if (segmentInfos != null && commit.SegmentsFileName.Equals(segmentInfos.SegmentsFileName))
            {
                return null;
            }
        }

        return DoOpenFromCommit(commit, executorService);
    }

    private DirectoryReader DoOpenFromCommit(IndexCommit commit, ExecutorService executorService)
    {
        return new AnonymousFindSegmentsFile1(directory, executorService, this).Run(commit);
    }

    private sealed class AnonymousFindSegmentsFile1 : SegmentInfos.FindSegmentsFile<DirectoryReader>
    {
        protected override DirectoryReader DoBody(string segmentFileName)
        {
            SegmentInfos infos = SegmentInfos.ReadCommit(directory, segmentFileName);
            return this.pclass.DoOpenIfChanged(infos, executorService);
        }

        private new readonly Directory directory;
        private readonly ExecutorService executorService;
        private readonly StandardDirectoryReader pclass;

        public AnonymousFindSegmentsFile1(Directory directory, ExecutorService executorService, StandardDirectoryReader pclass) : base(directory)
        {
            this.directory = directory;
            this.executorService = executorService;
            this.pclass = pclass;
        }
    }

    internal DirectoryReader DoOpenIfChanged(SegmentInfos infos, ExecutorService executorService)
    {
        return StandardDirectoryReader.Open(directory, infos, SequentialSubReaders, subReadersSorter, executorService);
    }

    public override long Version
    {
        get
        {
            EnsureOpen();
            return segmentInfos.Version;
        }
    }

    /// <summary>
    /// Return the <see cref="SegmentInfos"/> for this reader.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public SegmentInfos SegmentInfos => segmentInfos;

    public override bool IsCurrent()
    {
        EnsureOpen();
        if (writer == null || writer.IsClosed)
        {
            // Fully read the segments file: this ensures that it's
            // completely written so that if
            // IndexWriter.prepareCommit has been called (but not
            // yet commit), then the reader will still see itself as
            // current:
            SegmentInfos sis = SegmentInfos.ReadLatestCommit(directory);
            // we loaded SegmentInfos from the directory
            return sis.Version == segmentInfos.Version;
        }
        else
        {
            return writer.NrtIsCurrent(segmentInfos);
        }
    }

    protected internal override void DoClose()
    {
        IDisposable decRefDeleter = WrapperUtils.Create(() =>
        {
            if (writer != null)
            {
                try
                {
                    writer.DecRefDeleter(segmentInfos);
                }
                catch (ObjectDisposedException)
                {
                }
            }
        });
        try
        {
            // try to close each reader, even if an exception is thrown
            IEnumerable<IndexReader> sequentialSubReaders = SequentialSubReaders;
            IOUtils.ApplyToAll(sequentialSubReaders, v => v.DecRef());
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, decRefDeleter);
            throw;
        }

        decRefDeleter.Dispose();
    }

    public override IndexCommit IndexCommit
    {
        get
        {
            EnsureOpen();
            return new ReaderCommit(this, segmentInfos, directory);
        }
    }

    internal sealed class ReaderCommit : IndexCommit
    {
        private string segmentsFileName;
        internal ICollection<string> files;
        internal Directory dir;
        internal long generation;
        internal readonly IDictionary<string, string> userData;
        private readonly int segmentCount;
        private readonly StandardDirectoryReader reader;
        internal ReaderCommit(StandardDirectoryReader reader, SegmentInfos infos, Directory dir)
        {
            segmentsFileName = infos.SegmentsFileName;
            this.dir = dir;
            userData = infos.UserData;
            files = Collections.UnmodifiableCollection(infos.GetFiles(true));
            generation = infos.Generation;
            segmentCount = infos.Count();
            // NOTE: we intentionally do not incRef this!  Else we'd need to make IndexCommit Closeable...
            this.reader = reader;
        }

        public override string ToString()
        {
            return "StandardDirectoryReader.ReaderCommit(" + segmentsFileName + " files=" + JavaText.Format(files) + ")";
        }

        public override int SegmentCount => segmentCount;

        public override string SegmentsFileName => segmentsFileName;

        public override ICollection<string> FileNames => files;

        public override Directory Directory => dir;

        public override long Generation => generation;

        public override bool IsDeleted => false;

        public override IDictionary<string, string> UserData => userData;

        public override void Delete()
        {
            throw new NotSupportedException("This IndexCommit does not support deletions");
        }

        internal override StandardDirectoryReader Reader => reader;
    }

    private readonly CopyOnWriteArraySet<IndexReader.ClosedListener> readerClosedListeners = new CopyOnWriteArraySet<IndexReader.ClosedListener>();
    private readonly ICacheHelper cacheHelper;
    private sealed class AnonymousCacheHelper : ICacheHelper
    {
        private readonly IndexReader.CacheKey cacheKey = new IndexReader.CacheKey();
        public IndexReader.CacheKey Key => cacheKey;

        public void AddClosedListener(IndexReader.ClosedListener listener)
        {
            this.pclass.EnsureOpen();
            this.pclass.readerClosedListeners.Add(listener);
        }

        private readonly StandardDirectoryReader pclass;
        public AnonymousCacheHelper(StandardDirectoryReader pclass)
        {
            this.pclass = pclass;
        }
    }

    protected override void NotifyReaderClosedListeners()
    {
        lock (readerClosedListeners)
        {
            IOUtils.ApplyToAll(readerClosedListeners, (l) => l(cacheHelper.Key));
        }
    }

    public override ICacheHelper ReaderCacheHelper => cacheHelper;
}
