using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Index;
public sealed class StandardDirectoryReader : Org.Apache.Lucene.Index.DirectoryReader
{
    internal readonly Org.Apache.Lucene.Index.IndexWriter writer;
    internal readonly SegmentInfos segmentInfos;
    private readonly bool applyAllDeletes;
    private readonly bool writeAllDeletes;
    /// <summary>
    /// package private constructor, called only from static open() methods.
    /// </summary>
    internal StandardDirectoryReader(Org.Apache.Lucene.Store.Directory directory, LeafReader[] readers, Org.Apache.Lucene.Index.IndexWriter writer, SegmentInfos sis, IComparer<LeafReader> leafSorter, bool applyAllDeletes, bool writeAllDeletes) : base(directory, readers, leafSorter)
    {
        this.writer = writer;
        this.segmentInfos = sis;
        this.applyAllDeletes = applyAllDeletes;
        this.writeAllDeletes = writeAllDeletes;
    }

    internal static Org.Apache.Lucene.Index.DirectoryReader Open(Org.Apache.Lucene.Store.Directory directory, IndexCommit commit, IComparer<LeafReader> leafSorter)
    {
        return Open(directory, Version.MIN_SUPPORTED_MAJOR, commit, leafSorter);
    }

    /// <summary>
    /// called from DirectoryReader.open(...) methods
    /// </summary>
    internal static Org.Apache.Lucene.Index.DirectoryReader Open(Org.Apache.Lucene.Store.Directory directory, int minSupportedMajorVersion, IndexCommit commit, IComparer<LeafReader> leafSorter)
    {
        return new AnonymousFindSegmentsFile(directory, minSupportedMajorVersion, leafSorter).Run(commit);
    }

    private sealed class AnonymousFindSegmentsFile : SegmentInfos.FindSegmentsFile<Org.Apache.Lucene.Index.DirectoryReader>
    {
        protected override Org.Apache.Lucene.Index.DirectoryReader DoBody(string segmentFileName)
        {
            if (minSupportedMajorVersion > Version.LATEST.major || minSupportedMajorVersion < 0)
            {
                throw new ArgumentException("minSupportedMajorVersion must be positive and <= " + Version.LATEST.major + " but was: " + minSupportedMajorVersion);
            }

            SegmentInfos sis = SegmentInfos.ReadCommit(directory, segmentFileName, minSupportedMajorVersion);
            SegmentReader[] readers = new SegmentReader[sis.Count()];
            bool success = false;
            try
            {
                for (int i = sis.Count() - 1; i >= 0; i--)
                {
                    readers[i] = new SegmentReader(sis.Info(i), sis.GetIndexCreatedVersionMajor(), IOContext.DEFAULT);
                }

                // This may throw CorruptIndexException if there are too many docs, so
                // it must be inside try clause so we close readers in that case:
                Org.Apache.Lucene.Index.DirectoryReader reader = new StandardDirectoryReader(directory, readers, null, sis, leafSorter, false, false);
                success = true;
                return reader;
            }
            finally
            {
                if (success == false)
                {
                    IOUtils.CloseWhileHandlingException(readers);
                }
            }
        }

        private readonly Org.Apache.Lucene.Store.Directory directory;
        private readonly int minSupportedMajorVersion;
        private readonly IComparer<LeafReader> leafSorter;
        public AnonymousFindSegmentsFile(Org.Apache.Lucene.Store.Directory directory, int minSupportedMajorVersion, IComparer<LeafReader> leafSorter) : base(directory)
        {
            this.directory = directory;
            this.minSupportedMajorVersion = minSupportedMajorVersion;
            this.leafSorter = leafSorter;
        }
    }

    /// <summary>
    /// Used by near real-time search
    /// </summary>
    internal static StandardDirectoryReader Open(Org.Apache.Lucene.Index.IndexWriter writer, IOFunction<SegmentCommitInfo, SegmentReader> readerFunction, SegmentInfos infos, bool applyAllDeletes, bool writeAllDeletes)
    {
        // IndexWriter synchronizes externally before calling
        // us, which ensures infos will not change; so there's
        // no need to process segments in reverse order
        int numSegments = infos.Count();
        IList<SegmentReader> readers = new List(numSegments);
        Org.Apache.Lucene.Store.Directory dir = writer.GetDirectory();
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
                    Debug.Fail("info.info.dir==dir");
                SegmentReader reader = readerFunction.Apply(info);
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
            StandardDirectoryReader result = new StandardDirectoryReader(dir, readers.ToArray(new SegmentReader[readers.Count]), writer, segmentInfos, writer.GetConfig().GetLeafSorter(), applyAllDeletes, writeAllDeletes);
            return result;
        }
        catch (Exception t)
        {
            try
            {
                IOUtils.ApplyToAll(readers, SegmentReader.DecRef());
            }
            catch (Exception t1)
            {
                t.AddSuppressed(t1);
            }

            throw t;
        }
    }

    /// <summary>
    /// This constructor is only used for {@link #doOpenIfChanged(SegmentInfos)}, as well as NRT
    /// replication.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public static Org.Apache.Lucene.Index.DirectoryReader Open(Org.Apache.Lucene.Store.Directory directory, SegmentInfos infos, IList<LeafReader> oldReaders, IComparer<LeafReader> leafSorter)
    {
        // we put the old SegmentReaders in a map, that allows us
        // to lookup a reader using its segment name
        Dictionary<string, int> segmentReaders = Collections.EmptyMap();
        if (oldReaders != null)
        {
            segmentReaders = CollectionUtil.NewHashMap(oldReaders.Count);
            // create a Map SegmentName->SegmentReader
            for (int i = 0, c = oldReaders.Count; i < c; i++)
            {
                SegmentReader sr = (SegmentReader)(oldReaders[i]);
                segmentReaders.Put(sr.GetSegmentName(), Integer.ValueOf(i));
            }
        }

        SegmentReader[] newReaders = new SegmentReader[infos.Count()];
        for (int i = infos.Count() - 1; i >= 0; i--)
        {
            SegmentCommitInfo commitInfo = infos.Info(i);
            // find SegmentReader for this segment
            int oldReaderIndex = segmentReaders[commitInfo.info.name];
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

            bool success = false;
            try
            {
                SegmentReader newReader;
                if (oldReader == null || commitInfo.info.GetUseCompoundFile() != oldReader.GetSegmentInfo().info.GetUseCompoundFile())
                {
                    // this is a new reader; in case we hit an exception we can decRef it safely
                    newReader = new SegmentReader(commitInfo, infos.GetIndexCreatedVersionMajor(), IOContext.DEFAULT);
                    newReaders[i] = newReader;
                }
                else
                {
                    if (oldReader.isNRT)
                    {
                        // We must load liveDocs/DV updates from disk:
                        Bits liveDocs = commitInfo.HasDeletions() ? commitInfo.info.GetCodec().LiveDocsFormat().ReadLiveDocs(commitInfo.info.dir, commitInfo, IOContext.READONCE) : null;
                        newReaders[i] = new SegmentReader(commitInfo, oldReader, liveDocs, liveDocs, commitInfo.info.MaxDoc() - commitInfo.GetDelCount(), false);
                    }
                    else
                    {
                        if (oldReader.GetSegmentInfo().GetDelGen() == commitInfo.GetDelGen() && oldReader.GetSegmentInfo().GetFieldInfosGen() == commitInfo.GetFieldInfosGen())
                        {
                            // No change; this reader will be shared between
                            // the old and the new one, so we must incRef
                            // it:
                            oldReader.IncRef();
                            newReaders[i] = oldReader;
                        }
                        else
                        {
                            // Steal the ref returned by SegmentReader ctor:
                            if (!(commitInfo.info.dir == oldReader.GetSegmentInfo().info.dir))
                                Debug.Fail("commitInfo.info.dir==oldReader.GetSegmentInfo().info.dir");
                            if (oldReader.GetSegmentInfo().GetDelGen() == commitInfo.GetDelGen())
                            {
                                // only DV updates
                                newReaders[i] = new SegmentReader(commitInfo, oldReader, oldReader.GetLiveDocs(), oldReader.GetHardLiveDocs(), oldReader.NumDocs(), false); // this is not an NRT reader!
                            }
                            else
                            {
                                // both DV and liveDocs have changed
                                Bits liveDocs = commitInfo.HasDeletions() ? commitInfo.info.GetCodec().LiveDocsFormat().ReadLiveDocs(commitInfo.info.dir, commitInfo, IOContext.READONCE) : null;
                                newReaders[i] = new SegmentReader(commitInfo, oldReader, liveDocs, liveDocs, commitInfo.info.MaxDoc() - commitInfo.GetDelCount(), false);
                            }
                        }
                    }
                }

                success = true;
            }
            finally
            {
                if (!success)
                {
                    DecRefWhileHandlingException(newReaders);
                }
            }
        }

        return new StandardDirectoryReader(directory, newReaders, null, infos, leafSorter, false, false);
    }

    // TODO: move somewhere shared if it's useful elsewhere
    private static void DecRefWhileHandlingException(SegmentReader[] readers)
    {
        foreach (SegmentReader reader in readers)
        {
            if (reader != null)
            {
                try
                {
                    reader.DecRef();
                }
                catch (Exception t)
                {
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

    protected override Org.Apache.Lucene.Index.DirectoryReader DoOpenIfChanged()
    {
        return DoOpenIfChanged((IndexCommit)(null));
    }

    protected override Org.Apache.Lucene.Index.DirectoryReader DoOpenIfChanged(IndexCommit commit)
    {
        EnsureOpen();
        // If we were obtained by writer.getReader(), re-ask the
        // writer to get a new reader.
        if (writer != null)
        {
            return DoOpenFromWriter(commit);
        }
        else
        {
            return DoOpenNoWriter(commit);
        }
    }

    protected override Org.Apache.Lucene.Index.DirectoryReader DoOpenIfChanged(Org.Apache.Lucene.Index.IndexWriter writer, bool applyAllDeletes)
    {
        EnsureOpen();
        if (writer == this.writer && applyAllDeletes == this.applyAllDeletes)
        {
            return DoOpenFromWriter(null);
        }
        else
        {
            return writer.GetReader(applyAllDeletes, writeAllDeletes);
        }
    }

    private Org.Apache.Lucene.Index.DirectoryReader DoOpenFromWriter(IndexCommit commit)
    {
        if (commit != null)
        {
            return DoOpenFromCommit(commit);
        }

        if (writer.NrtIsCurrent(segmentInfos))
        {
            return null;
        }

        Org.Apache.Lucene.Index.DirectoryReader reader = writer.GetReader(applyAllDeletes, writeAllDeletes);
        // If in fact no changes took place, return null:
        if (reader.GetVersion() == segmentInfos.GetVersion())
        {
            reader.DecRef();
            return null;
        }

        return reader;
    }

    private Org.Apache.Lucene.Index.DirectoryReader DoOpenNoWriter(IndexCommit commit)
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

        return DoOpenFromCommit(commit);
    }

    private Org.Apache.Lucene.Index.DirectoryReader DoOpenFromCommit(IndexCommit commit)
    {
        return new AnonymousFindSegmentsFile1(directory, this).Run(commit);
    }

    private sealed class AnonymousFindSegmentsFile1 : SegmentInfos.FindSegmentsFile<Org.Apache.Lucene.Index.DirectoryReader>
    {
        protected override Org.Apache.Lucene.Index.DirectoryReader DoBody(string segmentFileName)
        {
            SegmentInfos infos = SegmentInfos.ReadCommit(directory, segmentFileName);
            return this.pclass.DoOpenIfChanged(infos);
        }

        private readonly Org.Apache.Lucene.Store.Directory directory;
        private readonly StandardDirectoryReader pclass;
        public AnonymousFindSegmentsFile1(Org.Apache.Lucene.Store.Directory directory, StandardDirectoryReader pclass) : base(directory)
        {
            this.directory = directory;
            this.pclass = pclass;
        }
    }

    internal Org.Apache.Lucene.Index.DirectoryReader DoOpenIfChanged(SegmentInfos infos)
    {
        return StandardDirectoryReader.Open(directory, infos, GetSequentialSubReaders(), subReadersSorter);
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

    protected override void DoClose()
    {
        IDisposable decRefDeleter = (() =>
        {
            if (writer != null)
            {
                try
                {
                    writer.DecRefDeleter(segmentInfos);
                }
                catch (ObjectDisposedException ex)
                {
                }
            }
        });
        using (IDisposable finalizer = decRefDeleter)
        {
            // try to close each reader, even if an exception is thrown
            IList<LeafReader> sequentialSubReaders = GetSequentialSubReaders();
            IOUtils.ApplyToAll(sequentialSubReaders, LeafReader.DecRef());
        }
    }

    public override IndexCommit GetIndexCommit()
    {
        EnsureOpen();
        return new ReaderCommit(this, segmentInfos, directory);
    }

    internal sealed class ReaderCommit : IndexCommit
    {
        private string segmentsFileName;
        internal Collection<string> files;
        internal Org.Apache.Lucene.Store.Directory dir;
        internal long generation;
        internal readonly Dictionary<string, string> userData;
        private readonly int segmentCount;
        private readonly StandardDirectoryReader reader;
        internal ReaderCommit(StandardDirectoryReader reader, SegmentInfos infos, Org.Apache.Lucene.Store.Directory dir)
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

        public override Collection<string> GetFileNames()
        {
            return files;
        }

        public override Org.Apache.Lucene.Store.Directory GetDirectory()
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

        public override Dictionary<string, string> GetUserData()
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

    private readonly HashSet<Org.Apache.Lucene.Index.IndexReader.ClosedListener> readerClosedListeners = new CopyOnWriteArraySet();
    private readonly CacheHelper cacheHelper = new AnonymousCacheHelper(this);
    private sealed class AnonymousCacheHelper : CacheHelper
    {
        private readonly Org.Apache.Lucene.Index.IndexReader.CacheKey cacheKey = new Org.Apache.Lucene.Index.IndexReader.CacheKey();
        public Org.Apache.Lucene.Index.IndexReader.CacheKey GetKey()
        {
            return cacheKey;
        }

        public void AddClosedListener(Org.Apache.Lucene.Index.IndexReader.ClosedListener listener)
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
            IOUtils.ApplyToAll(readerClosedListeners, ((l) => l.OnClose(cacheHelper.GetKey())));
        }
    }

    public override CacheHelper GetReaderCacheHelper()
    {
        return cacheHelper;
    }
}
