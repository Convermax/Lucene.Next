using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Store;
using static Org.Apache.Lucene.Tests.Store.MockDirectoryWrapper;
using Org.Apache.Lucene.Tests.Util;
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
public class TestDemoParallelLeafReader : LuceneTestCase
{
    internal static readonly bool DEBUG = false;
    internal abstract class ReindexingReader : IDisposable
    {
        /// <summary>
        /// Key used to store the current schema gen in the SegmentInfo diagnostics
        /// </summary>
        public static readonly string SCHEMA_GEN_KEY = "schema_gen";
        public readonly Org.Apache.Lucene.Index.IndexWriter w;
        public readonly ReaderManager mgr;
        private readonly Org.Apache.Lucene.Store.Directory indexDir;
        private readonly System.IO.DirectoryInfo segsPath;
        /// <summary>
        /// Which segments have been closed, but their parallel index is not yet not removed.
        /// </summary>
        private readonly HashSet<SegmentIDAndGen> closedSegments = ConcurrentHashMap.NewKeySet();
        /// <summary>
        /// Holds currently open parallel readers for each segment.
        /// </summary>
        private readonly Dictionary<SegmentIDAndGen, LeafReader> parallelReaders = new ConcurrentDictionary();
        internal virtual void PrintRefCounts()
        {
            System.@out.Println("All refCounts:");
            foreach (KeyValuePair<SegmentIDAndGen, LeafReader> ent in parallelReaders.EntrySet())
            {
                System.@out.Println("  " + ent.GetKey() + " " + ent.GetValue() + " refCount=" + ent.GetValue().GetRefCount());
            }
        }

        public ReindexingReader(System.IO.DirectoryInfo root)
        {
            // Normal index is stored under "index":
            indexDir = OpenDirectory(root.Resolve("index"));
            // Per-segment parallel indices are stored under subdirs "segs":
            segsPath = root.Resolve("segs");
            Files.CreateDirectories(segsPath);
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = GetIndexWriterConfig();
            iwc.SetMergePolicy(new ReindexingMergePolicy(iwc.GetMergePolicy()));
            if (DEBUG)
            {
                System.@out.Println("TEST: use IWC:\n" + iwc);
            }

            w = new Org.Apache.Lucene.Index.IndexWriter(indexDir, iwc);
            w.GetConfig().SetMergedSegmentWarmer(((reader) =>
            {
                // This will build the parallel index for the merged segment before the merge
                // becomes visible, so reopen delay is only due to
                // newly flushed segments:
                if (DEBUG)
                    System.@out.Println(Thread.CurrentThread().GetName() + ": TEST: now warm " + reader);
                // TODO: it's not great that we pass false here; it means we close the reader &
                // reopen again for NRT reader; still we did "warm" by
                // building the parallel index, if necessary
                GetParallelLeafReader(reader, false, GetCurrentSchemaGen());
            }));
            // start with empty commit:
            w.Commit();
            mgr = new ReaderManager(new ParallelLeafDirectoryReader(DirectoryReader.Open(w)));
        }

        protected abstract Org.Apache.Lucene.Index.IndexWriterConfig GetIndexWriterConfig();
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
        protected virtual Org.Apache.Lucene.Store.Directory OpenDirectory(System.IO.DirectoryInfo path)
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
            public ParallelLeafDirectoryReader(Org.Apache.Lucene.Index.DirectoryReader @in) : base(@in, new AnonymousOrgApacheLuceneIndexFilterDirectoryReaderSubReaderWrapper())
            {
            }

            private sealed class AnonymousOrgApacheLuceneIndexFilterDirectoryReaderSubReaderWrapper : FilterDirectoryReader.SubReaderWrapper
            {
                internal readonly long currentSchemaGen = GetCurrentSchemaGen();
                public override LeafReader Wrap(LeafReader reader)
                {
                    try
                    {
                        return this.pclass.pclass.GetCurrentReader(reader, currentSchemaGen);
                    }
                    catch (System.IO.IOException ioe)
                    {
                        // TODO: must close on exc here:
                        throw new Exception(ioe);
                    }
                }
            }

            protected override Org.Apache.Lucene.Index.DirectoryReader DoWrapDirectoryReader(Org.Apache.Lucene.Index.DirectoryReader @in)
            {
                return new ParallelLeafDirectoryReader(@in);
            }

            protected override void DoClose()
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
                System.@out.Println("TEST: after close writer index=" + SegmentInfos.ReadLatestCommit(indexDir));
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
            HashSet<string> liveIDs = new HashSet();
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
            foreach (System.IO.DirectoryInfo path in SegSubDirs(segsPath))
            {
                SegmentIDAndGen segIDGen = new SegmentIDAndGen(path.GetFileName().ToString());
                if (liveIDs.Contains(segIDGen.segID) == false)
                {
                    if (DEBUG)
                        System.@out.Println("TEST: fail seg=" + path.GetFileName() + " is not live but still has a parallel index");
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
                if (_other is SegmentIDAndGen)
                {
                    SegmentIDAndGen other = (SegmentIDAndGen)(_other);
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

        private class ParallelReaderClosed : IndexReader.ClosedListener
        {
            private readonly SegmentIDAndGen segIDGen;
            private readonly Org.Apache.Lucene.Store.Directory dir;
            public ParallelReaderClosed(SegmentIDAndGen segIDGen, Org.Apache.Lucene.Store.Directory dir)
            {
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
                            System.@out.Println(Thread.CurrentThread().GetName() + ": TEST: now close parallel parLeafReader dir=" + dir + " segIDGen=" + segIDGen);
                        this.pclass.parallelReaders.Remove(segIDGen);
                        dir.Dispose();
                        this.pclass.closedSegments.Add(segIDGen);
                    }
                }
                catch (System.IO.IOException ioe)
                {
                    System.@out.Println("TEST: hit IOExc closing dir=" + dir);
                    ioe.PrintStackTrace(System.@out);
                    throw new Exception(ioe);
                }
            }

            private readonly ReindexingReader pclass;
        }

        // Returns a ref
        internal virtual LeafReader GetParallelLeafReader(LeafReader leaf, bool doCache, long schemaGen)
        {
            if (!(leaf is SegmentReader))
                Debug.Fail("leafisSegmentReader");
            Org.Apache.Lucene.Index.SegmentInfo info = ((SegmentReader)(leaf)).GetSegmentInfo().info;
            long infoSchemaGen = GetSchemaGen(info);
            if (DEBUG)
                System.@out.Println(Thread.CurrentThread().GetName() + ": TEST: getParallelLeafReader: " + leaf + " infoSchemaGen=" + infoSchemaGen + " vs schemaGen=" + schemaGen + " doCache=" + doCache);
            if (infoSchemaGen == schemaGen)
            {
                if (DEBUG)
                    System.@out.Println(Thread.CurrentThread().GetName() + ": TEST: segment is already current schemaGen=" + schemaGen + "; skipping");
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
                    LeafReader parReader = parallelReaders[segIDGen];
                    if (!(doCache || parReader == null))
                        Debug.Fail("doCache||parReader==null");
                    if (parReader == null)
                    {
                        System.IO.DirectoryInfo leafIndex = segsPath.Resolve(segIDGen.ToString());
                        Org.Apache.Lucene.Store.Directory dir = OpenDirectory(leafIndex);
                        if (SlowFileExists(dir, "done") == false)
                        {
                            if (DEBUG)
                                System.@out.Println(Thread.CurrentThread().GetName() + ": TEST: build segment index for " + leaf + " " + segIDGen + " (source: " + info.GetDiagnostics()["source"] + ") dir=" + leafIndex);
                            if (dir.ListAll().Length != 0)
                            {
                                // It crashed before finishing last time:
                                if (DEBUG)
                                    System.@out.Println(Thread.CurrentThread().GetName() + ": TEST: remove old incomplete index files: " + leafIndex);
                                IOUtils.Rm(leafIndex);
                            }

                            Reindex(infoSchemaGen, schemaGen, leaf, dir);
                            // Marker file, telling us this index is in fact done.  This way if we crash while
                            // doing the reindexing for a given segment, we will
                            // later try again:
                            dir.CreateOutput("done", IOContext.DEFAULT).Dispose();
                        }
                        else
                        {
                            if (DEBUG)
                                System.@out.Println(Thread.CurrentThread().GetName() + ": TEST: segment index already exists for " + leaf + " " + segIDGen + " (source: " + info.GetDiagnostics()["source"] + ") dir=" + leafIndex);
                        }

                        if (DEBUG)
                            System.@out.Println(Thread.CurrentThread().GetName() + ": TEST: now check index " + dir);
                        SegmentInfos infos = SegmentInfos.ReadLatestCommit(dir);
                        if (!(infos.Count() == 1))
                            Debug.Fail("infos.Count==1");
                        LeafReader parLeafReader = new SegmentReader(infos.Info(0), Version.LATEST.major, IOContext.DEFAULT);
                        if (DEBUG)
                            System.@out.Println(Thread.CurrentThread().GetName() + ": TEST: opened parallel reader: " + parLeafReader);
                        if (doCache)
                        {
                            parallelReaders.Put(segIDGen, parLeafReader);
                            // Our id+gen could have been previously closed, e.g. if it was a merged segment that
                            // was warmed, so we must clear this else
                            // the pruning may remove our directory:
                            closedSegments.Remove(segIDGen);
                            parLeafReader.GetReaderCacheHelper().AddClosedListener(new ParallelReaderClosed(segIDGen, dir));
                        }
                        else
                        {
                            // Used only for merged segment warming:
                            // Messy: we close this reader now, instead of leaving open for reuse:
                            if (DEBUG)
                                System.@out.Println("TEST: now decRef non cached refCount=" + parLeafReader.GetRefCount());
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
                                System.@out.Println(Thread.CurrentThread().GetName() + ": TEST: tryIncRef failed for " + parReader + "; retry");
                            parReader = null;
                            continue;
                        }

                        if (DEBUG)
                            System.@out.Println(Thread.CurrentThread().GetName() + ": TEST: use existing already opened parReader=" + parReader + " refCount=" + parReader.GetRefCount()); // checkParallelReader(leaf, parReader, schemaGen);
                    }

                    // We return the new reference to caller
                    return parReader;
                }
            }
        }

        // TODO: we could pass a writer already opened...?
        protected abstract void Reindex(long oldSchemaGen, long newSchemaGen, LeafReader reader, Org.Apache.Lucene.Store.Directory parallelDir);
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
                System.@out.Println("TEST: prune");
            HashSet<string> liveIDs = new HashSet();
            foreach (SegmentCommitInfo info in lastCommit)
            {
                string idString = StringHelper.IdToString(info.info.GetId());
                liveIDs.Add(idString);
            }

            long currentSchemaGen = GetCurrentSchemaGen();
            if (Files.Exists(segsPath))
            {
                foreach (System.IO.DirectoryInfo path in SegSubDirs(segsPath))
                {
                    if (Files.IsDirectory(path))
                    {
                        SegmentIDAndGen segIDGen = new SegmentIDAndGen(path.GetFileName().ToString());
                        if (!(segIDGen.schemaGen <= currentSchemaGen))
                            Debug.Fail("segIDGen.schemaGen<=currentSchemaGen");
                        if (liveIDs.Contains(segIDGen.segID) == false && (closedSegments.Contains(segIDGen) || (removeOldGens && segIDGen.schemaGen < currentSchemaGen)))
                        {
                            if (DEBUG)
                                System.@out.Println("TEST: remove " + segIDGen);
                            try
                            {
                                IOUtils.Rm(path);
                                closedSegments.Remove(segIDGen);
                            }
                            catch (System.IO.IOException ioe)
                            {
                                // OK, we'll retry later
                                if (DEBUG)
                                    System.@out.Println("TEST: ignore ioe during delete " + path + ":" + ioe);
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
            internal class ReindexingOneMerge : Org.Apache.Lucene.Index.MergePolicy.OneMerge
            {
                internal readonly IList<ParallelLeafReader> parallelReaders = new List();
                internal readonly long schemaGen;
                internal ReindexingOneMerge(IList<SegmentCommitInfo> segments) : base(segments)
                {
                    // Commit up front to which schemaGen we will merge; we don't want a schema change
                    // sneaking in for some of our leaf readers but not others:
                    schemaGen = this.pclass.pclass.GetMergingSchemaGen();
                    long currentSchemaGen = this.pclass.pclass.GetCurrentSchemaGen();
                    // Defensive sanity check:
                    if (schemaGen > currentSchemaGen)
                    {
                        throw new InvalidOperationException("currentSchemaGen (" + currentSchemaGen + ") must always be >= mergingSchemaGen (" + schemaGen + ")");
                    }
                }

                public override CodecReader WrapForMerge(CodecReader reader)
                {
                    LeafReader wrapped = this.pclass.pclass.GetCurrentReader(reader, schemaGen);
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

                private readonly ReindexingMergePolicy pclass;
            }

            internal class ReindexingMergeSpecification : Org.Apache.Lucene.Index.MergePolicy.MergeSpecification
            {
                public override void Add(Org.Apache.Lucene.Index.MergePolicy.OneMerge merge)
                {
                    base.Add(new ReindexingOneMerge(merge.segments));
                }

                public override string SegString(Org.Apache.Lucene.Store.Directory dir)
                {
                    return "ReindexingMergeSpec(" + base.SegString(dir) + ")";
                }
            }

            internal virtual Org.Apache.Lucene.Index.MergePolicy.MergeSpecification Wrap(Org.Apache.Lucene.Index.MergePolicy.MergeSpecification spec)
            {
                Org.Apache.Lucene.Index.MergePolicy.MergeSpecification wrapped = null;
                if (spec != null)
                {
                    wrapped = new ReindexingMergeSpecification();
                    foreach (Org.Apache.Lucene.Index.MergePolicy.OneMerge merge in spec.merges)
                    {
                        wrapped.Add(merge);
                    }
                }

                return wrapped;
            }

            /// <summary>
            /// Create a new {@code MergePolicy} that sorts documents with the given {@code sort}.
            /// </summary>
            public ReindexingMergePolicy(MergePolicy @in) : base(@in)
            {
            }

            public override Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
            {
                return Wrap(@in.FindMerges(mergeTrigger, segmentInfos, mergeContext));
            }

            public override Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindForcedMerges(SegmentInfos segmentInfos, int maxSegmentCount, Dictionary<SegmentCommitInfo, bool> segmentsToMerge, MergeContext mergeContext)
            {
                // TODO: do we need to force-force this?  Ie, wrapped MP may think index is already
                // optimized, yet maybe its schemaGen is old?  need test!
                return Wrap(@in.FindForcedMerges(segmentInfos, maxSegmentCount, segmentsToMerge, mergeContext));
            }

            public override Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindForcedDeletesMerges(SegmentInfos segmentInfos, MergeContext mergeContext)
            {
                return Wrap(@in.FindForcedDeletesMerges(segmentInfos, mergeContext));
            }

            public override Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindFullFlushMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
            {
                return Wrap(@in.FindFullFlushMerges(mergeTrigger, segmentInfos, mergeContext));
            }

            public override bool UseCompoundFile(SegmentInfos segments, SegmentCommitInfo newSegment, MergeContext mergeContext)
            {
                return @in.UseCompoundFile(segments, newSegment, mergeContext);
            }

            public override string ToString()
            {
                return "ReindexingMergePolicy(" + @in + ")";
            }
        }

        internal static long GetSchemaGen(Org.Apache.Lucene.Index.SegmentInfo info)
        {
            string s = info.GetDiagnostics()[SCHEMA_GEN_KEY];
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

    private ReindexingReader GetReindexer(System.IO.DirectoryInfo root)
    {
        return new AnonymousReindexingReader(root);
    }

    private sealed class AnonymousReindexingReader : ReindexingReader
    {
        protected override Org.Apache.Lucene.Index.IndexWriterConfig GetIndexWriterConfig()
        {
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            TieredMergePolicy tmp = new TieredMergePolicy();
            // We write tiny docs, so we need tiny floor to avoid O(N^2) merging:
            tmp.SetFloorSegmentMB(0.01);
            iwc.SetMergePolicy(tmp);
            return iwc;
        }

        protected override Org.Apache.Lucene.Store.Directory OpenDirectory(System.IO.DirectoryInfo path)
        {
            MockDirectoryWrapper dir = NewMockFSDirectory(path);
            dir.SetUseSlowOpenClosers(false);
            dir.SetThrottling(Throttling.NEVER);
            return dir;
        }

        protected override void Reindex(long oldSchemaGen, long newSchemaGen, LeafReader reader, Org.Apache.Lucene.Store.Directory parallelDir)
        {
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            // The order of our docIDs must precisely match incoming reader:
            iwc.SetMergePolicy(new LogByteSizeMergePolicy());
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(parallelDir, iwc);
            int maxDoc = reader.MaxDoc();
            StoredFields storedFields = reader.StoredFields();
            // Slowly parse the stored field into a new doc values field:
            for (int i = 0; i < maxDoc; i++)
            {
                // TODO: is this still O(blockSize^2)?
                Org.Apache.Lucene.Document.Document oldDoc = storedFields.Document(i);
                Org.Apache.Lucene.Document.Document newDoc = new Org.Apache.Lucene.Document.Document();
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
    private ReindexingReader GetReindexerNewDVFields(System.IO.DirectoryInfo root, AtomicInt64 currentSchemaGen)
    {
        return new AnonymousReindexingReader1(root, currentSchemaGen);
    }

    private sealed class AnonymousReindexingReader1 : ReindexingReader
    {
        protected override Org.Apache.Lucene.Index.IndexWriterConfig GetIndexWriterConfig()
        {
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            TieredMergePolicy tmp = new TieredMergePolicy();
            // We write tiny docs, so we need tiny floor to avoid O(N^2) merging:
            tmp.SetFloorSegmentMB(0.01);
            iwc.SetMergePolicy(tmp);
            return iwc;
        }

        protected override Org.Apache.Lucene.Store.Directory OpenDirectory(System.IO.DirectoryInfo path)
        {
            MockDirectoryWrapper dir = NewMockFSDirectory(path);
            dir.SetUseSlowOpenClosers(false);
            dir.SetThrottling(Throttling.NEVER);
            return dir;
        }

        protected override void Reindex(long oldSchemaGen, long newSchemaGen, LeafReader reader, Org.Apache.Lucene.Store.Directory parallelDir)
        {
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            // The order of our docIDs must precisely match incoming reader:
            iwc.SetMergePolicy(new LogByteSizeMergePolicy());
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(parallelDir, iwc);
            int maxDoc = reader.MaxDoc();
            StoredFields storedFields = reader.StoredFields();
            if (oldSchemaGen <= 0)
            {
                // Must slowly parse the stored field into a new doc values field:
                for (int i = 0; i < maxDoc; i++)
                {
                    // TODO: is this still O(blockSize^2)?
                    Org.Apache.Lucene.Document.Document oldDoc = storedFields.Document(i);
                    Org.Apache.Lucene.Document.Document newDoc = new Org.Apache.Lucene.Document.Document();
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
                    Org.Apache.Lucene.Document.Document newDoc = new Org.Apache.Lucene.Document.Document();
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
                System.@out.Println(Thread.CurrentThread().GetName() + ": TEST: now check parallel number DVs field=" + fieldName + " r=" + r + " parR=" + parR);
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
                Org.Apache.Lucene.Document.Document oldDoc = storedFields.Document(i);
                long value = long.Parse(oldDoc["text"].Split(" ")[1]);
                AssertEquals(i, numbers.NextDoc());
                if (value != numbers.LongValue())
                {
                    if (DEBUG)
                        System.@out.Println("FAIL: docID=" + i + " " + oldDoc + " value=" + value + " number=" + numbers.LongValue() + " numbers=" + numbers);
                    failed = true;
                }
                else if (failed)
                {
                    if (DEBUG)
                        System.@out.Println("OK: docID=" + i + " " + oldDoc + " value=" + value + " number=" + numbers.LongValue());
                }
            }

            AssertFalse("FAILED field=" + fieldName + " r=" + r, failed);
        }

        private readonly System.IO.DirectoryInfo root;
        private readonly AtomicInt64 currentSchemaGen;
        public AnonymousReindexingReader1(System.IO.DirectoryInfo root, AtomicInt64 currentSchemaGen) : base(root)
        {
            this.root = root;
            this.currentSchemaGen = currentSchemaGen;
        }
    }

    /// <summary>
    /// Schema change by adding changing how the same "number" DV field is indexed.
    /// </summary>
    private ReindexingReader GetReindexerSameDVField(System.IO.DirectoryInfo root, AtomicInt64 currentSchemaGen, AtomicInt64 mergingSchemaGen)
    {
        return new AnonymousReindexingReader2(root, currentSchemaGen, mergingSchemaGen);
    }

    private sealed class AnonymousReindexingReader2 : ReindexingReader
    {
        protected override Org.Apache.Lucene.Index.IndexWriterConfig GetIndexWriterConfig()
        {
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            TieredMergePolicy tmp = new TieredMergePolicy();
            // We write tiny docs, so we need tiny floor to avoid O(N^2) merging:
            tmp.SetFloorSegmentMB(0.01);
            iwc.SetMergePolicy(tmp);
            if (TEST_NIGHTLY)
            {
                // during nightly tests, we might use too many files if we aren't careful
                iwc.SetUseCompoundFile(true);
            }

            return iwc;
        }

        protected override Org.Apache.Lucene.Store.Directory OpenDirectory(System.IO.DirectoryInfo path)
        {
            MockDirectoryWrapper dir = NewMockFSDirectory(path);
            dir.SetUseSlowOpenClosers(false);
            dir.SetThrottling(Throttling.NEVER);
            return dir;
        }

        protected override void Reindex(long oldSchemaGen, long newSchemaGen, LeafReader reader, Org.Apache.Lucene.Store.Directory parallelDir)
        {
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            // The order of our docIDs must precisely match incoming reader:
            iwc.SetMergePolicy(new LogByteSizeMergePolicy());
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(parallelDir, iwc);
            int maxDoc = reader.MaxDoc();
            StoredFields storedFields = reader.StoredFields();
            if (oldSchemaGen <= 0)
            {
                // Must slowly parse the stored field into a new doc values field:
                for (int i = 0; i < maxDoc; i++)
                {
                    // TODO: is this still O(blockSize^2)?
                    Org.Apache.Lucene.Document.Document oldDoc = storedFields.Document(i);
                    Org.Apache.Lucene.Document.Document newDoc = new Org.Apache.Lucene.Document.Document();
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
                    Org.Apache.Lucene.Document.Document newDoc = new Org.Apache.Lucene.Document.Document();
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
                System.@out.Println(Thread.CurrentThread().GetName() + ": TEST: now check parallel number DVs r=" + r + " parR=" + parR);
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
                Org.Apache.Lucene.Document.Document oldDoc = storedFields.Document(i);
                long value = long.Parse(oldDoc["text"].Split(" ")[1]);
                value *= schemaGen;
                AssertEquals(i, numbers.NextDoc());
                if (value != numbers.LongValue())
                {
                    System.@out.Println("FAIL: docID=" + i + " " + oldDoc + " value=" + value + " number=" + numbers.LongValue() + " numbers=" + numbers);
                    failed = true;
                }
                else if (failed)
                {
                    System.@out.Println("OK: docID=" + i + " " + oldDoc + " value=" + value + " number=" + numbers.LongValue());
                }
            }

            AssertFalse("FAILED r=" + r, failed);
        }

        private readonly System.IO.DirectoryInfo root;
        private readonly AtomicInt64 currentSchemaGen;
        private readonly AtomicInt64 mergingSchemaGen;
        public AnonymousReindexingReader2(System.IO.DirectoryInfo root, AtomicInt64 currentSchemaGen, AtomicInt64 mergingSchemaGen) : base(root)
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
        System.IO.DirectoryInfo root = CreateTempDir();
        ReindexingReader reindexer = GetReindexerNewDVFields(root, currentSchemaGen);
        reindexer.Commit();
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("text", "number " + Random().NextLong(), Field.Store.YES));
        reindexer.w.AddDocument(doc);
        if (DEBUG)
            System.@out.Println(Thread.CurrentThread().GetName() + ": TEST: refresh @ 1 doc");
        reindexer.mgr.MaybeRefresh();
        Org.Apache.Lucene.Index.DirectoryReader r = reindexer.mgr.Acquire();
        if (DEBUG)
            System.@out.Println(Thread.CurrentThread().GetName() + ": TEST: got reader=" + r);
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
            System.@out.Println(Thread.CurrentThread().GetName() + ": TEST: increment schemaGen");
        if (DEBUG)
            System.@out.Println(Thread.CurrentThread().GetName() + ": TEST: commit");
        reindexer.Commit();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("text", "number " + Random().NextLong(), Field.Store.YES));
        reindexer.w.AddDocument(doc);
        if (DEBUG)
            System.@out.Println("TEST: refresh @ 2 docs");
        reindexer.mgr.MaybeRefresh();
        // reindexer.printRefCounts();
        r = reindexer.mgr.Acquire();
        if (DEBUG)
            System.@out.Println("TEST: got reader=" + r);
        try
        {
            CheckAllNumberDVs(r, "number_" + currentSchemaGen.Get(), true, 1);
        }
        finally
        {
            reindexer.mgr.Release(r);
        }

        if (DEBUG)
            System.@out.Println("TEST: forceMerge");
        reindexer.w.ForceMerge(1);
        currentSchemaGen.IncrementAndGet();
        if (DEBUG)
            System.@out.Println("TEST: commit");
        reindexer.Commit();
        if (DEBUG)
            System.@out.Println("TEST: refresh after forceMerge");
        reindexer.mgr.MaybeRefresh();
        r = reindexer.mgr.Acquire();
        if (DEBUG)
            System.@out.Println("TEST: got reader=" + r);
        try
        {
            CheckAllNumberDVs(r, "number_" + currentSchemaGen.Get(), true, 1);
        }
        finally
        {
            reindexer.mgr.Release(r);
        }

        if (DEBUG)
            System.@out.Println("TEST: close writer");
        reindexer.Dispose();
    }

    public virtual void TestRandomMultipleSchemaGens()
    {
        AtomicInt64 currentSchemaGen = new AtomicInt64();
        ReindexingReader reindexer = null;
        // TODO: separate refresh thread, search threads, indexing threads
        int numDocs = AtLeast(TEST_NIGHTLY ? 20000 : 200);
        int maxID = 0;
        System.IO.DirectoryInfo root = CreateTempDir();
        int refreshEveryNumDocs = 100;
        int commitCloseNumDocs = 1000;
        for (int i = 0; i < numDocs; i++)
        {
            if (reindexer == null)
            {
                reindexer = GetReindexerNewDVFields(root, currentSchemaGen);
            }

            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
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
                    System.@out.Println(Thread.CurrentThread().GetName() + ": TEST TOP: refresh @ " + (i + 1) + " docs");
                reindexer.mgr.MaybeRefresh();
                Org.Apache.Lucene.Index.DirectoryReader r = reindexer.mgr.Acquire();
                if (DEBUG)
                    System.@out.Println(Thread.CurrentThread().GetName() + ": TEST TOP: got reader=" + r);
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
                    System.@out.Println(Thread.CurrentThread().GetName() + ": TEST TOP: advance schemaGen to " + currentSchemaGen);
            }

            if (i > 0 && Random().NextInt(10) == 7)
            {
                // Random delete:
                reindexer.w.DeleteDocuments(new Term("id", "" + Random().NextInt(i)));
            }

            if (Random().NextInt(commitCloseNumDocs) == 17)
            {
                if (DEBUG)
                    System.@out.Println(Thread.CurrentThread().GetName() + ": TEST TOP: commit @ " + (i + 1) + " docs");
                reindexer.Commit();
                // reindexer.printRefCounts();
                commitCloseNumDocs = (int)((1.25 * commitCloseNumDocs));
            }

            // Sometimes close & reopen writer/manager, to confirm the parallel segments persist:
            if (Random().NextInt(commitCloseNumDocs) == 17)
            {
                if (DEBUG)
                    System.@out.Println(Thread.CurrentThread().GetName() + ": TEST TOP: close writer @ " + (i + 1) + " docs");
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
        System.IO.DirectoryInfo root = CreateTempDir();
        int refreshEveryNumDocs = 100;
        int commitCloseNumDocs = 1000;
        for (int i = 0; i < numDocs; i++)
        {
            if (reindexer == null)
            {
                if (DEBUG)
                    System.@out.Println(Thread.CurrentThread().GetName() + ": TEST TOP: open new reader/writer");
                reindexer = GetReindexerSameDVField(root, currentSchemaGen, mergingSchemaGen);
            }

            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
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
                    System.@out.Println(Thread.CurrentThread().GetName() + ": TEST TOP: refresh @ " + (i + 1) + " docs");
                reindexer.mgr.MaybeRefresh();
                Org.Apache.Lucene.Index.DirectoryReader r = reindexer.mgr.Acquire();
                if (DEBUG)
                    System.@out.Println(Thread.CurrentThread().GetName() + ": TEST TOP: got reader=" + r);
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
                    System.@out.Println(Thread.CurrentThread().GetName() + ": TEST TOP: advance schemaGen to " + currentSchemaGen);
                if (Random().NextBoolean())
                {
                    mergingSchemaGen.IncrementAndGet();
                    if (DEBUG)
                        System.@out.Println(Thread.CurrentThread().GetName() + ": TEST TOP: advance mergingSchemaGen to " + mergingSchemaGen);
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
                    System.@out.Println(Thread.CurrentThread().GetName() + ": TEST TOP: commit @ " + (i + 1) + " docs");
                reindexer.Commit();
                // reindexer.printRefCounts();
                commitCloseNumDocs = (int)((1.25 * commitCloseNumDocs));
            }

            // Sometimes close & reopen writer/manager, to confirm the parallel segments persist:
            if (Random().NextInt(commitCloseNumDocs) == 17)
            {
                if (DEBUG)
                    System.@out.Println(Thread.CurrentThread().GetName() + ": TEST TOP: close writer @ " + (i + 1) + " docs");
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
        using (Org.Apache.Lucene.Store.Directory dir = NewFSDirectory(root.Resolve("index")))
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
                        Org.Apache.Lucene.Document.Document doc = storedFields.Document(i);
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
        System.IO.DirectoryInfo tempPath = CreateTempDir();
        ReindexingReader reindexer = GetReindexer(tempPath);
        // Start with initial empty commit:
        reindexer.Commit();
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("text", "number " + Random().NextLong(), Field.Store.YES));
        reindexer.w.AddDocument(doc);
        if (DEBUG)
            System.@out.Println("TEST: refresh @ 1 doc");
        reindexer.mgr.MaybeRefresh();
        Org.Apache.Lucene.Index.DirectoryReader r = reindexer.mgr.Acquire();
        if (DEBUG)
            System.@out.Println("TEST: got reader=" + r);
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
            System.@out.Println("TEST: commit");
        reindexer.Commit();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("text", "number " + Random().NextLong(), Field.Store.YES));
        reindexer.w.AddDocument(doc);
        if (DEBUG)
            System.@out.Println("TEST: refresh @ 2 docs");
        reindexer.mgr.MaybeRefresh();
        // reindexer.printRefCounts();
        r = reindexer.mgr.Acquire();
        if (DEBUG)
            System.@out.Println("TEST: got reader=" + r);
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
            System.@out.Println("TEST: forceMerge");
        reindexer.w.ForceMerge(1);
        if (DEBUG)
            System.@out.Println("TEST: commit");
        reindexer.Commit();
        if (DEBUG)
            System.@out.Println("TEST: refresh after forceMerge");
        reindexer.mgr.MaybeRefresh();
        r = reindexer.mgr.Acquire();
        if (DEBUG)
            System.@out.Println("TEST: got reader=" + r);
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
            System.@out.Println("TEST: close writer");
        reindexer.Dispose();
    }

    public virtual void TestRandom()
    {
        System.IO.DirectoryInfo root = CreateTempDir();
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

            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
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
                    System.@out.Println("TEST: refresh @ " + (i + 1) + " docs");
                reindexer.mgr.MaybeRefresh();
                Org.Apache.Lucene.Index.DirectoryReader r = reindexer.mgr.Acquire();
                if (DEBUG)
                    System.@out.Println("TEST: got reader=" + r);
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
                    System.@out.Println("TEST: commit @ " + (i + 1) + " docs");
                reindexer.Commit();
                commitCloseNumDocs = (int)((1.25 * commitCloseNumDocs));
            }

            // Sometimes close & reopen writer/manager, to confirm the parallel segments persist:
            if (Random().NextInt(commitCloseNumDocs) == 17)
            {
                if (DEBUG)
                    System.@out.Println("TEST: close writer @ " + (i + 1) + " docs");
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
            Org.Apache.Lucene.Document.Document oldDoc = storedFields.Document(i);
            long value = multiplier * long.Parse(oldDoc["text"].Split(" ")[1]);
            AssertEquals(i, numbers.NextDoc());
            if (value != numbers.LongValue())
            {
                System.@out.Println("FAIL: docID=" + i + " " + oldDoc + " value=" + value + " number=" + numbers.LongValue() + " numbers=" + numbers);
                failed = true;
            }
            else if (failed)
            {
                System.@out.Println("OK: docID=" + i + " " + oldDoc + " value=" + value + " number=" + numbers.LongValue());
            }
        }

        if (failed)
        {
            if (r is LeafReader == false)
            {
                System.@out.Println("TEST FAILED; check leaves");
                foreach (LeafReaderContext ctx in r.Leaves())
                {
                    System.@out.Println("CHECK LEAF=" + ctx.Reader());
                    CheckAllNumberDVs(ctx.Reader(), fieldName, false, 1);
                }
            }

            if (doThrow)
            {
                AssertFalse("FAILED field=" + fieldName + " r=" + r, failed);
            }
            else
            {
                System.@out.Println("FAILED field=" + fieldName + " r=" + r);
            }
        }
    }

    private static void TestNumericDVSort(IndexSearcher s)
    {
        // Confirm we can sort by the new DV field:
        TopDocs hits = s.Search(new MatchAllDocsQuery(), 100, new Sort(new SortField("number", SortField.Type.LONG)));
        StoredFields storedFields = s.StoredFields();
        long last = long.MinValue;
        foreach (ScoreDoc scoreDoc in hits.scoreDocs)
        {
            long value = long.Parse(storedFields.Document(scoreDoc.doc)["text"].Split(" ")[1]);
            AssertTrue(value >= last);
            AssertEquals(value, ((long)(((FieldDoc)(scoreDoc)).fields[0])).LongValue());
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

            DummyArrays.Sort(hits.scoreDocs, Comparator.ComparingInt(((a) => a.doc)));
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
    internal static readonly Regex SEG_GEN_SUB_DIR_PATTERN = Pattern.Compile("^[a-z0-9]+_([0-9]+)$");
    private static IList<System.IO.DirectoryInfo> SegSubDirs(System.IO.DirectoryInfo segsPath)
    {
        IList<System.IO.DirectoryInfo> result = new List();
        using (DirectoryStream<System.IO.DirectoryInfo> stream = Files.NewDirectoryStream(segsPath))
        {
            foreach (System.IO.DirectoryInfo path in stream)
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
