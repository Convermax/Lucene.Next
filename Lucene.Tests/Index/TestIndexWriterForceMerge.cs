using System.Text;
using Lucene.Analysis;
using Lucene.Codecs;
using Lucene.Codecs.PerField;
using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestIndexWriterForceMerge : LuceneTestCase
{
    public virtual void TestPartialMerge()
    {
        Directory dir = NewDirectory();
        Document doc = new Document();
        doc.Add(NewStringField("content", "aaa", Field.Store.No));
        int incrMin = TestNightly ? 15 : 40;
        for (int numDocs = 10; numDocs < 500; numDocs += TestUtil.NextInt(Random(), incrMin, 5 * incrMin))
        {
            LogDocMergePolicy ldmp = new LogDocMergePolicy();
            ldmp.MinMergeDocs = 1;
            ldmp.MergeFactor = 5;
            IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
            iwc.OpenMode = OpenMode.Create;
            iwc.MaxBufferedDocs = 2;
            iwc.MergePolicy = ldmp;
            IndexWriter writer = new IndexWriter(dir, iwc);
            for (int j = 0; j < numDocs; j++)
                writer.AddDocument(doc);
            writer.Dispose();
            SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
            int segCount = sis.Count();
            ldmp = new LogDocMergePolicy();
            ldmp.MergeFactor = 5;
            IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
            iwc1.MergePolicy = ldmp;
            writer = new IndexWriter(dir, iwc1);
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
        Directory dir = NewDirectory();
        Document doc = new Document();
        doc.Add(NewStringField("content", "aaa", Field.Store.No));
        LogDocMergePolicy ldmp = new LogDocMergePolicy();
        ldmp.MinMergeDocs = 1;
        ldmp.MergeFactor = 4;
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 2;
        iwc.MergePolicy = ldmp;
        iwc.MergeScheduler = new ConcurrentMergeScheduler();
        IndexWriter writer = new IndexWriter(dir, iwc);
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
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MaxBufferedDocs = 10;
        iwc.MergePolicy = NewLogMergePolicy();
        IndexWriter writer = new IndexWriter(dir, iwc);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: config1=" + writer.Config);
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
            startDiskUsage += dir.GetFileLength(f);
            if (Verbose)
            {
                JavaSystem.Out.Println(f + ": " + dir.GetFileLength(f));
            }
        }

        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: start disk usage = " + startDiskUsage);
        }

        string startListing = ListFiles(dir);
        dir.ResetMaxUsedSizeInBytes();
        dir.SetTrackDiskUsage(true);
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.OpenMode = OpenMode.Append;
        iwc1.MergePolicy = NewLogMergePolicy();
        writer = new IndexWriter(dir, iwc1);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: config2=" + writer.Config);
        }

        writer.ForceMerge(1);
        writer.Dispose();
        long finalDiskUsage = 0;
        foreach (string f in dir.ListAll())
        {
            finalDiskUsage += dir.GetFileLength(f);
            if (Verbose)
            {
                JavaSystem.Out.Println(f + ": " + dir.GetFileLength(f));
            }
        }

        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: final disk usage = " + finalDiskUsage);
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
            return new TokenStreamComponents(new MockTokenizer(MockTokenizer.Whitespace, true));
        }
    }

    // print out listing of files and sizes, but recurse into CFS to debug nested files there.
    private string ListFiles(Directory dir)
    {
        SegmentInfos infos = SegmentInfos.ReadLatestCommit(dir);
        StringBuilder sb = new StringBuilder();
        sb.Append(JavaSystem.LineSeparator);
        foreach (SegmentCommitInfo info in infos)
        {
            foreach (string file in info.GetFiles())
            {
                sb.Append(String.Format(Locale.Root, "{0,-20}{1}\n", file, dir.GetFileLength(file)));
            }

            if (info.Info.UseCompoundFile)
            {
                using (Directory cfs = info.Info.Codec.CompoundFormat.GetCompoundReader(dir, info.Info))
                {
                    foreach (string file in cfs.ListAll())
                    {
                        sb.Append(String.Format(Locale.Root, " |- (inside compound file) {0,-20}{1}\n", file, cfs.GetFileLength(file)));
                    }
                }
            }
        }

        sb.Append(JavaSystem.LineSeparator);
        return sb.ToString();
    }

    // Test calling forceMerge(1, false) whereby forceMerge is kicked
    // off but we don't wait for it to finish (but
    // writer.close()) does wait
    public virtual void TestBackgroundForceMerge()
    {
        Directory dir = NewDirectory();
        for (int pass = 0; pass < 2; pass++)
        {
            IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
            iwc.OpenMode = OpenMode.Create;
            iwc.MaxBufferedDocs = 2;
            iwc.MergePolicy = NewLogMergePolicy(51);
            IndexWriter writer = new IndexWriter(dir, iwc);
            Document doc = new Document();
            doc.Add(NewStringField("field", "aaa", Field.Store.No));
            for (int i = 0; i < 100; i++)
            {
                writer.AddDocument(doc);
            }

            writer.ForceMerge(1, false);
            if (0 == pass)
            {
                writer.Dispose();
                DirectoryReader reader = DirectoryReader.Open(dir);
                AssertEquals(1, reader.Leaves.Count);
                reader.Dispose();
            }
            else
            {
                // Get another segment to flush so we can verify it is
                // NOT included in the merging
                writer.AddDocument(doc);
                writer.AddDocument(doc);
                writer.Dispose();
                DirectoryReader reader = DirectoryReader.Open(dir);
                AssertTrue(reader.Leaves.Count > 1);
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
        IndexWriterConfig config = new IndexWriterConfig();
        ConcurrentMergeScheduler mergeScheduler = new AnonymousConcurrentMergeScheduler();
        mergeScheduler.SetMaxMergesAndThreads(4, 4);
        config.MergeScheduler = mergeScheduler;
        Codec codec = TestUtil.GetDefaultCodec();
        CyclicBarrier barrier = new CyclicBarrier(2);
        config.Codec = new AnonymousFilterCodec(codec.Name, codec, barrier);
        using (Directory directory = NewDirectory())
        using (IndexWriter writer = new IndexWriter(directory, config))
        {
            int numDocs = 50 + Random().NextInt(100);
            int numFields = 5 + Random().NextInt(5);
            for (int d = 0; d < numDocs; d++)
            {
                Document doc = new Document();
                for (int f = 0; f < numFields * 2; f++)
                {
                    string field = "f" + f;
                    string value = "v-" + Random().NextInt(100);
                    if (f % 2 == 0)
                    {
                        doc.Add(new StringField(field, value, Field.Store.No));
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
            using (DirectoryReader reader = DirectoryReader.Open(writer))
            {
                AssertEquals(numDocs, reader.NumDocs);
            }
        }
    }

    private sealed class AnonymousConcurrentMergeScheduler : ConcurrentMergeScheduler
    {
        public override TaskScheduler GetIntraMergeTaskScheduler(MergePolicy.OneMerge merge)
        {
            // always enable parallel merges
            return intraMergeScheduler;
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

        public override PostingsFormat PostingsFormat => new AnonymousPerFieldPostingsFormat(barrier);

        public override DocValuesFormat DocValuesFormat => new AnonymousPerFieldDocValuesFormat(barrier);
    }

    internal class BlockingOnMergePostingsFormat : PostingsFormat
    {
        private readonly PostingsFormat postingsFormat;
        private readonly CyclicBarrier barrier;
        internal BlockingOnMergePostingsFormat(PostingsFormat postingsFormat, CyclicBarrier barrier) : base(postingsFormat.Name)
        {
            this.postingsFormat = postingsFormat;
            this.barrier = barrier;
        }

        public override FieldsConsumer GetFieldsConsumer(SegmentWriteState state)
        {
            var @in = postingsFormat.GetFieldsConsumer(state);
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
                    this.pclass.barrier.Await(1, TimeUnit.Seconds);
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
            private readonly FieldsConsumer @in;
            public AnonymousFieldsConsumer(BlockingOnMergePostingsFormat pclass, FieldsConsumer @in)
            {
                this.pclass = pclass;
                this.@in = @in;
            }
        }

        public override FieldsProducer GetFieldsProducer(SegmentReadState state)
        {
            return postingsFormat.GetFieldsProducer(state);
        }
    }

    internal class BlockingOnMergeDocValuesFormat : DocValuesFormat
    {
        private readonly DocValuesFormat docValuesFormat;
        private readonly CyclicBarrier barrier;
        internal BlockingOnMergeDocValuesFormat(DocValuesFormat docValuesFormat, CyclicBarrier barrier) : base(docValuesFormat.Name)
        {
            this.docValuesFormat = docValuesFormat;
            this.barrier = barrier;
        }

        public override DocValuesConsumer GetFieldsConsumer(SegmentWriteState state)
        {
            DocValuesConsumer @in = docValuesFormat.GetFieldsConsumer(state);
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
                    this.pclass.barrier.Await(1, TimeUnit.Seconds);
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

        public override DocValuesProducer GetFieldsProducer(SegmentReadState state)
        {
            return docValuesFormat.GetFieldsProducer(state);
        }
    }
}
