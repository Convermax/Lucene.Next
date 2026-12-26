using Lucene.Documents;
using Lucene.Search;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestSegmentToThreadMapping : LuceneTestCase
{
    private static LeafReader DummyIndexReader(int maxDoc)
    {
        return new AnonymousLeafReader(maxDoc);
    }

    private sealed class AnonymousStoredFields : StoredFields
    {
        public override void VisitDocument(int doc, StoredFieldVisitor visitor)
        {
        }
    }

    private sealed class AnonymousLeafReader : LeafReader
    {
        public override int MaxDoc => maxDoc;

        public override int NumDocs => maxDoc;

        public override FieldInfos FieldInfos => FieldInfos.Empty;

        public override IBits LiveDocs => null;

        public override Terms GetTerms(string field)
        {
            return null;
        }

        public override TermVectors GetTermVectors()
        {
            return Index.TermVectors.Empty;
        }

        public override NumericDocValues GetNumericDocValues(string field)
        {
            return null;
        }

        public override BinaryDocValues GetBinaryDocValues(string field)
        {
            return null;
        }

        public override SortedDocValues GetSortedDocValues(string field)
        {
            return null;
        }

        public override SortedNumericDocValues GetSortedNumericDocValues(string field)
        {
            return null;
        }

        public override SortedSetDocValues GetSortedSetDocValues(string field)
        {
            return null;
        }

        public override NumericDocValues GetNormValues(string field)
        {
            return null;
        }

        public override DocValuesSkipper GetDocValuesSkipper(string field)
        {
            return null;
        }

        public override PointValues GetPointValues(string field)
        {
            return null;
        }

        public override FloatVectorValues GetFloatVectorValues(string field)
        {
            return null;
        }

        public override Float16VectorValues GetFloat16VectorValues(string field)
        {
            return null;
        }

        public override ByteVectorValues GetByteVectorValues(string field)
        {
            return null;
        }

        public override void SearchNearestVectors(string field, float[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
        {
        }

        public override void SearchNearestVectors(string field, short[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
        {
        }

        public override void SearchNearestVectors(string field, byte[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
        {
        }

        protected internal override void DoClose()
        {
        }

        public override StoredFields GetStoredFields()
        {
            return new AnonymousStoredFields();
        }

        public override void CheckIntegrity()
        {
        }

        public override LeafMetaData MetaData => new LeafMetaData(Version.Latest.Major, Version.Latest, null, false);

        public override ICacheHelper CoreCacheHelper => null;

        public override ICacheHelper ReaderCacheHelper => null;

        private readonly int maxDoc;
        public AnonymousLeafReader(int maxDoc)
        {
            this.maxDoc = maxDoc;
        }
    }

    private static IList<LeafReaderContext> CreateLeafReaderContexts(params int[] maxDocs)
    {
        IList<LeafReaderContext> leafReaderContexts = new List<LeafReaderContext>();
        foreach (int maxDoc in maxDocs)
        {
            leafReaderContexts.Add(new LeafReaderContext(DummyIndexReader(maxDoc)));
        }

        Collections.Shuffle(leafReaderContexts, Random());
        return leafReaderContexts;
    }

    public virtual void TestSingleSlice()
    {
        IList<LeafReaderContext> leafReaderContexts = CreateLeafReaderContexts(50000, 30000, 30000, 30000);
        IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.GetSlices(leafReaderContexts, 250000, RandomizedTest.RandomIntBetween(4, 10), false);
        AssertEquals(1, resultSlices.Length);
        AssertEquals(4, resultSlices[0].Partitions.Length);
    }

    public virtual void TestSingleSliceWithPartitions()
    {
        IList<LeafReaderContext> leafReaderContexts = CreateLeafReaderContexts(50000, 30000, 30000, 30000);
        IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.GetSlices(leafReaderContexts, 250000, RandomizedTest.RandomIntBetween(4, 10), true);
        AssertEquals(1, resultSlices.Length);
        AssertEquals(4, resultSlices[0].Partitions.Length);
    }

    public virtual void TestMaxSegmentsPerSlice()
    {
        IList<LeafReaderContext> leafReaderContexts = CreateLeafReaderContexts(50000, 30000, 30000, 30000);
        {
            IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.GetSlices(leafReaderContexts, 250000, 3, false);
            AssertEquals(2, resultSlices.Length);
            AssertEquals(3, resultSlices[0].Partitions.Length);
            AssertEquals(110000, resultSlices[0].MaxDocs);
            AssertEquals(1, resultSlices[1].Partitions.Length);
            AssertEquals(30000, resultSlices[1].MaxDocs);
        }

        {
            IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.GetSlices(leafReaderContexts, 250000, 2, false);
            AssertEquals(2, resultSlices.Length);
            AssertEquals(2, resultSlices[0].Partitions.Length);
            AssertEquals(80000, resultSlices[0].MaxDocs);
            AssertEquals(2, resultSlices[1].Partitions.Length);
            AssertEquals(60000, resultSlices[1].MaxDocs);
        }

        {
            IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.GetSlices(leafReaderContexts, 250000, 1, false);
            AssertEquals(4, resultSlices.Length);
            AssertEquals(1, resultSlices[0].Partitions.Length);
            AssertEquals(50000, resultSlices[0].MaxDocs);
            AssertEquals(1, resultSlices[1].Partitions.Length);
            AssertEquals(30000, resultSlices[1].MaxDocs);
            AssertEquals(1, resultSlices[2].Partitions.Length);
            AssertEquals(30000, resultSlices[2].MaxDocs);
            AssertEquals(1, resultSlices[3].Partitions.Length);
            AssertEquals(30000, resultSlices[3].MaxDocs);
        }
    }

    public virtual void TestMaxSegmentsPerSliceWithPartitions()
    {
        IList<LeafReaderContext> leafReaderContexts = CreateLeafReaderContexts(50000, 30000, 30000, 30000);
        {
            IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.GetSlices(leafReaderContexts, 250000, 3, true);
            AssertEquals(2, resultSlices.Length);
            AssertEquals(3, resultSlices[0].Partitions.Length);
            AssertEquals(110000, resultSlices[0].MaxDocs);
            AssertEquals(1, resultSlices[1].Partitions.Length);
            AssertEquals(30000, resultSlices[1].MaxDocs);
        }

        {
            IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.GetSlices(leafReaderContexts, 250000, 2, true);
            AssertEquals(2, resultSlices.Length);
            AssertEquals(2, resultSlices[0].Partitions.Length);
            AssertEquals(80000, resultSlices[0].MaxDocs);
            AssertEquals(2, resultSlices[1].Partitions.Length);
            AssertEquals(60000, resultSlices[1].MaxDocs);
        }

        {
            IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.GetSlices(leafReaderContexts, 250000, 1, true);
            AssertEquals(4, resultSlices.Length);
            AssertEquals(1, resultSlices[0].Partitions.Length);
            AssertEquals(50000, resultSlices[0].MaxDocs);
            AssertEquals(1, resultSlices[1].Partitions.Length);
            AssertEquals(30000, resultSlices[1].MaxDocs);
            AssertEquals(1, resultSlices[2].Partitions.Length);
            AssertEquals(30000, resultSlices[2].MaxDocs);
            AssertEquals(1, resultSlices[3].Partitions.Length);
            AssertEquals(30000, resultSlices[3].MaxDocs);
        }
    }

    public virtual void TestSmallSegments()
    {
        IList<LeafReaderContext> leafReaderContexts = CreateLeafReaderContexts(10000, 10000, 10000, 10000, 10000, 10000, 130000, 130000);
        {
            IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.GetSlices(leafReaderContexts, 250000, 5, false);
            AssertEquals(3, resultSlices.Length);
            AssertEquals(2, resultSlices[0].Partitions.Length);
            AssertEquals(260000, resultSlices[0].MaxDocs);
            AssertEquals(5, resultSlices[1].Partitions.Length);
            AssertEquals(50000, resultSlices[1].MaxDocs);
            AssertEquals(1, resultSlices[2].Partitions.Length);
            AssertEquals(10000, resultSlices[2].MaxDocs);
        }

        {
            IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.GetSlices(leafReaderContexts, 130000, 5, false);
            AssertEquals(3, resultSlices.Length);
            // this is odd, because we allow two segments in the same slice with both size ==
            // maxDocsPerSlice
            AssertEquals(2, resultSlices[0].Partitions.Length);
            AssertEquals(260000, resultSlices[0].MaxDocs);
            AssertEquals(5, resultSlices[1].Partitions.Length);
            AssertEquals(50000, resultSlices[1].MaxDocs);
            AssertEquals(1, resultSlices[2].Partitions.Length);
            AssertEquals(10000, resultSlices[2].MaxDocs);
        }
    }

    public virtual void TestSmallSegmentsWithPartitions()
    {
        IList<LeafReaderContext> leafReaderContexts = CreateLeafReaderContexts(10000, 10000, 10000, 10000, 10000, 10000, 130000, 130000);
        {
            IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.GetSlices(leafReaderContexts, 250000, 5, true);
            AssertEquals(3, resultSlices.Length);
            AssertEquals(2, resultSlices[0].Partitions.Length);
            AssertEquals(260000, resultSlices[0].MaxDocs);
            AssertEquals(5, resultSlices[1].Partitions.Length);
            AssertEquals(50000, resultSlices[1].MaxDocs);
            AssertEquals(1, resultSlices[2].Partitions.Length);
            AssertEquals(10000, resultSlices[2].MaxDocs);
        }

        {
            IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.GetSlices(leafReaderContexts, 130000, 5, true);
            AssertEquals(3, resultSlices.Length);
            // this is odd, because we allow two segments in the same slice with both size ==
            // maxDocsPerSlice
            AssertEquals(2, resultSlices[0].Partitions.Length);
            AssertEquals(260000, resultSlices[0].MaxDocs);
            AssertEquals(5, resultSlices[1].Partitions.Length);
            AssertEquals(50000, resultSlices[1].MaxDocs);
            AssertEquals(1, resultSlices[2].Partitions.Length);
            AssertEquals(10000, resultSlices[2].MaxDocs);
        }
    }

    public virtual void TestLargeSlices()
    {
        IList<LeafReaderContext> leafReaderContexts = CreateLeafReaderContexts(290900, 170000, 170000, 170000);
        IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.GetSlices(leafReaderContexts, 250000, 5, false);
        AssertEquals(3, resultSlices.Length);
        AssertEquals(1, resultSlices[0].Partitions.Length);
        AssertEquals(2, resultSlices[1].Partitions.Length);
        AssertEquals(1, resultSlices[2].Partitions.Length);
    }

    public virtual void TestLargeSlicesWithPartitions()
    {
        IList<LeafReaderContext> leafReaderContexts = CreateLeafReaderContexts(290900, 170000, 170000, 170000);
        IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.GetSlices(leafReaderContexts, 250000, RandomizedTest.RandomIntBetween(5, 10), true);
        AssertEquals(4, resultSlices.Length);
        AssertEquals(1, resultSlices[0].Partitions.Length);
        AssertEquals(145450, resultSlices[0].MaxDocs);
        AssertEquals(1, resultSlices[1].Partitions.Length);
        AssertEquals(145450, resultSlices[1].MaxDocs);
        AssertEquals(2, resultSlices[2].Partitions.Length);
        AssertEquals(340000, resultSlices[2].MaxDocs);
        AssertEquals(1, resultSlices[3].Partitions.Length);
        AssertEquals(170000, resultSlices[3].MaxDocs);
    }

    public virtual void TestSingleSegmentPartitions()
    {
        IList<LeafReaderContext> leafReaderContexts = CreateLeafReaderContexts(750001);
        IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.GetSlices(leafReaderContexts, 250000, RandomizedTest.RandomIntBetween(1, 10), true);
        AssertEquals(4, resultSlices.Length);
        AssertEquals(1, resultSlices[0].Partitions.Length);
        AssertEquals(187500, resultSlices[0].MaxDocs);
        AssertEquals(1, resultSlices[1].Partitions.Length);
        AssertEquals(187500, resultSlices[1].MaxDocs);
        AssertEquals(1, resultSlices[2].Partitions.Length);
        AssertEquals(187500, resultSlices[2].MaxDocs);
        AssertEquals(1, resultSlices[3].Partitions.Length);
        AssertEquals(187501, resultSlices[3].MaxDocs);
    }

    public virtual void TestExtremeSegmentsPartitioning()
    {
        IList<LeafReaderContext> leafReaderContexts = CreateLeafReaderContexts(2, 5, 10);
        IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.GetSlices(leafReaderContexts, 1, 1, true);
        AssertEquals(12, resultSlices.Length);
        int i = 0;
        foreach (IndexSearcher.LeafSlice leafSlice in resultSlices)
        {
            if (i++ > 4)
            {
                AssertEquals(1, leafSlice.MaxDocs);
            }
            else
            {
                AssertEquals(2, leafSlice.MaxDocs);
            }

            AssertEquals(1, leafSlice.Partitions.Length);
        }
    }

    public virtual void TestIntraSliceDocIDOrder()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        w.AddDocument(new Document());
        w.AddDocument(new Document());
        w.Commit();
        w.AddDocument(new Document());
        w.AddDocument(new Document());
        w.Commit();
        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher s = new IndexSearcher(r, new NoOpTaskScheduler());
        IndexSearcher.LeafSlice[] slices = s.Slices;
        AssertNotNull(slices);
        foreach (IndexSearcher.LeafSlice leafSlice in slices)
        {
            int previousDocBase = leafSlice.Partitions[0].Ctx.DocBase;
            foreach (IndexSearcher.LeafReaderContextPartition leafReaderContextPartition in leafSlice.Partitions)
            {
                AssertTrue(previousDocBase <= leafReaderContextPartition.Ctx.DocBase);
                previousDocBase = leafReaderContextPartition.Ctx.DocBase;
            }
        }

        IOUtils.Dispose(r, dir);
    }

    private sealed class NoOpTaskScheduler : TaskScheduler
    {
        protected override void QueueTask(Task task)
        {
        }

        protected override bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued) => false;

        protected override IEnumerable<Task> GetScheduledTasks() => [];
    }

    public virtual void TestIntraSliceDocIDOrderWithPartitions()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        w.AddDocument(new Document());
        w.AddDocument(new Document());
        w.Commit();
        w.AddDocument(new Document());
        w.AddDocument(new Document());
        w.Commit();
        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher s = new AnonymousIndexSearcher(r, (_) =>
        {
        });
        IndexSearcher.LeafSlice[] slices = s.Slices;
        AssertNotNull(slices);
        foreach (IndexSearcher.LeafSlice leafSlice in slices)
        {
            int previousDocBase = leafSlice.Partitions[0].Ctx.DocBase;
            foreach (IndexSearcher.LeafReaderContextPartition leafReaderContextPartition in leafSlice.Partitions)
            {
                AssertTrue(previousDocBase <= leafReaderContextPartition.Ctx.DocBase);
                previousDocBase = leafReaderContextPartition.Ctx.DocBase;
            }
        }

        IOUtils.Dispose(r, dir);
    }

    private sealed class AnonymousIndexSearcher : IndexSearcher
    {
        public AnonymousIndexSearcher(IndexReader r, Action<object> value) : base(r)
        {
        }

        protected override LeafSlice[] GetSlices(IList<LeafReaderContext> leaves)
        {
            // force partitioning of segment with max docs per slice set to 1: 1 doc per partition.
            return GetSlices(leaves, 1, 1, true);
        }
    }

    public virtual void TestRandom()
    {
        IList<LeafReaderContext> leafReaderContexts = new List<LeafReaderContext>();
        int max = 500000;
        int min = 10000;
        int numSegments = 1 + Random().NextInt(50);
        for (int i = 0; i < numSegments; i++)
        {
            leafReaderContexts.Add(new LeafReaderContext(DummyIndexReader(Random().NextInt((max - min) + 1) + min)));
        }

        IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.GetSlices(leafReaderContexts, 250000, 5, Random().NextBoolean());
        AssertTrue(resultSlices.Length > 0);
    }
}
