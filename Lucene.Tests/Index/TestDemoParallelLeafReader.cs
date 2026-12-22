using Lucene.Document;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Store;
using static Lucene.Tests.Store.MockDirectoryWrapper;
using Lucene.Tests.Util;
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
using ConcurrentCollections;

namespace Lucene.Index;
public class TestDemoParallelLeafReader : LuceneTestCase
{
    internal static readonly bool DEBUG = false;
    internal abstract class ReindexingReader : IDisposable
    {
        /// <summary>
        /// Key used to store the current schema gen in the SegmentInfo diagnostics
        /// </summary>
        public static readonly string SCHEMA_GEN_KEY = "schema_gen";
        public readonly Lucene.Index.IndexWriter w;
        public readonly ReaderManager mgr;
        private readonly Lucene.Store.Directory indexDir;
        private readonly System.IO.FileSystemInfo segsPath;
        /// <summary>
        /// Which segments have been closed, but their parallel index is not yet not removed.
        /// </summary>
        private readonly ConcurrentHashSet<SegmentIDAndGen> closedSegments = new ConcurrentHashSet<SegmentIDAndGen>();
        /// <summary>
        /// Holds currently open parallel readers for each segment.
        /// </summary>
        private readonly IDictionary<SegmentIDAndGen, LeafReader> parallelReaders = new ConcurrentDictionary<SegmentIDAndGen, LeafReader>();
        internal virtual void PrintRefCounts()
        {
            DummySystem.@out.Println("All refCounts:");
            foreach (KeyValuePair<SegmentIDAndGen, LeafReader> ent in parallelReaders.EntrySet())
            {
                DummySystem.@out.Println("  " + ent.GetKey() + " " + ent.GetValue() + " refCount=" + ent.GetValue().GetRefCount());
            }
        }

        public ReindexingReader(System.IO.FileSystemInfo root, long currentSchemaGen)
        {
            // Normal index is stored under "index":
            indexDir = OpenDirectory(root.Resolve("index"));
            // Per-segment parallel indices are stored under subdirs "segs":
            segsPath = root.Resolve("segs");
            Files.CreateDirectories(segsPath);
            Lucene.Index.IndexWriterConfig iwc = GetIndexWriterConfig();
            iwc.SetMergePolicy(new ReindexingMergePolicy(this, iwc.GetMergePolicy()));
            if (DEBUG)
            {
                DummySystem.@out.Println("TEST: use IWC:\n" + iwc);
            }

            w = new Lucene.Index.IndexWriter(indexDir, iwc);
            w.GetConfig().SetMergedSegmentWarmer(((reader) =>
            {
                // This will build the parallel index for the merged segment before the merge
                // becomes visible, so reopen delay is only due to
                // newly flushed segments:
                if (DEBUG)
                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST: now warm " + reader);
                // TODO: it's not great that we pass false here; it means we close the reader &
                // reopen again for NRT reader; still we did "warm" by
                // building the parallel index, if necessary
                // building the parallel index, if necessary
                GetParallelLeafReader(reader, false, GetCurrentSchemaGen());
            }));
            // start with empty commit:
            w.Commit();
            mgr = new ReaderManager(new ParallelLeafDirectoryReader(this, currentSchemaGen, DirectoryReader.Open(w)));
        }

        protected abstract Lucene.Index.IndexWriterConfig GetIndexWriterConfig();
        /// <summary>
        /// Optional method to validate that the provided parallel reader in fact reflects the changes in
        /// schemaGen.
        /// </summary>
        protected virtual void CheckParallelReader(LeafReader reader, LeafReader parallelReader, long schemaGen)
        {
        }

        /// <summary>
        /// Override to customize Directory impl.
        /// </summary>
        protected virtual Lucene.Store.Directory OpenDirectory(System.IO.FileSystemInfo path)
        {
            return FSDirectory.Open(path);
        }

        public virtual void Commit()
        {
            w.Commit();
        }

        internal virtual LeafReader GetCurrentReader(LeafReader reader, long schemaGen)
        {
            LeafReader parallelReader = GetParallelLeafReader(reader, true, schemaGen);
            if (parallelReader != null)
            {
                // We should not be embedding one ParallelLeafReader inside another:
                AssertFalse(parallelReader is ParallelLeafReader);
                AssertFalse(reader is ParallelLeafReader);
                // NOTE: important that parallelReader is first, so if there are field name overlaps,
                // because changes to the schema
                // overwrote existing field names, it wins:
                LeafReader newReader = new AnonymousParallelLeafReader(false, parallelReader, reader);
                // Because ParallelLeafReader does its own (extra) incRef:
                parallelReader.DecRef();
                return newReader;
            }
            else
            {
                // This segment was already current as of currentSchemaGen:
                return reader;
            }
        }

        private sealed class AnonymousParallelLeafReader : ParallelLeafReader
        {
            public AnonymousParallelLeafReader(bool closeSubReaders, params LeafReader[] readers) : base(closeSubReaders, readers)
            {
            }
            public override Bits GetLiveDocs()
            {
                return GetParallelReaders()[1].GetLiveDocs();
            }

            public override int NumDocs()
            {
                return GetParallelReaders()[1].NumDocs();
            }
        }

        private class ParallelLeafDirectoryReader : FilterDirectoryReader
        {
            public ParallelLeafDirectoryReader(ReindexingReader pclass, long currentSchemaGen, Lucene.Index.DirectoryReader @in) : base(@in, new AnonymousLuceneIndexFilterDirectoryReaderSubReaderWrapper(pclass, currentSchemaGen))
            {
                this.pclass = pclass;
            }

            private sealed class AnonymousLuceneIndexFilterDirectoryReaderSubReaderWrapper : FilterDirectoryReader.SubReaderWrapper
            {
                internal readonly long currentSchemaGen;

                public AnonymousLuceneIndexFilterDirectoryReaderSubReaderWrapper(ReindexingReader pclass, long currentSchemaGen)
                {
                    this.pclass = pclass;
                    this.currentSchemaGen = currentSchemaGen;
                }

                public override LeafReader Wrap(LeafReader reader)
                {
                    try
                    {
                        return this.pclass.GetCurrentReader(reader, currentSchemaGen);
                    }
                    catch (System.IO.IOException ioe)
                    {
                        // TODO: must close on exc here:
                        throw new Exception(nameof(IOException), ioe);
                    }
                }
                private readonly ReindexingReader pclass;

            }

            protected override Lucene.Index.DirectoryReader DoWrapDirectoryReader(Lucene.Index.DirectoryReader @in)
            {
                return new ParallelLeafDirectoryReader(pclass, pclass.GetCurrentSchemaGen(), @in);
            }

            public override void DoClose()
            {
                Exception firstExc = null;
                foreach (LeafReader r in GetSequentialSubReaders())
                {
                    if (r is ParallelLeafReader)
                    {
                        // try to close each reader, even if an exception is thrown
                        try
                        {
                            r.DecRef();
                        }
                        catch (Exception t)
                        {
                            if (firstExc == null)
                            {
                                firstExc = t;
                            }
                        }
                    }
                }

                // Also close in, so it decRef's the SegmentInfos
                try
                {
                    @in.DoClose();
                }
                catch (Exception t)
                {
                    if (firstExc == null)
                    {
                        firstExc = t;
                    }
                }

                // throw the first exception
                if (firstExc != null)
                {
                    throw IOUtils.RethrowAlways(firstExc);
                }
            }

            public override CacheHelper GetReaderCacheHelper()
            {
                return null;
            }

            private readonly ReindexingReader pclass;
        }

        public virtual void Dispose()
        {
            w.Dispose();
            if (DEBUG)
                DummySystem.@out.Println("TEST: after close writer index=" + SegmentInfos.ReadLatestCommit(indexDir));
            /*
             DirectoryReader r = mgr.acquire();
             try {
             TestUtil.checkReader(r);
             } finally {
             mgr.release(r);
             }
             */
            mgr.Dispose();
            PruneOldSegments(true);
            AssertNoExtraSegments();
            indexDir.Dispose();
        }

        // Make sure we deleted all parallel indices for segments that are no longer in the main index:
        private void AssertNoExtraSegments()
        {
            HashSet<string> liveIDs = new HashSet<string>();
            foreach (SegmentCommitInfo info in SegmentInfos.ReadLatestCommit(indexDir))
            {
                string idString = StringHelper.IdToString(info.info.GetId());
                liveIDs.Add(idString);
            }

            // At this point (closing) the only segments in closedSegments should be the still-live ones:
            foreach (SegmentIDAndGen segIDGen in closedSegments)
            {
                AssertTrue(liveIDs.Contains(segIDGen.segID));
            }

            bool fail = false;
            foreach (System.IO.FileSystemInfo path in SegSubDirs(segsPath))
            {
                SegmentIDAndGen segIDGen = new SegmentIDAndGen(path.GetFileName().ToString());
                if (liveIDs.Contains(segIDGen.segID) == false)
                {
                    if (DEBUG)
                        DummySystem.@out.Println("TEST: fail seg=" + path.GetFileName() + " is not live but still has a parallel index");
                    fail = true;
                }
            }

            AssertFalse(fail);
        }

        private class SegmentIDAndGen
        {
            public readonly string segID;
            public readonly long schemaGen;
            public SegmentIDAndGen(string segID, long schemaGen)
            {
                this.segID = segID;
                this.schemaGen = schemaGen;
            }

            public SegmentIDAndGen(string s)
            {
                string[] parts = s.Split("_");
                if (parts.Length != 2)
                {
                    throw new ArgumentException("invalid SegmentIDAndGen \"" + s + "\"");
                }

                // TODO: better checking of segID?
                segID = parts[0];
                schemaGen = long.Parse(parts[1]);
            }

            public override int GetHashCode()
            {
                return (int)((segID.GetHashCode() * schemaGen));
            }

            public override bool Equals(object _other)
            {
                if (_other is SegmentIDAndGen other)
                {
                    return segID.Equals(other.segID) && schemaGen == other.schemaGen;
                }
                else
                {
                    return false;
                }
            }

            public override string ToString()
            {
                return segID + "_" + schemaGen;
            }
        }

        private class ParallelReaderClosed/* : IndexReader.ClosedListener*/
        {
            private readonly SegmentIDAndGen segIDGen;
            private readonly Lucene.Store.Directory dir;
            public ParallelReaderClosed(ReindexingReader pclass, SegmentIDAndGen segIDGen, Lucene.Store.Directory dir)
            {
                this.pclass = pclass;
                this.segIDGen = segIDGen;
                this.dir = dir;
            }

            public virtual void OnClose(IndexReader.CacheKey ignored)
            {
                try
                {
                    // TODO: make this sync finer, i.e. just the segment + schemaGen
                    lock (this)
                    {
                        if (DEBUG)
                            DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST: now close parallel parLeafReader dir=" + dir + " segIDGen=" + segIDGen);
                        this.pclass.parallelReaders.Remove(segIDGen);
                        dir.Dispose();
                        this.pclass.closedSegments.Add(segIDGen);
                    }
                }
                catch (System.IO.IOException ioe)
                {
                    DummySystem.@out.Println("TEST: hit IOExc closing dir=" + dir);
                    ioe.PrintStackTrace(DummySystem.@out);
                    throw new Exception(nameof(IOException), ioe);
                }
            }

            private readonly ReindexingReader pclass;
        }

        // Returns a ref
        internal virtual LeafReader GetParallelLeafReader(LeafReader leaf, bool doCache, long schemaGen)
        {
            if (!(leaf is SegmentReader))
                throw new InvalidOperationException("leafisSegmentReader");
            Lucene.Index.SegmentInfo info = ((SegmentReader)(leaf)).GetSegmentInfo().info;
            long infoSchemaGen = GetSchemaGen(info);
            if (DEBUG)
                DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST: getParallelLeafReader: " + leaf + " infoSchemaGen=" + infoSchemaGen + " vs schemaGen=" + schemaGen + " doCache=" + doCache);
            if (infoSchemaGen == schemaGen)
            {
                if (DEBUG)
                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST: segment is already current schemaGen=" + schemaGen + "; skipping");
                return null;
            }

            if (infoSchemaGen > schemaGen)
            {
                throw new InvalidOperationException("segment infoSchemaGen (" + infoSchemaGen + ") cannot be greater than requested schemaGen (" + schemaGen + ")");
            }

            SegmentIDAndGen segIDGen = new SegmentIDAndGen(StringHelper.IdToString(info.GetId()), schemaGen);
            // While loop because the parallel reader may be closed out from under us, so we must retry:
            while (true)
            {
                // TODO: make this sync finer, i.e. just the segment + schemaGen
                lock (this)
                {
                    LeafReader? parReader = parallelReaders.GetValueOrDefaultNullable(segIDGen);
                    if (!(doCache || parReader == null))
                        throw new InvalidOperationException("doCache||parReader==null");
                    if (parReader == null)
                    {
                        System.IO.FileSystemInfo leafIndex = segsPath.Resolve(segIDGen.ToString());
                        Lucene.Store.Directory dir = OpenDirectory(leafIndex);
                        if (SlowFileExists(dir, "done") == false)
                        {
                            if (DEBUG)
                                DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST: build segment index for " + leaf + " " + segIDGen + " (source: " + info.GetDiagnostics()["source"] + ") dir=" + leafIndex);
                            if (dir.ListAll().Length != 0)
                            {
                                // It crashed before finishing last time:
                                if (DEBUG)
                                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST: remove old incomplete index files: " + leafIndex);
                                IOUtils.Rm(leafIndex);
                            }

                            Reindex(infoSchemaGen, schemaGen, leaf, dir);
                            // Marker file, telling us this index is in fact done.  This way if we crash while
                            // doing the reindexing for a given segment, we will
                            // later try again:
                            dir.CreateOutput("done", this.pclass.IOContext.DEFAULT).Dispose();
                        }
                        else
                        {
                            if (DEBUG)
                                DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST: segment index already exists for " + leaf + " " + segIDGen + " (source: " + info.GetDiagnostics()["source"] + ") dir=" + leafIndex);
                        }

                        if (DEBUG)
                            DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST: now check index " + dir);
                        SegmentInfos infos = SegmentInfos.ReadLatestCommit(dir);
                        if (!(infos.Count() == 1))
                            throw new InvalidOperationException("infos.Count==1");
                        LeafReader parLeafReader = new SegmentReader(infos.Info(0), Version.LATEST.major, this.pclass.IOContext.DEFAULT);
                        if (DEBUG)
                            DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST: opened parallel reader: " + parLeafReader);
                        if (doCache)
                        {
                            parallelReaders.Put(segIDGen, parLeafReader);
                            // Our id+gen could have been previously closed, e.g. if it was a merged segment that
                            // was warmed, so we must clear this else
                            // the pruning may remove our directory:
                            closedSegments.TryRemove(segIDGen);
                            parLeafReader.GetReaderCacheHelper().AddClosedListener(new ParallelReaderClosed(this, segIDGen, dir).OnClose);
                        }
                        else
                        {
                            // Used only for merged segment warming:
                            // Messy: we close this reader now, instead of leaving open for reuse:
                            if (DEBUG)
                                DummySystem.@out.Println("TEST: now decRef non cached refCount=" + parLeafReader.GetRefCount());
                            parLeafReader.DecRef();
                            dir.Dispose();
                            // Must do this after dir is closed, else another thread could "rm -rf" while we are
                            // closing (which makes MDW.close's
                            // checkIndex angry):
                            closedSegments.Add(segIDGen);
                        }

                        parReader = parLeafReader;
                    }
                    else
                    {
                        if (parReader.TryIncRef() == false)
                        {
                            // We failed: this reader just got closed by another thread, e.g. refresh thread
                            // opening a new reader, so this reader is now
                            // closed and we must try again.
                            if (DEBUG)
                                DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST: tryIncRef failed for " + parReader + "; retry");
                            parReader = null;
                            continue;
                        }

                        if (DEBUG)
                            DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST: use existing already opened parReader=" + parReader + " refCount=" + parReader.GetRefCount()); // checkParallelReader(leaf, parReader, schemaGen);
                    }

                    // We return the new reference to caller
                    return parReader;
                }
            }
        }

        // TODO: we could pass a writer already opened...?
        protected abstract void Reindex(long oldSchemaGen, long newSchemaGen, LeafReader reader, Lucene.Store.Directory parallelDir);
        /// <summary>
        /// Returns the gen for the current schema.
        /// </summary>
        protected abstract long GetCurrentSchemaGen();
        /// <summary>
        /// Returns the gen that should be merged, meaning those changes will be folded back into the
        /// main index.
        /// </summary>
        protected virtual long GetMergingSchemaGen()
        {
            return GetCurrentSchemaGen();
        }

        /// <summary>
        /// Removes the parallel index that are no longer in the last commit point. We can't remove this
        /// when the parallel reader is closed because it may still be referenced by the last commit.
        /// </summary>
        private void PruneOldSegments(bool removeOldGens)
        {
            SegmentInfos lastCommit = SegmentInfos.ReadLatestCommit(indexDir);
            if (DEBUG)
                DummySystem.@out.Println("TEST: prune");
            HashSet<string> liveIDs = new HashSet<string>();
            foreach (SegmentCommitInfo info in lastCommit)
            {
                string idString = StringHelper.IdToString(info.info.GetId());
                liveIDs.Add(idString);
            }

            long currentSchemaGen = GetCurrentSchemaGen();
            if (Files.Exists(segsPath))
            {
                foreach (System.IO.FileSystemInfo path in SegSubDirs(segsPath))
                {
                    if (Files.IsDirectory(path))
                    {
                        SegmentIDAndGen segIDGen = new SegmentIDAndGen(path.GetFileName().ToString());
                        if (!(segIDGen.schemaGen <= currentSchemaGen))
                            throw new InvalidOperationException("segIDGen.schemaGen<=currentSchemaGen");
                        if (liveIDs.Contains(segIDGen.segID) == false && (closedSegments.Contains(segIDGen) || (removeOldGens && segIDGen.schemaGen < currentSchemaGen)))
                        {
                            if (DEBUG)
                                DummySystem.@out.Println("TEST: remove " + segIDGen);
                            try
                            {
                                IOUtils.Rm(path);
                                closedSegments.TryRemove(segIDGen);
                            }
                            catch (System.IO.IOException ioe)
                            {
                                // OK, we'll retry later
                                if (DEBUG)
                                    DummySystem.@out.Println("TEST: ignore ioe during delete " + path + ":" + ioe);
                            }
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Just replaces the sub-readers with parallel readers, so reindexed fields are merged into new
        /// segments.
        /// </summary>
        private class ReindexingMergePolicy : FilterMergePolicy
        {
            private readonly ReindexingReader pclass;
            internal class ReindexingOneMerge : Lucene.Index.MergePolicy.OneMerge
            {
                internal readonly IList<ParallelLeafReader> parallelReaders = new List<ParallelLeafReader>();
                internal readonly long schemaGen;
                internal ReindexingOneMerge(ReindexingReader pclass, IList<SegmentCommitInfo> segments) : base(segments)
                {
                    this.pclass = pclass;
                    // Commit up front to which schemaGen we will merge; we don't want a schema change
                    // sneaking in for some of our leaf readers but not others:
                    schemaGen = this.pclass.GetMergingSchemaGen();
                    long currentSchemaGen = this.pclass.GetCurrentSchemaGen();
                    // Defensive sanity check:
                    if (schemaGen > currentSchemaGen)
                    {
                        throw new InvalidOperationException("currentSchemaGen (" + currentSchemaGen + ") must always be >= mergingSchemaGen (" + schemaGen + ")");
                    }
                }

                public override CodecReader WrapForMerge(CodecReader reader)
                {
                    LeafReader wrapped = this.pclass.GetCurrentReader(reader, schemaGen);
                    if (wrapped is ParallelLeafReader)
                    {
                        parallelReaders.Add((ParallelLeafReader)(wrapped));
                    }

                    return SlowCodecReaderWrapper.Wrap(wrapped);
                }

                public override void MergeFinished(bool success, bool segmentDropped)
                {
                    base.MergeFinished(success, segmentDropped);
                    Exception th = null;
                    foreach (ParallelLeafReader r in parallelReaders)
                    {
                        try
                        {
                            r.DecRef();
                        }
                        catch (Exception t)
                        {
                            if (th == null)
                            {
                                th = t;
                            }
                        }
                    }

                    if (th != null)
                    {
                        throw IOUtils.RethrowAlways(th);
                    }
                }

                public override void SetMergeInfo(SegmentCommitInfo info)
                {
                    // Record that this merged segment is current as of this schemaGen:
                    info.info.AddDiagnostics(Map.Of(SCHEMA_GEN_KEY, Convert.ToString(schemaGen)));
                    base.SetMergeInfo(info);
                }

                private readonly ReindexingReader pclass;
            }

            internal class ReindexingMergeSpecification : Lucene.Index.MergePolicy.MergeSpecification
            {
                public ReindexingMergeSpecification(ReindexingReader pclass)
                {
                    this.pclass = pclass;
                }
                public override void Add(Lucene.Index.MergePolicy.OneMerge merge)
                {
                    base.Add(new ReindexingOneMerge(pclass, merge.segments));
                }

                public override string SegString(Lucene.Store.Directory dir)
                {
                    return "ReindexingMergeSpec(" + base.SegString(dir) + ")";
                }
                private readonly ReindexingReader pclass;
            }

            internal virtual Lucene.Index.MergePolicy.MergeSpecification Wrap(Lucene.Index.MergePolicy.MergeSpecification spec)
            {
                Lucene.Index.MergePolicy.MergeSpecification wrapped = null;
                if (spec != null)
                {
                    wrapped = new ReindexingMergeSpecification(pclass);
                    foreach (Lucene.Index.MergePolicy.OneMerge merge in spec.merges)
                    {
                        wrapped.Add(merge);
                    }
                }

                return wrapped;
            }

            /// <summary>
            /// Create a new {@code MergePolicy} that sorts documents with the given {@code sort}.
            /// </summary>
            public ReindexingMergePolicy(ReindexingReader pclass, MergePolicy @in) : base(@in)
            {
                this.pclass = pclass;
            }

            public override Lucene.Index.MergePolicy.MergeSpecification FindMerges(MergeTrigger? mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
            {
                return Wrap(@in.FindMerges(mergeTrigger, segmentInfos, mergeContext));
            }

            public override Lucene.Index.MergePolicy.MergeSpecification FindForcedMerges(SegmentInfos segmentInfos, int maxSegmentCount, IDictionary<SegmentCommitInfo, bool> segmentsToMerge, MergeContext mergeContext)
            {
                // TODO: do we need to force-force this?  Ie, wrapped MP may think index is already
                // optimized, yet maybe its schemaGen is old?  need test!
                return Wrap(@in.FindForcedMerges(segmentInfos, maxSegmentCount, segmentsToMerge, mergeContext));
            }

            public override Lucene.Index.MergePolicy.MergeSpecification FindForcedDeletesMerges(SegmentInfos segmentInfos, MergeContext mergeContext)
            {
                return Wrap(@in.FindForcedDeletesMerges(segmentInfos, mergeContext));
            }

            public override Lucene.Index.MergePolicy.MergeSpecification FindFullFlushMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
            {
                return Wrap(@in.FindFullFlushMerges(mergeTrigger, segmentInfos, mergeContext));
            }

            public override string ToString()
            {
                return "ReindexingMergePolicy(" + @in + ")";
            }
        }

        internal static long GetSchemaGen(Lucene.Index.SegmentInfo info)
        {
            string? s = info.GetDiagnostics().GetValueOrDefaultNullable(SCHEMA_GEN_KEY);
            if (s == null)
            {
                return -1;
            }
            else
            {
                return long.Parse(s);
            }
        }
    }

    private ReindexingReader GetReindexer(System.IO.FileSystemInfo root)
    {
        return new AnonymousReindexingReader(root);
    }

    private sealed class AnonymousReindexingReader : ReindexingReader
    {
        public AnonymousReindexingReader(FileSystemInfo root) : base(root, 0)
        {
        }

        protected override Lucene.Index.IndexWriterConfig GetIndexWriterConfig()
        {
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            TieredMergePolicy tmp = new TieredMergePolicy();
            // We write tiny docs, so we need tiny floor to avoid O(N^2) merging:
            tmp.SetFloorSegmentMB(.01);
            iwc.SetMergePolicy(tmp);
            return iwc;
        }

        protected override Lucene.Store.Directory OpenDirectory(System.IO.FileSystemInfo path)
        {
            MockDirectoryWrapper dir = NewMockFSDirectory(path);
            dir.SetUseSlowOpenClosers(false);
            dir.SetThrottling(Throttling.NEVER);
            return dir;
        }

        protected override void Reindex(long oldSchemaGen, long newSchemaGen, LeafReader reader, Lucene.Store.Directory parallelDir)
        {
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            // The order of our docIDs must precisely match incoming reader:
            iwc.SetMergePolicy(new LogByteSizeMergePolicy());
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(parallelDir, iwc);
            int maxDoc = reader.MaxDoc();
            StoredFields storedFields = reader.StoredFields();
            // Slowly parse the stored field into a new doc values field:
            for (int i = 0; i < maxDoc; i++)
            {
                // TODO: is this still O(blockSize^2)?
                Lucene.Document.Document oldDoc = storedFields.Document(i);
                Lucene.Document.Document newDoc = new Lucene.Document.Document();
                long value = long.Parse(oldDoc["text"].Split(" ")[1]);
                newDoc.Add(new NumericDocValuesField("number", value));
                newDoc.Add(new LongPoint("number", value));
                w.AddDocument(newDoc);
            }

            w.ForceMerge(1);
            w.Dispose();
        }

        protected override long GetCurrentSchemaGen()
        {
            return 0;
        }
    }

    /// <summary>
    /// Schema change by adding a new number_<schemaGen> DV field each time.
    /// </summary>
    private ReindexingReader GetReindexerNewDVFields(System.IO.FileSystemInfo root, AtomicInt64 currentSchemaGen)
    {
        return new AnonymousReindexingReader1(root, currentSchemaGen);
    }

    private sealed class AnonymousReindexingReader1 : ReindexingReader
    {
        protected override Lucene.Index.IndexWriterConfig GetIndexWriterConfig()
        {
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            TieredMergePolicy tmp = new TieredMergePolicy();
            // We write tiny docs, so we need tiny floor to avoid O(N^2) merging:
            tmp.SetFloorSegmentMB(.01);
            iwc.SetMergePolicy(tmp);
            return iwc;
        }

        protected override Lucene.Store.Directory OpenDirectory(System.IO.FileSystemInfo path)
        {
            MockDirectoryWrapper dir = NewMockFSDirectory(path);
            dir.SetUseSlowOpenClosers(false);
            dir.SetThrottling(Throttling.NEVER);
            return dir;
        }

        protected override void Reindex(long oldSchemaGen, long newSchemaGen, LeafReader reader, Lucene.Store.Directory parallelDir)
        {
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            // The order of our docIDs must precisely match incoming reader:
            iwc.SetMergePolicy(new LogByteSizeMergePolicy());
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(parallelDir, iwc);
            int maxDoc = reader.MaxDoc();
            StoredFields storedFields = reader.StoredFields();
            if (oldSchemaGen <= 0)
            {
                // Must slowly parse the stored field into a new doc values field:
                for (int i = 0; i < maxDoc; i++)
                {
                    // TODO: is this still O(blockSize^2)?
                    Lucene.Document.Document oldDoc = storedFields.Document(i);
                    Lucene.Document.Document newDoc = new Lucene.Document.Document();
                    long value = long.Parse(oldDoc["text"].Split(" ")[1]);
                    newDoc.Add(new NumericDocValuesField("number_" + newSchemaGen, value));
                    newDoc.Add(new LongPoint("number", value));
                    w.AddDocument(newDoc);
                }
            }
            else
            {
                // Just carry over doc values from previous field:
                NumericDocValues oldValues = reader.GetNumericDocValues("number_" + oldSchemaGen);
                AssertNotNull("oldSchemaGen=" + oldSchemaGen, oldValues);
                for (int i = 0; i < maxDoc; i++)
                {
                    // TODO: is this still O(blockSize^2)?
                    AssertEquals(i, oldValues.NextDoc());
                    storedFields.Document(i);
                    Lucene.Document.Document newDoc = new Lucene.Document.Document();
                    newDoc.Add(new NumericDocValuesField("number_" + newSchemaGen, oldValues.LongValue()));
                    w.AddDocument(newDoc);
                }
            }

            w.ForceMerge(1);
            w.Dispose();
        }

        protected override long GetCurrentSchemaGen()
        {
            return currentSchemaGen.Get();
        }

        protected override void CheckParallelReader(LeafReader r, LeafReader parR, long schemaGen)
        {
            string fieldName = "number_" + schemaGen;
            if (DEBUG)
                DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST: now check parallel number DVs field=" + fieldName + " r=" + r + " parR=" + parR);
            NumericDocValues numbers = parR.GetNumericDocValues(fieldName);
            if (numbers == null)
            {
                return;
            }

            int maxDoc = r.MaxDoc();
            StoredFields storedFields = r.StoredFields();
            bool failed = false;
            for (int i = 0; i < maxDoc; i++)
            {
                Lucene.Document.Document oldDoc = storedFields.Document(i);
                long value = long.Parse(oldDoc["text"].Split(" ")[1]);
                AssertEquals(i, numbers.NextDoc());
                if (value != numbers.LongValue())
                {
                    if (DEBUG)
                        DummySystem.@out.Println("FAIL: docID=" + i + " " + oldDoc + " value=" + value + " number=" + numbers.LongValue() + " numbers=" + numbers);
                    failed = true;
                }
                else if (failed)
                {
                    if (DEBUG)
                        DummySystem.@out.Println("OK: docID=" + i + " " + oldDoc + " value=" + value + " number=" + numbers.LongValue());
                }
            }

            AssertFalse("FAILED field=" + fieldName + " r=" + r, failed);
        }

        private readonly System.IO.FileSystemInfo root;
        private readonly AtomicInt64 currentSchemaGen;
        public AnonymousReindexingReader1(System.IO.FileSystemInfo root, AtomicInt64 currentSchemaGen) : base(root, currentSchemaGen)
        {
            this.root = root;
            this.currentSchemaGen = currentSchemaGen;
        }
    }

    /// <summary>
    /// Schema change by adding changing how the same "number" DV field is indexed.
    /// </summary>
    private ReindexingReader GetReindexerSameDVField(System.IO.FileSystemInfo root, AtomicInt64 currentSchemaGen, AtomicInt64 mergingSchemaGen)
    {
        return new AnonymousReindexingReader2(root, currentSchemaGen, mergingSchemaGen);
    }

    private sealed class AnonymousReindexingReader2 : ReindexingReader
    {
        protected override Lucene.Index.IndexWriterConfig GetIndexWriterConfig()
        {
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            TieredMergePolicy tmp = new TieredMergePolicy();
            // We write tiny docs, so we need tiny floor to avoid O(N^2) merging:
            tmp.SetFloorSegmentMB(.01);
            iwc.SetMergePolicy(tmp);
            if (TEST_NIGHTLY)
            {
                // during nightly tests, we might use too many files if we aren't careful
                iwc.SetUseCompoundFile(true);
            }

            return iwc;
        }

        protected override Lucene.Store.Directory OpenDirectory(System.IO.FileSystemInfo path)
        {
            MockDirectoryWrapper dir = NewMockFSDirectory(path);
            dir.SetUseSlowOpenClosers(false);
            dir.SetThrottling(Throttling.NEVER);
            return dir;
        }

        protected override void Reindex(long oldSchemaGen, long newSchemaGen, LeafReader reader, Lucene.Store.Directory parallelDir)
        {
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            // The order of our docIDs must precisely match incoming reader:
            iwc.SetMergePolicy(new LogByteSizeMergePolicy());
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(parallelDir, iwc);
            int maxDoc = reader.MaxDoc();
            StoredFields storedFields = reader.StoredFields();
            if (oldSchemaGen <= 0)
            {
                // Must slowly parse the stored field into a new doc values field:
                for (int i = 0; i < maxDoc; i++)
                {
                    // TODO: is this still O(blockSize^2)?
                    Lucene.Document.Document oldDoc = storedFields.Document(i);
                    Lucene.Document.Document newDoc = new Lucene.Document.Document();
                    long value = long.Parse(oldDoc["text"].Split(" ")[1]);
                    newDoc.Add(new NumericDocValuesField("number", newSchemaGen * value));
                    newDoc.Add(new LongPoint("number", value));
                    w.AddDocument(newDoc);
                }
            }
            else
            {
                NumericDocValues oldValues = reader.GetNumericDocValues("number");
                AssertNotNull("oldSchemaGen=" + oldSchemaGen, oldValues);
                for (int i = 0; i < maxDoc; i++)
                {
                    // TODO: is this still O(blockSize^2)?
                    storedFields.Document(i);
                    Lucene.Document.Document newDoc = new Lucene.Document.Document();
                    AssertEquals(i, oldValues.NextDoc());
                    long value = newSchemaGen * (oldValues.LongValue() / oldSchemaGen);
                    newDoc.Add(new NumericDocValuesField("number", value));
                    newDoc.Add(new LongPoint("number", value));
                    w.AddDocument(newDoc);
                }
            }

            w.ForceMerge(1);
            w.Dispose();
        }

        protected override long GetCurrentSchemaGen()
        {
            return currentSchemaGen.Get();
        }

        protected override long GetMergingSchemaGen()
        {
            return mergingSchemaGen.Get();
        }

        protected override void CheckParallelReader(LeafReader r, LeafReader parR, long schemaGen)
        {
            if (DEBUG)
                DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST: now check parallel number DVs r=" + r + " parR=" + parR);
            NumericDocValues numbers = parR.GetNumericDocValues("numbers");
            if (numbers == null)
            {
                return;
            }

            int maxDoc = r.MaxDoc();
            StoredFields storedFields = r.StoredFields();
            bool failed = false;
            for (int i = 0; i < maxDoc; i++)
            {
                Lucene.Document.Document oldDoc = storedFields.Document(i);
                long value = long.Parse(oldDoc["text"].Split(" ")[1]);
                value *= schemaGen;
                AssertEquals(i, numbers.NextDoc());
                if (value != numbers.LongValue())
                {
                    DummySystem.@out.Println("FAIL: docID=" + i + " " + oldDoc + " value=" + value + " number=" + numbers.LongValue() + " numbers=" + numbers);
                    failed = true;
                }
                else if (failed)
                {
                    DummySystem.@out.Println("OK: docID=" + i + " " + oldDoc + " value=" + value + " number=" + numbers.LongValue());
                }
            }

            AssertFalse("FAILED r=" + r, failed);
        }

        private readonly System.IO.FileSystemInfo root;
        private readonly AtomicInt64 currentSchemaGen;
        private readonly AtomicInt64 mergingSchemaGen;
        public AnonymousReindexingReader2(System.IO.FileSystemInfo root, AtomicInt64 currentSchemaGen, AtomicInt64 mergingSchemaGen) : base(root, currentSchemaGen.Get())
        {
            this.root = root;
            this.currentSchemaGen = currentSchemaGen;
            this.mergingSchemaGen = mergingSchemaGen;
        }
    }

    public virtual void TestBasicMultipleSchemaGens()
    {
        AtomicInt64 currentSchemaGen = new AtomicInt64();
        // TODO: separate refresh thread, search threads, indexing threads
        System.IO.FileSystemInfo root = CreateTempDir();
        ReindexingReader reindexer = GetReindexerNewDVFields(root, currentSchemaGen);
        reindexer.Commit();
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("text", "number " + Random().NextLong(), Field.Store.YES));
        reindexer.w.AddDocument(doc);
        if (DEBUG)
            DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST: refresh @ 1 doc");
        reindexer.mgr.MaybeRefresh();
        Lucene.Index.DirectoryReader r = reindexer.mgr.Acquire();
        if (DEBUG)
            DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST: got reader=" + r);
        try
        {
            CheckAllNumberDVs(r, "number_" + currentSchemaGen.Get(), true, 1);
        }
        finally
        {
            reindexer.mgr.Release(r);
        }

        currentSchemaGen.IncrementAndGet();
        if (DEBUG)
            DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST: increment schemaGen");
        if (DEBUG)
            DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST: commit");
        reindexer.Commit();
        doc = new Lucene.Document.Document();
        doc.Add(NewTextField("text", "number " + Random().NextLong(), Field.Store.YES));
        reindexer.w.AddDocument(doc);
        if (DEBUG)
            DummySystem.@out.Println("TEST: refresh @ 2 docs");
        reindexer.mgr.MaybeRefresh();
        // reindexer.printRefCounts();
        r = reindexer.mgr.Acquire();
        if (DEBUG)
            DummySystem.@out.Println("TEST: got reader=" + r);
        try
        {
            CheckAllNumberDVs(r, "number_" + currentSchemaGen.Get(), true, 1);
        }
        finally
        {
            reindexer.mgr.Release(r);
        }

        if (DEBUG)
            DummySystem.@out.Println("TEST: forceMerge");
        reindexer.w.ForceMerge(1);
        currentSchemaGen.IncrementAndGet();
        if (DEBUG)
            DummySystem.@out.Println("TEST: commit");
        reindexer.Commit();
        if (DEBUG)
            DummySystem.@out.Println("TEST: refresh after forceMerge");
        reindexer.mgr.MaybeRefresh();
        r = reindexer.mgr.Acquire();
        if (DEBUG)
            DummySystem.@out.Println("TEST: got reader=" + r);
        try
        {
            CheckAllNumberDVs(r, "number_" + currentSchemaGen.Get(), true, 1);
        }
        finally
        {
            reindexer.mgr.Release(r);
        }

        if (DEBUG)
            DummySystem.@out.Println("TEST: close writer");
        reindexer.Dispose();
    }

    public virtual void TestRandomMultipleSchemaGens()
    {
        AtomicInt64 currentSchemaGen = new AtomicInt64();
        ReindexingReader reindexer = null;
        // TODO: separate refresh thread, search threads, indexing threads
        int numDocs = AtLeast(TEST_NIGHTLY ? 20000 : 200);
        int maxID = 0;
        System.IO.FileSystemInfo root = CreateTempDir();
        int refreshEveryNumDocs = 100;
        int commitCloseNumDocs = 1000;
        for (int i = 0; i < numDocs; i++)
        {
            if (reindexer == null)
            {
                reindexer = GetReindexerNewDVFields(root, currentSchemaGen);
            }

            Lucene.Document.Document doc = new Lucene.Document.Document();
            string id;
            string updateID;
            if (maxID > 0 && Random().NextInt(10) == 7)
            {
                // Replace a doc
                id = "" + Random().NextInt(maxID);
                updateID = id;
            }
            else
            {
                id = "" + (maxID++);
                updateID = null;
            }

            doc.Add(NewStringField("id", id, Field.Store.NO));
            doc.Add(NewTextField("text", "number " + Random().NextLong(), Field.Store.YES));
            if (updateID == null)
            {
                reindexer.w.AddDocument(doc);
            }
            else
            {
                reindexer.w.UpdateDocument(new Term("id", updateID), doc);
            }

            if (Random().NextInt(refreshEveryNumDocs) == 17)
            {
                if (DEBUG)
                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST TOP: refresh @ " + (i + 1) + " docs");
                reindexer.mgr.MaybeRefresh();
                Lucene.Index.DirectoryReader r = reindexer.mgr.Acquire();
                if (DEBUG)
                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST TOP: got reader=" + r);
                try
                {
                    CheckAllNumberDVs(r, "number_" + currentSchemaGen.Get(), true, 1);
                }
                finally
                {
                    reindexer.mgr.Release(r);
                }

                if (DEBUG)
                    reindexer.PrintRefCounts();
                refreshEveryNumDocs = (int)((1.25 * refreshEveryNumDocs));
            }

            if (Random().NextInt(500) == 17)
            {
                currentSchemaGen.IncrementAndGet();
                if (DEBUG)
                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST TOP: advance schemaGen to " + currentSchemaGen);
            }

            if (i > 0 && Random().NextInt(10) == 7)
            {
                // Random delete:
                reindexer.w.DeleteDocuments(new Term("id", "" + Random().NextInt(i)));
            }

            if (Random().NextInt(commitCloseNumDocs) == 17)
            {
                if (DEBUG)
                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST TOP: commit @ " + (i + 1) + " docs");
                reindexer.Commit();
                // reindexer.printRefCounts();
                commitCloseNumDocs = (int)((1.25 * commitCloseNumDocs));
            }

            // Sometimes close & reopen writer/manager, to confirm the parallel segments persist:
            if (Random().NextInt(commitCloseNumDocs) == 17)
            {
                if (DEBUG)
                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST TOP: close writer @ " + (i + 1) + " docs");
                reindexer.Dispose();
                reindexer = null;
                commitCloseNumDocs = (int)((1.25 * commitCloseNumDocs));
            }
        }

        if (reindexer != null)
        {
            reindexer.Dispose();
        }
    }

    /// <summary>
    /// First schema change creates a new "number" DV field off the stored field; subsequent changes
    /// just change the value of that number field for all docs.
    /// </summary>
    public virtual void TestRandomMultipleSchemaGensSameField()
    {
        AtomicInt64 currentSchemaGen = new AtomicInt64();
        AtomicInt64 mergingSchemaGen = new AtomicInt64();
        ReindexingReader reindexer = null;
        // TODO: separate refresh thread, search threads, indexing threads
        int numDocs = AtLeast(TEST_NIGHTLY ? 20000 : 200);
        int maxID = 0;
        System.IO.FileSystemInfo root = CreateTempDir();
        int refreshEveryNumDocs = 100;
        int commitCloseNumDocs = 1000;
        for (int i = 0; i < numDocs; i++)
        {
            if (reindexer == null)
            {
                if (DEBUG)
                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST TOP: open new reader/writer");
                reindexer = GetReindexerSameDVField(root, currentSchemaGen, mergingSchemaGen);
            }

            Lucene.Document.Document doc = new Lucene.Document.Document();
            string id;
            string updateID;
            if (maxID > 0 && Random().NextInt(10) == 7)
            {
                // Replace a doc
                id = "" + Random().NextInt(maxID);
                updateID = id;
            }
            else
            {
                id = "" + (maxID++);
                updateID = null;
            }

            doc.Add(NewStringField("id", id, Field.Store.NO));
            doc.Add(NewTextField("text", "number " + TestUtil.NextInt(Random(), -10000, 10000), Field.Store.YES));
            if (updateID == null)
            {
                reindexer.w.AddDocument(doc);
            }
            else
            {
                reindexer.w.UpdateDocument(new Term("id", updateID), doc);
            }

            if (Random().NextInt(refreshEveryNumDocs) == 17)
            {
                if (DEBUG)
                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST TOP: refresh @ " + (i + 1) + " docs");
                reindexer.mgr.MaybeRefresh();
                Lucene.Index.DirectoryReader r = reindexer.mgr.Acquire();
                if (DEBUG)
                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST TOP: got reader=" + r);
                try
                {
                    CheckAllNumberDVs(r, "number", true, (int)(currentSchemaGen.Get()));
                }
                finally
                {
                    reindexer.mgr.Release(r);
                }

                if (DEBUG)
                    reindexer.PrintRefCounts();
                refreshEveryNumDocs = (int)((1.25 * refreshEveryNumDocs));
            }

            if (Random().NextInt(500) == 17)
            {
                currentSchemaGen.IncrementAndGet();
                if (DEBUG)
                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST TOP: advance schemaGen to " + currentSchemaGen);
                if (Random().NextBoolean())
                {
                    mergingSchemaGen.IncrementAndGet();
                    if (DEBUG)
                        DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST TOP: advance mergingSchemaGen to " + mergingSchemaGen);
                }
            }

            if (i > 0 && Random().NextInt(10) == 7)
            {
                // Random delete:
                reindexer.w.DeleteDocuments(new Term("id", "" + Random().NextInt(i)));
            }

            if (Random().NextInt(commitCloseNumDocs) == 17)
            {
                if (DEBUG)
                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST TOP: commit @ " + (i + 1) + " docs");
                reindexer.Commit();
                // reindexer.printRefCounts();
                commitCloseNumDocs = (int)((1.25 * commitCloseNumDocs));
            }

            // Sometimes close & reopen writer/manager, to confirm the parallel segments persist:
            if (Random().NextInt(commitCloseNumDocs) == 17)
            {
                if (DEBUG)
                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ": TEST TOP: close writer @ " + (i + 1) + " docs");
                reindexer.Dispose();
                reindexer = null;
                commitCloseNumDocs = (int)((1.25 * commitCloseNumDocs));
            }
        }

        if (reindexer != null)
        {
            reindexer.Dispose();
        }

        // Verify main index never reflects schema changes beyond mergingSchemaGen:
        using (Lucene.Store.Directory dir = NewFSDirectory(root.Resolve("index")))
        using (IndexReader r = DirectoryReader.Open(dir))
        {
            foreach (LeafReaderContext ctx in r.Leaves())
            {
                LeafReader leaf = ctx.Reader();
                NumericDocValues numbers = leaf.GetNumericDocValues("number");
                if (numbers != null)
                {
                    int maxDoc = leaf.MaxDoc();
                    StoredFields storedFields = leaf.StoredFields();
                    for (int i = 0; i < maxDoc; i++)
                    {
                        Lucene.Document.Document doc = storedFields.Document(i);
                        long value = long.Parse(doc["text"].Split(" ")[1]);
                        AssertEquals(i, numbers.NextDoc());
                        long dvValue = numbers.LongValue();
                        if (value == 0)
                        {
                            AssertEquals(0, dvValue);
                        }
                        else
                        {
                            AssertTrue(dvValue % value == 0);
                            AssertTrue(dvValue / value <= mergingSchemaGen.Get());
                        }
                    }
                }
            }
        }
    }

    public virtual void TestBasic()
    {
        System.IO.FileSystemInfo tempPath = CreateTempDir();
        ReindexingReader reindexer = GetReindexer(tempPath);
        // Start with initial empty commit:
        reindexer.Commit();
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("text", "number " + Random().NextLong(), Field.Store.YES));
        reindexer.w.AddDocument(doc);
        if (DEBUG)
            DummySystem.@out.Println("TEST: refresh @ 1 doc");
        reindexer.mgr.MaybeRefresh();
        Lucene.Index.DirectoryReader r = reindexer.mgr.Acquire();
        if (DEBUG)
            DummySystem.@out.Println("TEST: got reader=" + r);
        try
        {
            CheckAllNumberDVs(r);
            IndexSearcher s = NewSearcher(r);
            TestNumericDVSort(s);
            TestPointRangeQuery(s);
        }
        finally
        {
            reindexer.mgr.Release(r);
        }

        if (DEBUG)
            DummySystem.@out.Println("TEST: commit");
        reindexer.Commit();
        doc = new Lucene.Document.Document();
        doc.Add(NewTextField("text", "number " + Random().NextLong(), Field.Store.YES));
        reindexer.w.AddDocument(doc);
        if (DEBUG)
            DummySystem.@out.Println("TEST: refresh @ 2 docs");
        reindexer.mgr.MaybeRefresh();
        // reindexer.printRefCounts();
        r = reindexer.mgr.Acquire();
        if (DEBUG)
            DummySystem.@out.Println("TEST: got reader=" + r);
        try
        {
            CheckAllNumberDVs(r);
            IndexSearcher s = NewSearcher(r);
            TestNumericDVSort(s);
            TestPointRangeQuery(s);
        }
        finally
        {
            reindexer.mgr.Release(r);
        }

        if (DEBUG)
            DummySystem.@out.Println("TEST: forceMerge");
        reindexer.w.ForceMerge(1);
        if (DEBUG)
            DummySystem.@out.Println("TEST: commit");
        reindexer.Commit();
        if (DEBUG)
            DummySystem.@out.Println("TEST: refresh after forceMerge");
        reindexer.mgr.MaybeRefresh();
        r = reindexer.mgr.Acquire();
        if (DEBUG)
            DummySystem.@out.Println("TEST: got reader=" + r);
        try
        {
            CheckAllNumberDVs(r);
            IndexSearcher s = NewSearcher(r);
            TestNumericDVSort(s);
            TestPointRangeQuery(s);
        }
        finally
        {
            reindexer.mgr.Release(r);
        }

        if (DEBUG)
            DummySystem.@out.Println("TEST: close writer");
        reindexer.Dispose();
    }

    public virtual void TestRandom()
    {
        System.IO.FileSystemInfo root = CreateTempDir();
        ReindexingReader reindexer = null;
        // TODO: separate refresh thread, search threads, indexing threads
        int numDocs = AtLeast(TEST_NIGHTLY ? 20000 : 200);
        int maxID = 0;
        int refreshEveryNumDocs = 100;
        int commitCloseNumDocs = 1000;
        for (int i = 0; i < numDocs; i++)
        {
            if (reindexer == null)
            {
                reindexer = GetReindexer(root);
            }

            Lucene.Document.Document doc = new Lucene.Document.Document();
            string id;
            string updateID;
            if (maxID > 0 && Random().NextInt(10) == 7)
            {
                // Replace a doc
                id = "" + Random().NextInt(maxID);
                updateID = id;
            }
            else
            {
                id = "" + (maxID++);
                updateID = null;
            }

            doc.Add(NewStringField("id", id, Field.Store.NO));
            doc.Add(NewTextField("text", "number " + Random().NextLong(), Field.Store.YES));
            if (updateID == null)
            {
                reindexer.w.AddDocument(doc);
            }
            else
            {
                reindexer.w.UpdateDocument(new Term("id", updateID), doc);
            }

            if (Random().NextInt(refreshEveryNumDocs) == 17)
            {
                if (DEBUG)
                    DummySystem.@out.Println("TEST: refresh @ " + (i + 1) + " docs");
                reindexer.mgr.MaybeRefresh();
                Lucene.Index.DirectoryReader r = reindexer.mgr.Acquire();
                if (DEBUG)
                    DummySystem.@out.Println("TEST: got reader=" + r);
                try
                {
                    CheckAllNumberDVs(r);
                    IndexSearcher s = NewSearcher(r);
                    TestNumericDVSort(s);
                    TestPointRangeQuery(s);
                }
                finally
                {
                    reindexer.mgr.Release(r);
                }

                refreshEveryNumDocs = (int)((1.25 * refreshEveryNumDocs));
            }

            if (i > 0 && Random().NextInt(10) == 7)
            {
                // Random delete:
                reindexer.w.DeleteDocuments(new Term("id", "" + Random().NextInt(i)));
            }

            if (Random().NextInt(commitCloseNumDocs) == 17)
            {
                if (DEBUG)
                    DummySystem.@out.Println("TEST: commit @ " + (i + 1) + " docs");
                reindexer.Commit();
                commitCloseNumDocs = (int)((1.25 * commitCloseNumDocs));
            }

            // Sometimes close & reopen writer/manager, to confirm the parallel segments persist:
            if (Random().NextInt(commitCloseNumDocs) == 17)
            {
                if (DEBUG)
                    DummySystem.@out.Println("TEST: close writer @ " + (i + 1) + " docs");
                reindexer.Dispose();
                reindexer = null;
                commitCloseNumDocs = (int)((1.25 * commitCloseNumDocs));
            }
        }

        if (reindexer != null)
        {
            reindexer.Dispose();
        }
    }

    private static void CheckAllNumberDVs(IndexReader r)
    {
        CheckAllNumberDVs(r, "number", true, 1);
    }

    private static void CheckAllNumberDVs(IndexReader r, string fieldName, bool doThrow, int multiplier)
    {
        NumericDocValues numbers = MultiDocValues.GetNumericValues(r, fieldName);
        int maxDoc = r.MaxDoc();
        StoredFields storedFields = r.StoredFields();
        bool failed = false;
        for (int i = 0; i < maxDoc; i++)
        {
            Lucene.Document.Document oldDoc = storedFields.Document(i);
            long value = multiplier * long.Parse(oldDoc["text"].Split(" ")[1]);
            AssertEquals(i, numbers.NextDoc());
            if (value != numbers.LongValue())
            {
                DummySystem.@out.Println("FAIL: docID=" + i + " " + oldDoc + " value=" + value + " number=" + numbers.LongValue() + " numbers=" + numbers);
                failed = true;
            }
            else if (failed)
            {
                DummySystem.@out.Println("OK: docID=" + i + " " + oldDoc + " value=" + value + " number=" + numbers.LongValue());
            }
        }

        if (failed)
        {
            if (r is LeafReader == false)
            {
                DummySystem.@out.Println("TEST FAILED; check leaves");
                foreach (LeafReaderContext ctx in r.Leaves())
                {
                    DummySystem.@out.Println("CHECK LEAF=" + ctx.Reader());
                    CheckAllNumberDVs(ctx.Reader(), fieldName, false, 1);
                }
            }

            if (doThrow)
            {
                AssertFalse("FAILED field=" + fieldName + " r=" + r, failed);
            }
            else
            {
                DummySystem.@out.Println("FAILED field=" + fieldName + " r=" + r);
            }
        }
    }

    private static void TestNumericDVSort(IndexSearcher s)
    {
        // Confirm we can sort by the new DV field:
        TopDocs hits = s.Search(MatchAllDocsQuery.INSTANCE, 100, new Sort(new SortField("number", SortField.Type.LONG)));
        StoredFields storedFields = s.StoredFields();
        long last = long.MinValue;
        foreach (ScoreDoc scoreDoc in hits.scoreDocs)
        {
            long value = long.Parse(storedFields.Document(scoreDoc.doc)["text"].Split(" ")[1]);
            AssertTrue(value >= last);
            AssertEquals(value, ((long)(((FieldDoc)(scoreDoc)).fields.GetValue(0))));
            last = value;
        }
    }

    private static void TestPointRangeQuery(IndexSearcher s)
    {
        for (int i = 0; i < 100; i++)
        {
            // Confirm we can range search by the new indexed (numeric) field:
            long min = Random().NextLong();
            long max = Random().NextLong();
            if (min > max)
            {
                long x = min;
                min = max;
                max = x;
            }

            TopDocs hits = s.Search(LongPoint.NewRangeQuery("number", min, max), 100);
            StoredFields storedFields = s.StoredFields();
            foreach (ScoreDoc scoreDoc in hits.scoreDocs)
            {
                long value = long.Parse(storedFields.Document(scoreDoc.doc)["text"].Split(" ")[1]);
                AssertTrue(value >= min);
                AssertTrue(value <= max);
            }

            DummyArrays.Sort(hits.scoreDocs, Comparator.ComparingInt<ScoreDoc>(((a) => a.doc)));
            NumericDocValues numbers = MultiDocValues.GetNumericValues(s.GetIndexReader(), "number");
            foreach (ScoreDoc hit in hits.scoreDocs)
            {
                if (numbers.DocID() < hit.doc)
                {
                    numbers.Advance(hit.doc);
                }

                AssertEquals(hit.doc, numbers.DocID());
                long value = long.Parse(storedFields.Document(hit.doc)["text"].Split(" ")[1]);
                AssertEquals(value, numbers.LongValue());
            }
        }
    }

    // TODO: maybe the leading id could be further restricted?  It's from StringHelper.idToString:
    internal static readonly Regex SEG_GEN_SUB_DIR_PATTERN = new Regex("^[a-z0-9]+_([0-9]+)$", RegexOptions.Compiled);
    private static IList<System.IO.FileSystemInfo> SegSubDirs(System.IO.FileSystemInfo segsPath)
    {
        IList<System.IO.FileSystemInfo> result = new List<System.IO.FileSystemInfo>();
        using (DirectoryStream<System.IO.FileSystemInfo> stream = Files.NewDirectoryStream(segsPath))
        {
            foreach (System.IO.FileSystemInfo path in stream)
            {
                // Must be form <segIDString>_<longGen>
                if (Files.IsDirectory(path) && SEG_GEN_SUB_DIR_PATTERN.Matcher(path.GetFileName().ToString()).Matches())
                {
                    result.Add(path);
                }
            }
        }

        return result;
    } // TODO: test exceptions
}
