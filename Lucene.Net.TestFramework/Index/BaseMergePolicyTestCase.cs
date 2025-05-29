using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Index.MergePolicy;
using Org.Apache.Lucene.Internal.Tests;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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

namespace Org.Apache.Lucene.Tests.Index;
public abstract class BaseMergePolicyTestCase : LuceneTestCase
{
    private static readonly IndexWriterAccess INDEX_WRITER_ACCESS = TestSecrets.GetIndexWriterAccess();
    /// <summary>
    /// Create a new {@link MergePolicy} instance.
    /// </summary>
    protected abstract MergePolicy MergePolicy();
    /// <summary>
    /// Assert that the given segment infos match expectations of the merge policy, assuming segments
    /// that have only been either flushed or merged with this merge policy.
    /// </summary>
    protected abstract void AssertSegmentInfos(MergePolicy policy, SegmentInfos infos);
    /// <summary>
    /// Assert that the given merge matches expectations of the merge policy.
    /// </summary>
    protected abstract void AssertMerge(MergePolicy policy, Org.Apache.Lucene.Index.MergePolicy.MergeSpecification merge);
    public virtual void TestForceMergeNotNeeded()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            AtomicBoolean mayMerge = new AtomicBoolean(true);
            MergeScheduler mergeScheduler = new AnonymousSerialMergeScheduler(mayMerge);
            MergePolicy mp = MergePolicy();
            AssumeFalse("this test cannot tolerate random forceMerges", mp.ToString().Contains("MockRandomMergePolicy"));
            mp.SetNoCFSRatio(Random().NextBoolean() ? 0 : 1);
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
            iwc.SetMergeScheduler(mergeScheduler);
            iwc.SetMergePolicy(mp);
            Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
            int numSegments = TestUtil.NextInt(Random(), 2, 20);
            for (int i = 0; i < numSegments; ++i)
            {
                int numDocs = TestUtil.NextInt(Random(), 1, 5);
                for (int j = 0; j < numDocs; ++j)
                {
                    writer.AddDocument(new Org.Apache.Lucene.Document.Document());
                }

                DirectoryReader.Open(writer).Dispose();
            }

            for (int i = 5; i >= 0; --i)
            {
                int segmentCount = INDEX_WRITER_ACCESS.GetSegmentCount(writer);
                int maxNumSegments = i == 0 ? 1 : TestUtil.NextInt(Random(), 1, 10);
                mayMerge.Set(segmentCount > maxNumSegments);
                if (VERBOSE)
                {
                    System.@out.Println("TEST: now forceMerge(maxNumSegments=" + maxNumSegments + ") vs segmentCount=" + segmentCount);
                }

                writer.ForceMerge(maxNumSegments);
            }

            writer.Dispose();
        }
    }

    private sealed class AnonymousSerialMergeScheduler : SerialMergeScheduler
    {
        public override void Merge(MergeSource mergeSource, MergeTrigger trigger)
        {
            lock (this)
            {
                if (mayMerge.Get() == false)
                {
                    MergePolicy.OneMerge merge = mergeSource.GetNextMerge();
                    if (merge != null)
                    {
                        System.@out.Println("TEST: we should not need any merging, yet merge policy returned merge " + merge);
                        throw new InvalidOperationException();
                    }
                }

                base.Merge(mergeSource, trigger);
            }
        }

        private readonly AtomicBoolean mayMerge;
        public AnonymousSerialMergeScheduler(AtomicBoolean mayMerge)
        {
            this.mayMerge = mayMerge;
        }
    }

    public virtual void TestFindForcedDeletesMerges()
    {
        MergePolicy mp = MergePolicy();
        if (mp is FilterMergePolicy)
        {
            AssumeFalse("test doesn't work with MockRandomMP", ((FilterMergePolicy)(mp)).Unwrap() is MockRandomMergePolicy);
        }

        SegmentInfos infos = new SegmentInfos(Version.LATEST.major);
        using (Org.Apache.Lucene.Store.Directory directory = NewDirectory())
        {
            MergePolicy.MergeContext context = new MockMergeContext(((s) => 0));
            int numSegs = Random().NextInt(10);
            for (int i = 0; i < numSegs; i++)
            {
                Org.Apache.Lucene.Index.SegmentInfo info = new Org.Apache.Lucene.Index.SegmentInfo(directory, Version.LATEST, Version.LATEST, TestUtil.RandomSimpleString(Random()), Random().NextInt(int.MaxValue), Random().NextBoolean(), false, null, Collections.EmptyMap(), TestUtil.RandomSimpleString(Random(), StringHelper.ID_LENGTH, StringHelper.ID_LENGTH).GetBytes(StandardCharsets.US_ASCII), Collections.EmptyMap(), null);
                info.SetFiles(Collections.EmptyList());
                infos.Add(new SegmentCommitInfo(info, Random().NextInt(1), 0, -1, -1, -1, StringHelper.RandomId()));
            }

            MergePolicy.MergeSpecification forcedDeletesMerges = mp.FindForcedDeletesMerges(infos, context);
            if (forcedDeletesMerges != null)
            {
                AssertEquals(0, forcedDeletesMerges.merges.Count);
            }
        }
    }

    /// <summary>
    /// Simple mock merge context for tests
    /// </summary>
    public sealed class MockMergeContext : MergePolicy.MergeContext
    {
        private readonly ToIntFunction<SegmentCommitInfo> numDeletesFunc;
        private readonly InfoStream infoStream = new AnonymousNullInfoStream();
        private sealed class AnonymousNullInfoStream : NullInfoStream
        {
            public override bool IsEnabled(string component)
            {
                // otherwise tests that simulate merging may bottleneck on generating messages
                return false;
            }
        }

        private HashSet<SegmentCommitInfo> mergingSegments = Collections.EmptySet();
        public MockMergeContext(ToIntFunction<SegmentCommitInfo> numDeletesFunc)
        {
            this.numDeletesFunc = numDeletesFunc;
        }

        public int NumDeletesToMerge(SegmentCommitInfo info)
        {
            return numDeletesFunc.ApplyAsInt(info);
        }

        public int NumDeletedDocs(SegmentCommitInfo info)
        {
            return NumDeletesToMerge(info);
        }

        public InfoStream GetInfoStream()
        {
            return infoStream;
        }

        public HashSet<SegmentCommitInfo> GetMergingSegments()
        {
            return mergingSegments;
        }

        public void SetMergingSegments(HashSet<SegmentCommitInfo> mergingSegments)
        {
            this.mergingSegments = mergingSegments;
        }
    }

    /// <summary>
    /// Make a new {@link SegmentCommitInfo} with the given {@code maxDoc}, {@code numDeletedDocs} and
    /// {@code sizeInBytes}, which are usually the numbers that merge policies care about.
    /// </summary>
    protected static SegmentCommitInfo MakeSegmentCommitInfo(string name, int maxDoc, int numDeletedDocs, double sizeMB, string source)
    {
        if (name.StartsWith("_") == false)
        {
            throw new ArgumentException("name must start with an _, got " + name);
        }

        byte[] id = new byte[StringHelper.ID_LENGTH];
        Random().NextBytes(id);
        Org.Apache.Lucene.Index.SegmentInfo info = new Org.Apache.Lucene.Index.SegmentInfo(FAKE_DIRECTORY, Version.LATEST, Version.LATEST, name, maxDoc, false, false, TestUtil.GetDefaultCodec(), Collections.EmptyMap(), id, Collections.SingletonMap(IndexWriter.SOURCE, source), null);
        info.SetFiles(Collections.Singleton(name + "_size=" + Convert.ToString((long)((sizeMB * 1024 * 1024))) + ".fake"));
        return new SegmentCommitInfo(info, numDeletedDocs, 0, 0, 0, 0, StringHelper.RandomId());
    }

    /// <summary>
    /// A directory that computes the length of a file based on its name.
    /// </summary>
    private static readonly Org.Apache.Lucene.Store.Directory FAKE_DIRECTORY = new AnonymousOrgApacheLuceneStoreDirectory();
    private sealed class AnonymousOrgApacheLuceneStoreDirectory : Org.Apache.Lucene.Store.Directory
    {
        public override string[] ListAll()
        {
            throw new NotSupportedException();
        }

        public override void DeleteFile(string name)
        {
            throw new NotSupportedException();
        }

        public override long FileLength(string name)
        {
            if (name.EndsWith(".liv"))
            {
                return 0L;
            }

            if (name.EndsWith(".fake") == false)
            {
                throw new ArgumentException(name);
            }

            int startIndex = name.IndexOf("_size=") + "_size=".Length();
            int endIndex = name.Length() - ".fake".Length();
            return long.Parse(name.Substring(startIndex, endIndex));
        }

        public override Org.Apache.Lucene.Store.IndexOutput CreateOutput(string name, Org.Apache.Lucene.Store.IOContext context)
        {
            throw new NotSupportedException();
        }

        public override Org.Apache.Lucene.Store.IndexOutput CreateTempOutput(string prefix, string suffix, Org.Apache.Lucene.Store.IOContext context)
        {
            throw new NotSupportedException();
        }

        public override void Sync(Collection<string> names)
        {
            throw new NotSupportedException();
        }

        public override void Rename(string source, string dest)
        {
            throw new NotSupportedException();
        }

        public override void SyncMetaData()
        {
            throw new NotSupportedException();
        }

        public override IndexInput OpenInput(string name, Org.Apache.Lucene.Store.IOContext context)
        {
            throw new NotSupportedException();
        }

        public override Org.Apache.Lucene.Store.Lock ObtainLock(string name)
        {
            throw new NotSupportedException();
        }

        public override void Dispose()
        {
            throw new NotSupportedException();
        }

        public override HashSet<string> GetPendingDeletions()
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>
    /// Apply a merge to a {@link SegmentInfos} instance, accumulating the number of written bytes into
    /// {@code stats}.
    /// </summary>
    protected static SegmentInfos ApplyMerge(SegmentInfos infos, Org.Apache.Lucene.Index.MergePolicy.OneMerge merge, string mergedSegmentName, IOStats stats)
    {
        int newMaxDoc = 0;
        double newSize = 0;
        foreach (SegmentCommitInfo sci in merge.segments)
        {
            int numLiveDocs = sci.info.MaxDoc() - sci.GetDelCount();
            newSize += (double)(sci.SizeInBytes()) * numLiveDocs / sci.info.MaxDoc() / 1024 / 1024;
            newMaxDoc += numLiveDocs;
        }

        SegmentCommitInfo mergedInfo = MakeSegmentCommitInfo(mergedSegmentName, newMaxDoc, 0, newSize, IndexWriter.SOURCE_MERGE);
        HashSet<SegmentCommitInfo> mergedAway = new HashSet(merge.segments);
        bool mergedSegmentAdded = false;
        SegmentInfos newInfos = new SegmentInfos(Version.LATEST.major);
        for (int i = 0; i < infos.Count(); ++i)
        {
            SegmentCommitInfo info = infos.Info(i);
            if (mergedAway.Contains(info))
            {
                if (mergedSegmentAdded == false)
                {
                    newInfos.Add(mergedInfo);
                    mergedSegmentAdded = true;
                }
            }
            else
            {
                newInfos.Add(info);
            }
        }

        stats.mergeBytesWritten += newSize * 1024 * 1024;
        return newInfos;
    }

    /// <summary>
    /// Apply {@code numDeletes} uniformly across all segments of {@code infos}.
    /// </summary>
    protected static SegmentInfos ApplyDeletes(SegmentInfos infos, int numDeletes)
    {
        IList<SegmentCommitInfo> infoList = infos.AsList();
        int totalNumDocs = infoList.Stream().MapToInt(((s) => s.info.MaxDoc() - s.GetDelCount())).Sum();
        if (numDeletes > totalNumDocs)
        {
            throw new ArgumentException("More deletes than documents");
        }

        double w = (double)(numDeletes) / totalNumDocs;
        IList<SegmentCommitInfo> newInfoList = new List();
        for (int i = 0; i < infoList.Count; ++i)
        {
            if (!(numDeletes >= 0))
                Debug.Fail("numDeletes>=0");
            SegmentCommitInfo sci = infoList[i];
            int segDeletes;
            if (i == infoList.Count - 1)
            {
                segDeletes = numDeletes;
            }
            else
            {
                segDeletes = Math.Min(numDeletes, (int)(Math.Ceil(w * (sci.info.MaxDoc() - sci.GetDelCount()))));
            }

            int newDelCount = sci.GetDelCount() + segDeletes;
            if (!(newDelCount <= sci.info.MaxDoc()))
                Debug.Fail("newDelCount<=sci.info.MaxDoc()");
            if (newDelCount < sci.info.MaxDoc())
            {
                // drop fully deleted segments
                SegmentCommitInfo newInfo = new SegmentCommitInfo(sci.info, sci.GetDelCount() + segDeletes, 0, sci.GetDelGen() + 1, sci.GetFieldInfosGen(), sci.GetDocValuesGen(), StringHelper.RandomId());
                newInfoList.Add(newInfo);
            }

            numDeletes -= segDeletes;
        }

        if (!(numDeletes == 0))
            Debug.Fail("numDeletes==0");
        SegmentInfos newInfos = new SegmentInfos(Version.LATEST.major);
        newInfos.AddAll(newInfoList);
        return newInfos;
    }

    /// <summary>
    /// Simulate an append-only use-case, ie. there are no deletes.
    /// </summary>
    public virtual void TestSimulateAppendOnly()
    {
        DoTestSimulateAppendOnly(MergePolicy(), 100000000, 10000);
    }

    /// <summary>
    /// Simulate an append-only use-case, ie. there are no deletes. {@code totalDocs} exist in the
    /// index in the end, and flushes contribute at most {@code maxDocsPerFlush} documents.
    /// </summary>
    protected virtual void DoTestSimulateAppendOnly(MergePolicy mergePolicy, int totalDocs, int maxDocsPerFlush)
    {
        IOStats stats = new IOStats();
        AtomicInt64 segNameGenerator = new AtomicInt64();
        MergeContext mergeContext = new MockMergeContext(SegmentCommitInfo.GetDelCount());
        SegmentInfos segmentInfos = new SegmentInfos(Version.LATEST.major);
        // 5kB
        double avgDocSizeMB = 5. / 1024;
        for (int numDocs = 0; numDocs < totalDocs;)
        {
            int flushDocCount = TestUtil.NextInt(Random(), 1, maxDocsPerFlush);
            numDocs += flushDocCount;
            double flushSizeMB = flushDocCount * avgDocSizeMB;
            stats.flushBytesWritten += flushSizeMB * 1024 * 1024;
            segmentInfos.Add(MakeSegmentCommitInfo("_" + segNameGenerator.GetAndIncrement(), flushDocCount, 0, flushSizeMB, IndexWriter.SOURCE_FLUSH));
            Org.Apache.Lucene.Index.MergePolicy.MergeSpecification merges = mergePolicy.FindFullFlushMerges(MergeTrigger.SEGMENT_FLUSH, segmentInfos, mergeContext);
            if (merges == null)
            {
                merges = mergePolicy.FindMerges(MergeTrigger.SEGMENT_FLUSH, segmentInfos, mergeContext);
            }

            while (merges != null)
            {
                AssertTrue(merges.merges.Count > 0);
                AssertMerge(mergePolicy, merges);
                foreach (Org.Apache.Lucene.Index.MergePolicy.OneMerge oneMerge in merges.merges)
                {
                    segmentInfos = ApplyMerge(segmentInfos, oneMerge, "_" + segNameGenerator.GetAndIncrement(), stats);
                }

                merges = mergePolicy.FindMerges(MergeTrigger.MERGE_FINISHED, segmentInfos, mergeContext);
            }

            AssertSegmentInfos(mergePolicy, segmentInfos);
        }

        if (VERBOSE)
        {
            System.@out.Println("Write amplification for append-only: " + (double)((stats.flushBytesWritten + stats.mergeBytesWritten)) / stats.flushBytesWritten);
        }
    }

    /// <summary>
    /// Simulate an update use-case where documents are uniformly updated across segments.
    /// </summary>
    public virtual void TestSimulateUpdates()
    {
        int numDocs = AtLeast(1000000);
        DoTestSimulateUpdates(MergePolicy(), numDocs, 2500);
    }

    /// <summary>
    /// Simulate an update use-case where documents are uniformly updated across segments. {@code
    /// totalDocs} exist in the index in the end, and flushes contribute at most {@code
    /// maxDocsPerFlush} documents.
    /// </summary>
    protected virtual void DoTestSimulateUpdates(MergePolicy mergePolicy, int totalDocs, int maxDocsPerFlush)
    {
        IOStats stats = new IOStats();
        AtomicInt64 segNameGenerator = new AtomicInt64();
        MergeContext mergeContext = new MockMergeContext(SegmentCommitInfo.GetDelCount());
        SegmentInfos segmentInfos = new SegmentInfos(Version.LATEST.major);
        // 5kB
        double avgDocSizeMB = 5. / 1024;
        for (int numDocs = 0; numDocs < totalDocs;)
        {
            int flushDocCount;
            if (Usually())
            {
                // reasonable value
                flushDocCount = TestUtil.NextInt(Random(), maxDocsPerFlush / 2, maxDocsPerFlush);
            }
            else
            {
                // crazy value
                flushDocCount = TestUtil.NextInt(Random(), 1, maxDocsPerFlush);
            }

            // how many of these documents are actually updates
            int delCount = (int)((flushDocCount * 0.9 * numDocs / totalDocs));
            numDocs += flushDocCount - delCount;
            segmentInfos = ApplyDeletes(segmentInfos, delCount);
            double flushSize = flushDocCount * avgDocSizeMB;
            stats.flushBytesWritten += flushSize * 1024 * 1024;
            segmentInfos.Add(MakeSegmentCommitInfo("_" + segNameGenerator.GetAndIncrement(), flushDocCount, 0, flushSize, IndexWriter.SOURCE_FLUSH));
            Org.Apache.Lucene.Index.MergePolicy.MergeSpecification merges = mergePolicy.FindFullFlushMerges(MergeTrigger.SEGMENT_FLUSH, segmentInfos, mergeContext);
            if (merges == null)
            {
                merges = mergePolicy.FindMerges(MergeTrigger.SEGMENT_FLUSH, segmentInfos, mergeContext);
            }

            while (merges != null)
            {
                AssertMerge(mergePolicy, merges);
                foreach (Org.Apache.Lucene.Index.MergePolicy.OneMerge oneMerge in merges.merges)
                {
                    segmentInfos = ApplyMerge(segmentInfos, oneMerge, "_" + segNameGenerator.GetAndIncrement(), stats);
                }

                merges = mergePolicy.FindMerges(MergeTrigger.MERGE_FINISHED, segmentInfos, mergeContext);
            }

            AssertSegmentInfos(mergePolicy, segmentInfos);
        }

        if (VERBOSE)
        {
            System.@out.Println("Write amplification for update: " + (double)((stats.flushBytesWritten + stats.mergeBytesWritten)) / stats.flushBytesWritten);
            int totalDelCount = segmentInfos.AsList().Stream().MapToInt(SegmentCommitInfo.GetDelCount()).Sum();
            int totalMaxDoc = segmentInfos.AsList().Stream().Map(((s) => s.info)).MapToInt(Org.Apache.Lucene.Index.SegmentInfo.MaxDoc()).Sum();
            System.@out.Println("Final live ratio: " + (1 - (double)(totalDelCount) / totalMaxDoc));
        }
    }

    /// <summary>
    /// Statistics about bytes written to storage.
    /// </summary>
    public class IOStats
    {
        /// <summary>
        /// Bytes written through flushes.
        /// </summary>
        internal long flushBytesWritten;
        /// <summary>
        /// Bytes written through merges.
        /// </summary>
        internal long mergeBytesWritten;
    }

    public virtual void TestNoPathologicalMerges()
    {
        MergePolicy mergePolicy = MergePolicy();
        IOStats stats = new IOStats();
        AtomicInt64 segNameGenerator = new AtomicInt64();
        MergeContext mergeContext = new MockMergeContext(SegmentCommitInfo.GetDelCount());
        SegmentInfos segmentInfos = new SegmentInfos(Version.LATEST.major);
        // Both the docs per flush and doc size are small because these are the typical cases that used
        // to trigger pathological O(n^2) merging due to floor segment sizes
        double avgDocSizeMB = 10. / 1024 / 1024;
        int maxDocsPerFlush = 3;
        int totalDocs = 10000;
        int numFlushes = 0;
        for (int numDocs = 0; numDocs < totalDocs;)
        {
            int flushDocCount = TestUtil.NextInt(Random(), 1, maxDocsPerFlush);
            numDocs += flushDocCount;
            double flushSizeMB = flushDocCount * avgDocSizeMB;
            stats.flushBytesWritten += flushSizeMB * 1024 * 1024;
            segmentInfos.Add(MakeSegmentCommitInfo("_" + segNameGenerator.GetAndIncrement(), flushDocCount, 0, flushSizeMB, IndexWriter.SOURCE_FLUSH));
            ++numFlushes;
            Org.Apache.Lucene.Index.MergePolicy.MergeSpecification merges = mergePolicy.FindMerges(MergeTrigger.SEGMENT_FLUSH, segmentInfos, mergeContext);
            while (merges != null)
            {
                AssertTrue(merges.merges.Count > 0);
                AssertMerge(mergePolicy, merges);
                foreach (Org.Apache.Lucene.Index.MergePolicy.OneMerge oneMerge in merges.merges)
                {
                    segmentInfos = ApplyMerge(segmentInfos, oneMerge, "_" + segNameGenerator.GetAndIncrement(), stats);
                }

                merges = mergePolicy.FindMerges(MergeTrigger.MERGE_FINISHED, segmentInfos, mergeContext);
            }

            AssertSegmentInfos(mergePolicy, segmentInfos);
        }

        double writeAmplification = (double)((stats.flushBytesWritten + stats.mergeBytesWritten)) / stats.flushBytesWritten;
        // Assuming a merge factor of 2, which is the value that triggers the most write amplification,
        // the total write amplification would be ~ log(numFlushes)/log(2). We allow merge policies to
        // have a write amplification up to log(numFlushes)/log(1.5). Greater values would indicate a
        // problem with the merge policy.
        double maxAllowedWriteAmplification = Math.Log(numFlushes) / Math.Log(1.5);
        AssertTrue(writeAmplification < maxAllowedWriteAmplification);
    }
}
