using Lucene.Analysis;
using Lucene.Codecs;
using Lucene.Codecs.Perfield;
using Lucene.Document;
using static Lucene.Index.IndexWriterConfig;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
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

namespace Lucene.Index;
public class TestIndexWriterForceMerge : LuceneTestCase
{
    public virtual void TestPartialMerge()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewStringField("content", "aaa", Field.Store.NO));
        int incrMin = TEST_NIGHTLY ? 15 : 40;
        for (int numDocs = 10; numDocs < 500; numDocs += TestUtil.NextInt(Random(), incrMin, 5 * incrMin))
        {
            LogDocMergePolicy ldmp = new LogDocMergePolicy();
            ldmp.SetMinMergeDocs(1);
            ldmp.SetMergeFactor(5);
            Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetMaxBufferedDocs(2).SetMergePolicy(ldmp));
            for (int j = 0; j < numDocs; j++)
                writer.AddDocument(doc);
            writer.Dispose();
            SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
            int segCount = sis.Count();
            ldmp = new LogDocMergePolicy();
            ldmp.SetMergeFactor(5);
            writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(ldmp));
            writer.ForceMerge(3);
            writer.Dispose();
            sis = SegmentInfos.ReadLatestCommit(dir);
            int optSegCount = sis.Count();
            if (segCount < 3)
                AssertEquals(segCount, optSegCount);
            else
                AssertEquals(3, optSegCount);
        }

        dir.Dispose();
    }

    public virtual void TestMaxNumSegments2()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewStringField("content", "aaa", Field.Store.NO));
        LogDocMergePolicy ldmp = new LogDocMergePolicy();
        ldmp.SetMinMergeDocs(1);
        ldmp.SetMergeFactor(4);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetMergePolicy(ldmp).SetMergeScheduler(new ConcurrentMergeScheduler()));
        for (int iter = 0; iter < 10; iter++)
        {
            for (int i = 0; i < 19; i++)
                writer.AddDocument(doc);
            writer.Commit();
            writer.WaitForMerges();
            writer.Commit();
            SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
            int segCount = sis.Count();
            writer.ForceMerge(7);
            writer.Commit();
            writer.WaitForMerges();
            sis = SegmentInfos.ReadLatestCommit(dir);
            int optSegCount = sis.Count();
            if (segCount < 7)
                AssertEquals(segCount, optSegCount);
            else
                AssertEquals("seg: " + segCount, 7, optSegCount);
        }

        writer.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Make sure forceMerge doesn't use any more than 1X starting index size as its temporary free
    /// space required.
    /// </summary>
    public virtual void TestForceMergeTempSpaceUsage()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        // don't use MockAnalyzer, variable length payloads can cause merge to make things bigger,
        // since things are optimized for fixed length case. this is a problem for MemoryPF's encoding.
        // (it might have other problems too)
        Analyzer analyzer = new AnonymousAnalyzer();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(10).SetMergePolicy(NewLogMergePolicy()));
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: config1=" + writer.GetConfig());
        }

        for (int j = 0; j < 500; j++)
        {
            TestIndexWriter.AddDocWithIndex(writer, j);
        }

        // force one extra segment w/ different doc store so
        // we see the doc stores get merged
        writer.Commit();
        TestIndexWriter.AddDocWithIndex(writer, 500);
        writer.Dispose();
        long startDiskUsage = 0;
        foreach (string f in dir.ListAll())
        {
            startDiskUsage += dir.FileLength(f);
            if (VERBOSE)
            {
                DummySystem.@out.Println(f + ": " + dir.FileLength(f));
            }
        }

        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: start disk usage = " + startDiskUsage);
        }

        string startListing = ListFiles(dir);
        dir.ResetMaxUsedSizeInBytes();
        dir.SetTrackDiskUsage(true);
        writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND).SetMergePolicy(NewLogMergePolicy()));
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: config2=" + writer.GetConfig());
        }

        writer.ForceMerge(1);
        writer.Dispose();
        long finalDiskUsage = 0;
        foreach (string f in dir.ListAll())
        {
            finalDiskUsage += dir.FileLength(f);
            if (VERBOSE)
            {
                DummySystem.@out.Println(f + ": " + dir.FileLength(f));
            }
        }

        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: final disk usage = " + finalDiskUsage);
        }

        // The result of the merged index is often smaller, but sometimes it could
        // be bigger (compression slightly changes, Codec changes etc.). Therefore
        // we compare the temp space used to the max of the initial and final index
        // size
        long maxStartFinalDiskUsage = Math.Max(startDiskUsage, finalDiskUsage);
        long maxDiskUsage = dir.GetMaxUsedSizeInBytes();
        AssertTrue("forceMerge used too much temporary space: starting usage was " + startDiskUsage + " bytes; final usage was " + finalDiskUsage + " bytes; max temp usage was " + maxDiskUsage + " but should have been at most " + (4 * maxStartFinalDiskUsage) + " (= 4X starting usage), BEFORE=" + startListing + "AFTER=" + ListFiles(dir), maxDiskUsage <= 4 * maxStartFinalDiskUsage);
        dir.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new MockTokenizer(MockTokenizer.WHITESPACE, true));
        }
    }

    // print out listing of files and sizes, but recurse into CFS to debug nested files there.
    private string ListFiles(Lucene.Store.Directory dir)
    {
        SegmentInfos infos = SegmentInfos.ReadLatestCommit(dir);
        StringBuilder sb = new StringBuilder();
        sb.Append(DummySystem.LineSeparator());
        foreach (SegmentCommitInfo info in infos)
        {
            foreach (string file in info.Files())
            {
                sb.Append(String.Format(Locale.ROOT, "{0,-20}{1}\n", file, dir.FileLength(file)));
            }

            if (info.info.GetUseCompoundFile())
            {
                using (Lucene.Store.Directory cfs = info.info.GetCodec().CompoundFormat().GetCompoundReader(dir, info.info))
                {
                    foreach (string file in cfs.ListAll())
                    {
                        sb.Append(String.Format(Locale.ROOT, " |- (inside compound file) {0,-20}{1}\n", file, cfs.FileLength(file)));
                    }
                }
            }
        }

        sb.Append(DummySystem.LineSeparator());
        return sb.ToString();
    }

    // Test calling forceMerge(1, false) whereby forceMerge is kicked
    // off but we don't wait for it to finish (but
    // writer.close()) does wait
    public virtual void TestBackgroundForceMerge()
    {
        Lucene.Store.Directory dir = NewDirectory();
        for (int pass = 0; pass < 2; pass++)
        {
            Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy(51)));
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewStringField("field", "aaa", Field.Store.NO));
            for (int i = 0; i < 100; i++)
            {
                writer.AddDocument(doc);
            }

            writer.ForceMerge(1, false);
            if (0 == pass)
            {
                writer.Dispose();
                Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
                AssertEquals(1, reader.Leaves().Count);
                reader.Dispose();
            }
            else
            {
                // Get another segment to flush so we can verify it is
                // NOT included in the merging
                writer.AddDocument(doc);
                writer.AddDocument(doc);
                writer.Dispose();
                Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
                AssertTrue(reader.Leaves().Count > 1);
                reader.Dispose();
                SegmentInfos infos = SegmentInfos.ReadLatestCommit(dir);
                AssertEquals(2, infos.Count());
            }
        }

        dir.Dispose();
    }

    [AwaitsFix(bugUrl: "https://github.com/apache/lucene/issues/13478")]
    public virtual void TestMergePerField()
    {
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig();
        ConcurrentMergeScheduler mergeScheduler = new AnonymousConcurrentMergeScheduler();
        mergeScheduler.SetMaxMergesAndThreads(4, 4);
        config.SetMergeScheduler(mergeScheduler);
        Codec codec = TestUtil.GetDefaultCodec();
        CyclicBarrier barrier = new CyclicBarrier(2);
        config.SetCodec(new AnonymousFilterCodec(codec.GetName(), codec, barrier));
        using (Lucene.Store.Directory directory = NewDirectory())
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, config))
        {
            int numDocs = 50 + Random().NextInt(100);
            int numFields = 5 + Random().NextInt(5);
            for (int d = 0; d < numDocs; d++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                for (int f = 0; f < numFields * 2; f++)
                {
                    string field = "f" + f;
                    string value = "v-" + Random().NextInt(100);
                    if (f % 2 == 0)
                    {
                        doc.Add(new StringField(field, value, Field.Store.NO));
                    }
                    else
                    {
                        doc.Add(new BinaryDocValuesField(field, new BytesRef(value)));
                    }

                    doc.Add(new LongPoint("p" + f, Random().NextInt(10000)));
                }

                writer.AddDocument(doc);
                if (Random().NextInt(100) < 10)
                {
                    writer.Flush();
                }
            }

            writer.ForceMerge(1);
            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
            {
                AssertEquals(numDocs, reader.NumDocs());
            }
        }
    }

    private sealed class AnonymousConcurrentMergeScheduler : ConcurrentMergeScheduler
    {
        public override Executor GetIntraMergeExecutor(MergePolicy.OneMerge merge)
        {
            // always enable parallel merges
            return intraMergeExecutor;
        }
    }

    private sealed class AnonymousPerFieldPostingsFormat : PerFieldPostingsFormat
    {
        private CyclicBarrier barrier;

        public AnonymousPerFieldPostingsFormat(CyclicBarrier barrier)
        {
            this.barrier = barrier;
        }

        public override PostingsFormat GetPostingsFormatForField(string field)
        {
            return new BlockingOnMergePostingsFormat(TestUtil.GetDefaultPostingsFormat(), barrier);
        }
    }

    private sealed class AnonymousPerFieldDocValuesFormat : PerFieldDocValuesFormat
    {
        private CyclicBarrier barrier;

        public AnonymousPerFieldDocValuesFormat(CyclicBarrier barrier)
        {
            this.barrier = barrier;
        }

        public override DocValuesFormat GetDocValuesFormatForField(string field)
        {
            return new BlockingOnMergeDocValuesFormat(TestUtil.GetDefaultDocValuesFormat(), barrier);
        }
    }

    private sealed class AnonymousFilterCodec : FilterCodec
    {
        private readonly CyclicBarrier barrier;

        public AnonymousFilterCodec(string name, Codec @delegate, CyclicBarrier barrier) : base(name, @delegate)
        {
            this.barrier = barrier;
        }

        public override PostingsFormat PostingsFormat()
        {
            return new AnonymousPerFieldPostingsFormat(barrier);
        }

        public override DocValuesFormat DocValuesFormat()
        {
            return new AnonymousPerFieldDocValuesFormat(barrier);
        }
    }

    internal class BlockingOnMergePostingsFormat : PostingsFormat
    {
        private readonly PostingsFormat postingsFormat;
        private readonly CyclicBarrier barrier;
        internal BlockingOnMergePostingsFormat(PostingsFormat postingsFormat, CyclicBarrier barrier) : base(postingsFormat.GetName())
        {
            this.postingsFormat = postingsFormat;
            this.barrier = barrier;
        }

        public override FieldsConsumer FieldsConsumer(SegmentWriteState state)
        {
            var @in = postingsFormat.FieldsConsumer(state);
            return new AnonymousFieldsConsumer(this, @in);
        }

        private sealed class AnonymousFieldsConsumer : FieldsConsumer
        {
            public override void Write(Fields fields, NormsProducer norms)
            {
                @in.Write(fields, norms);
            }

            public override void Merge(MergeState mergeState, NormsProducer norms)
            {
                try
                {
                    this.pclass.barrier.Await(1, TimeUnit.SECONDS);
                }
                catch (Exception e)
                {
                    throw new InvalidOperationException("broken barrier", e);
                }

                @in.Merge(mergeState, norms);
            }

            public override void Dispose()
            {
                @in.Dispose();
            }

            private readonly BlockingOnMergePostingsFormat pclass;
            private readonly Codecs.FieldsConsumer @in;
            public AnonymousFieldsConsumer(BlockingOnMergePostingsFormat pclass, Codecs.FieldsConsumer @in)
            {
                this.pclass = pclass;
                this.@in = @in;
            }
        }

        public override FieldsProducer FieldsProducer(SegmentReadState state)
        {
            return postingsFormat.FieldsProducer(state);
        }
    }

    internal class BlockingOnMergeDocValuesFormat : DocValuesFormat
    {
        private readonly DocValuesFormat docValuesFormat;
        private readonly CyclicBarrier barrier;
        internal BlockingOnMergeDocValuesFormat(DocValuesFormat docValuesFormat, CyclicBarrier barrier) : base(docValuesFormat.GetName())
        {
            this.docValuesFormat = docValuesFormat;
            this.barrier = barrier;
        }

        public override DocValuesConsumer FieldsConsumer(SegmentWriteState state)
        {
            DocValuesConsumer @in = docValuesFormat.FieldsConsumer(state);
            return new AnonymousDocValuesConsumer(this, @in);
        }

        private sealed class AnonymousDocValuesConsumer : DocValuesConsumer
        {
            public override void AddNumericField(FieldInfo field, DocValuesProducer valuesProducer)
            {
                @in.AddNumericField(field, valuesProducer);
            }

            public override void AddBinaryField(FieldInfo field, DocValuesProducer valuesProducer)
            {
                @in.AddBinaryField(field, valuesProducer);
            }

            public override void AddSortedField(FieldInfo field, DocValuesProducer valuesProducer)
            {
                @in.AddSortedField(field, valuesProducer);
            }

            public override void AddSortedNumericField(FieldInfo field, DocValuesProducer valuesProducer)
            {
                @in.AddSortedNumericField(field, valuesProducer);
            }

            public override void AddSortedSetField(FieldInfo field, DocValuesProducer valuesProducer)
            {
                @in.AddSortedSetField(field, valuesProducer);
            }

            public override void Merge(MergeState mergeState)
            {
                try
                {
                    this.pclass.barrier.Await(1, TimeUnit.SECONDS);
                }
                catch (Exception e)
                {
                    throw new InvalidOperationException("broken barrier", e);
                }

                @in.Merge(mergeState);
            }

            public override void Dispose()
            {
                @in.Dispose();
            }

            private readonly BlockingOnMergeDocValuesFormat pclass;
            private readonly DocValuesConsumer @in;
            public AnonymousDocValuesConsumer(BlockingOnMergeDocValuesFormat pclass, DocValuesConsumer @in)
            {
                this.pclass = pclass;
                this.@in = @in;
            }
        }

        public override DocValuesProducer FieldsProducer(SegmentReadState state)
        {
            return docValuesFormat.FieldsProducer(state);
        }
    }
}
