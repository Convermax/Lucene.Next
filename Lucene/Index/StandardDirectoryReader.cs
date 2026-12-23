using J2N;
using J2N.Collections;
using J2N.IO;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading;
using J2N.Threading.Atomic;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Index;
public sealed class StandardDirectoryReader : Lucene.Index.DirectoryReader
{
    internal readonly Lucene.Index.IndexWriter writer;
    internal readonly SegmentInfos segmentInfos;
    private readonly bool applyAllDeletes;
    private readonly bool writeAllDeletes;
    /// <summary>
    /// package private constructor, called only from static open() methods.
    /// </summary>
    internal StandardDirectoryReader(Lucene.Store.Directory directory, IReadOnlyList<LeafReader> readers, Lucene.Index.IndexWriter writer, SegmentInfos sis, IComparer<LeafReader> leafSorter, bool applyAllDeletes, bool writeAllDeletes) : base(directory, readers.ToArray(), leafSorter)
    {
        this.writer = writer;
        this.segmentInfos = sis;
        this.applyAllDeletes = applyAllDeletes;
        this.writeAllDeletes = writeAllDeletes;
        cacheHelper = new AnonymousCacheHelper(this);
    }

    internal static Lucene.Index.DirectoryReader Open(Lucene.Store.Directory directory, IndexCommit commit, IComparer<LeafReader> leafSorter, ExecutorService executor)
    {
        return Open(directory, Lucene.Util.Version.MIN_SUPPORTED_MAJOR, commit, leafSorter, executor);
    }

    /// <summary>
    /// called from DirectoryReader.open(...) methods
    /// </summary>
    internal static Lucene.Index.DirectoryReader Open(Lucene.Store.Directory directory, int minSupportedMajorVersion, IndexCommit commit, IComparer<LeafReader> leafSorter, ExecutorService executor)
    {
        return new AnonymousFindSegmentsFile(directory, minSupportedMajorVersion, executor, leafSorter).Run(commit);
    }

    private sealed class AnonymousFindSegmentsFile : SegmentInfos.FindSegmentsFile<Lucene.Index.DirectoryReader>
    {
        protected override Lucene.Index.DirectoryReader DoBody(string segmentFileName)
        {
            if (minSupportedMajorVersion > Util.Version.LATEST.major || minSupportedMajorVersion < 0)
            {
                throw new ArgumentException("minSupportedMajorVersion must be positive and <= " + Util.Version.LATEST.major + " but was: " + minSupportedMajorVersion);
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

        private readonly Lucene.Store.Directory directory;
        private readonly int minSupportedMajorVersion;
        private readonly ExecutorService executor;
        private readonly IComparer<LeafReader> leafSorter;
        public AnonymousFindSegmentsFile(Lucene.Store.Directory directory, int minSupportedMajorVersion, ExecutorService executor, IComparer<LeafReader> leafSorter) : base(directory)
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
    internal static StandardDirectoryReader Open(Lucene.Index.IndexWriter writer, IOFunction<SegmentCommitInfo, SegmentReader> readerFunction, SegmentInfos infos, bool applyAllDeletes, bool writeAllDeletes)
    {
        // IndexWriter synchronizes externally before calling
        // us, which ensures infos will not change; so there's
        // no need to process segments in reverse order
        int numSegments = infos.Count();
        IList<SegmentReader> readers = new List<SegmentReader>(numSegments);
        Lucene.Store.Directory dir = writer.GetDirectory();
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
                SegmentCommitInfo info = infos.Info(i);
                if (!(info.info.dir == dir))
                    throw new InvalidOperationException("info.info.dir==dir");
                SegmentReader reader = readerFunction(info);
                if (reader.NumDocs() > 0 || writer.GetConfig().mergePolicy.KeepFullyDeletedSegment((() => reader)))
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
            return new StandardDirectoryReader(dir, readers.ToArray(), writer, segmentInfos, writer.GetConfig().GetLeafSorter(), applyAllDeletes, writeAllDeletes);
        }
        catch (Exception t)
        {
            try
            {
                IOUtils.ApplyToAll(readers, v=>v.DecRef());
            }
            catch (Exception t1)
            {
                t.AddSuppressed(t1);
            }

            throw;
        }
    }

    /// <summary>
    /// This constructor is only used for {@link #doOpenIfChanged(SegmentInfos, ExecutorService)} and
    /// NRT replication
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public static Lucene.Index.DirectoryReader Open(Lucene.Store.Directory directory, SegmentInfos infos, IReadOnlyList<LeafReader> oldReaders, IComparer<LeafReader> leafSorter, ExecutorService executor)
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
            IList<Future<SegmentReader>> futures = new List<Future<SegmentReader>>();
            for (int i = sis.Count() - 1; i >= 0; i--)
            {
                SegmentCommitInfo commitInfo = sis.Info(i);
                SegmentReader oldReader = GetOldSegmentReader(oldReaders, previousSegmentReaders.TryGetValue(commitInfo.info.name, out int oldReaderIndex) ? oldReaderIndex : (int?)null, commitInfo);
                futures.Add(executor.Submit((() => CreateOrReuseSegmentReader(commitInfo, oldReader, sis.GetIndexCreatedVersionMajor()))));
            }

            Exception firstException = null;
            for (int i = 0; i < futures.Count; i++)
            {
                try
                {
                    readers[sis.Count() - 1 - i] = futures[i].Get();
                }
                catch (ExecutionException e)
                {
                    // If there is an exception creating the reader we still process
                    // the rest of the completed futures to allow us to close created readers
                    if (firstException == null)
                        firstException = new Exception(nameof(ThreadAbortException), e);
                }
                catch (ThreadAbortException e)
                {
                    // If there is an exception creating the reader we still process
                    // the rest of the completed futures to allow us to close created readers
                    if (firstException == null)
                        firstException = new Exception(nameof(ThreadAbortException), e);
                }
            }

            if (firstException != null)
            {
                // If its a new reader decRef should close... otherwise old readers we will remove the new
                // refs that were created
                DecRefWhileSuppressingException(firstException, readers);
                // Unwrap IOExceptions
                Exception cause = firstException.GetCause();
                if (cause is ExecutionException && (cause).GetCause() is System.IO.IOException)
                {
                    throw (System.IO.IOException)((cause).GetCause());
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
                    SegmentCommitInfo commitInfo = sis.Info(i);
                    SegmentReader oldReader = GetOldSegmentReader(oldReaders, previousSegmentReaders.TryGetValue(commitInfo.info.name, out int oldReaderIndex) ? oldReaderIndex : (int?)null, commitInfo);
                    readers[i] = CreateOrReuseSegmentReader(commitInfo, oldReader, sis.GetIndexCreatedVersionMajor());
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
                SegmentReader sr = (SegmentReader)(oldReaders[i]);
                previousSegmentReaders.Put(sr.GetSegmentName(), i);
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
            oldReader = (SegmentReader)(oldReaders[oldReaderIndex.IntValue()]);
        }

        // Make a best effort to detect when the app illegally "rm -rf" their
        // index while a reader was open, and then called openIfChanged:
        if (oldReader != null && DummyArrays.Equals(commitInfo.info.GetId(), oldReader.GetSegmentInfo().info.GetId()) == false)
        {
            throw new InvalidOperationException("same segment " + commitInfo.info.name + " has invalid doc count change; likely you are re-opening a reader after illegally removing index files yourself and building a new index in their place.  Use IndexWriter.deleteAll or open a new IndexWriter using OpenMode.CREATE instead");
        }

        return oldReader;
    }

    private static SegmentReader CreateOrReuseSegmentReader(SegmentCommitInfo commitInfo, SegmentReader oldReader, int indexCreatedVersionMajor)
    {
        SegmentReader newReader;
        if (oldReader == null || commitInfo.info.GetUseCompoundFile() != oldReader.GetSegmentInfo().info.GetUseCompoundFile())
        {
            // this is a new reader; in case we hit an exception we can decRef it safely
            newReader = new SegmentReader(commitInfo, indexCreatedVersionMajor, IOContext.DEFAULT);
        }
        else
        {
            if (oldReader.isNRT)
            {
                // We must load liveDocs/DV updates from disk:
                Bits liveDocs = commitInfo.HasDeletions() ? commitInfo.info.GetCodec().LiveDocsFormat().ReadLiveDocs(commitInfo.info.dir, commitInfo, IOContext.READONCE) : null;
                newReader = new SegmentReader(commitInfo, oldReader, liveDocs, liveDocs, commitInfo.info.MaxDoc() - commitInfo.GetDelCount(), false);
            }
            else
            {
                if (oldReader.GetSegmentInfo().GetDelGen() == commitInfo.GetDelGen() && oldReader.GetSegmentInfo().GetFieldInfosGen() == commitInfo.GetFieldInfosGen())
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
                    if (!(commitInfo.info.dir == oldReader.GetSegmentInfo().info.dir))
                        throw new InvalidOperationException("commitInfo.info.dir==oldReader.GetSegmentInfo().info.dir");
                    if (oldReader.GetSegmentInfo().GetDelGen() == commitInfo.GetDelGen())
                    {
                        // only DV updates
                        newReader = new SegmentReader(commitInfo, oldReader, oldReader.GetLiveDocs(), oldReader.GetHardLiveDocs(), oldReader.NumDocs(), false); // this is not an NRT reader!
                    }
                    else
                    {
                        // both DV and liveDocs have changed
                        Bits liveDocs = commitInfo.HasDeletions() ? commitInfo.info.GetCodec().LiveDocsFormat().ReadLiveDocs(commitInfo.info.dir, commitInfo, IOContext.READONCE) : null;
                        newReader = new SegmentReader(commitInfo, oldReader, liveDocs, liveDocs, commitInfo.info.MaxDoc() - commitInfo.GetDelCount(), false);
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
        string segmentsFile = segmentInfos.GetSegmentsFileName();
        if (segmentsFile != null)
        {
            buffer.Append(segmentsFile).Append(":").Append(segmentInfos.GetVersion());
        }

        if (writer != null)
        {
            buffer.Append(":nrt");
        }

        foreach (LeafReader r in GetSequentialSubReaders())
        {
            buffer.Append(' ');
            buffer.Append(r);
        }

        buffer.Append(')');
        return buffer.ToString();
    }

    internal override Lucene.Index.DirectoryReader DoOpenIfChanged()
    {
        return DoOpenIfChanged((IndexCommit)(null), null);
    }

    internal override Lucene.Index.DirectoryReader DoOpenIfChanged(ExecutorService executorService)
    {
        return DoOpenIfChanged((IndexCommit)(null), executorService);
    }

    internal override Lucene.Index.DirectoryReader DoOpenIfChanged(IndexCommit commit)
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

    internal override Lucene.Index.DirectoryReader DoOpenIfChanged(IndexCommit commit, ExecutorService executorService)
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

    internal override Lucene.Index.DirectoryReader DoOpenIfChanged(Lucene.Index.IndexWriter writer, bool applyAllDeletes)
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

    internal override Lucene.Index.DirectoryReader DoOpenIfChanged(Lucene.Index.IndexWriter writer, bool applyAllDeletes, ExecutorService executorService)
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

    private Lucene.Index.DirectoryReader DoOpenFromWriter(IndexCommit commit, ExecutorService executorService)
    {
        if (commit != null)
        {
            return DoOpenFromCommit(commit, executorService);
        }

        if (writer.NrtIsCurrent(segmentInfos))
        {
            return null;
        }

        Lucene.Index.DirectoryReader reader = writer.GetReader(applyAllDeletes, writeAllDeletes);
        // If in fact no changes took place, return null:
        if (reader.GetVersion() == segmentInfos.GetVersion())
        {
            reader.DecRef();
            return null;
        }

        return reader;
    }

    private Lucene.Index.DirectoryReader DoOpenNoWriter(IndexCommit commit, ExecutorService executorService)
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
            if (directory != commit.GetDirectory())
            {
                throw new System.IO.IOException("the specified commit does not match the specified Directory");
            }

            if (segmentInfos != null && commit.GetSegmentsFileName().Equals(segmentInfos.GetSegmentsFileName()))
            {
                return null;
            }
        }

        return DoOpenFromCommit(commit, executorService);
    }

    private Lucene.Index.DirectoryReader DoOpenFromCommit(IndexCommit commit, ExecutorService executorService)
    {
        return new AnonymousFindSegmentsFile1(directory, executorService, this).Run(commit);
    }

    private sealed class AnonymousFindSegmentsFile1 : SegmentInfos.FindSegmentsFile<Lucene.Index.DirectoryReader>
    {
        protected override Lucene.Index.DirectoryReader DoBody(string segmentFileName)
        {
            SegmentInfos infos = SegmentInfos.ReadCommit(directory, segmentFileName);
            return this.pclass.DoOpenIfChanged(infos, executorService);
        }

        private readonly Lucene.Store.Directory directory;
        private readonly ExecutorService executorService;
        private readonly StandardDirectoryReader pclass;

        public AnonymousFindSegmentsFile1(Lucene.Store.Directory directory, ExecutorService executorService, StandardDirectoryReader pclass) : base(directory)
        {
            this.directory = directory;
            this.executorService = executorService;
            this.pclass = pclass;
        }
    }

    internal Lucene.Index.DirectoryReader DoOpenIfChanged(SegmentInfos infos, ExecutorService executorService)
    {
        return StandardDirectoryReader.Open(directory, infos, GetSequentialSubReaders(), subReadersSorter, executorService);
    }

    public override long GetVersion()
    {
        EnsureOpen();
        return segmentInfos.GetVersion();
    }

    /// <summary>
    /// Return the {@link SegmentInfos} for this reader.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public SegmentInfos GetSegmentInfos()
    {
        return segmentInfos;
    }

    public override bool IsCurrent()
    {
        EnsureOpen();
        if (writer == null || writer.IsClosed())
        {
            // Fully read the segments file: this ensures that it's
            // completely written so that if
            // IndexWriter.prepareCommit has been called (but not
            // yet commit), then the reader will still see itself as
            // current:
            SegmentInfos sis = SegmentInfos.ReadLatestCommit(directory);
            // we loaded SegmentInfos from the directory
            return sis.GetVersion() == segmentInfos.GetVersion();
        }
        else
        {
            return writer.NrtIsCurrent(segmentInfos);
        }
    }

    public override void DoClose()
    {
        IDisposable decRefDeleter = WrapperUtils.Create(() =>
        {
            if (writer != null)
            {
                try
                {
                    writer.DecRefDeleter(segmentInfos);
                }
                catch (ObjectDisposedException _)
                {
                }
            }
        });
        try
        {
            // try to close each reader, even if an exception is thrown
            IEnumerable<IndexReader> sequentialSubReaders = GetSequentialSubReaders();
            IOUtils.ApplyToAll(sequentialSubReaders, v=>v.DecRef());
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, decRefDeleter);
            throw;
        }

        decRefDeleter.Dispose();
    }

    public override IndexCommit GetIndexCommit()
    {
        EnsureOpen();
        return new ReaderCommit(this, segmentInfos, directory);
    }

    internal sealed class ReaderCommit : IndexCommit
    {
        private string segmentsFileName;
        internal ICollection<string> files;
        internal Lucene.Store.Directory dir;
        internal long generation;
        internal readonly IDictionary<string, string> userData;
        private readonly int segmentCount;
        private readonly StandardDirectoryReader reader;
        internal ReaderCommit(StandardDirectoryReader reader, SegmentInfos infos, Lucene.Store.Directory dir)
        {
            segmentsFileName = infos.GetSegmentsFileName();
            this.dir = dir;
            userData = infos.GetUserData();
            files = Collections.UnmodifiableCollection(infos.Files(true));
            generation = infos.GetGeneration();
            segmentCount = infos.Count();
            // NOTE: we intentionally do not incRef this!  Else we'd need to make IndexCommit Closeable...
            this.reader = reader;
        }

        public override string ToString()
        {
            return "StandardDirectoryReader.ReaderCommit(" + segmentsFileName + " files=" + files + ")";
        }

        public override int GetSegmentCount()
        {
            return segmentCount;
        }

        public override string GetSegmentsFileName()
        {
            return segmentsFileName;
        }

        public override ICollection<string> GetFileNames()
        {
            return files;
        }

        public override Lucene.Store.Directory GetDirectory()
        {
            return dir;
        }

        public override long GetGeneration()
        {
            return generation;
        }

        public override bool IsDeleted()
        {
            return false;
        }

        public override IDictionary<string, string> GetUserData()
        {
            return userData;
        }

        public override void Delete()
        {
            throw new NotSupportedException("This IndexCommit does not support deletions");
        }

        internal override StandardDirectoryReader GetReader()
        {
            return reader;
        }
    }

    private readonly CopyOnWriteArraySet<Lucene.Index.IndexReader.ClosedListener> readerClosedListeners = new CopyOnWriteArraySet<Lucene.Index.IndexReader.ClosedListener>();
    private readonly CacheHelper cacheHelper;
    private sealed class AnonymousCacheHelper : CacheHelper
    {
        private readonly Lucene.Index.IndexReader.CacheKey cacheKey = new Lucene.Index.IndexReader.CacheKey();
        public Lucene.Index.IndexReader.CacheKey GetKey()
        {
            return cacheKey;
        }

        public void AddClosedListener(Lucene.Index.IndexReader.ClosedListener listener)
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
            IOUtils.ApplyToAll(readerClosedListeners, ((l) => l(cacheHelper.GetKey())));
        }
    }

    public override CacheHelper GetReaderCacheHelper()
    {
        return cacheHelper;
    }
}
