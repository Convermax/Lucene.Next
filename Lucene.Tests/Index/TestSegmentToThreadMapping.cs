using Lucene.Document;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Index;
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
public class TestSegmentToThreadMapping : LuceneTestCase
{
    private static LeafReader DummyIndexReader(int maxDoc)
    {
        return new AnonymousLeafReader(maxDoc);
    }

    private sealed class AnonymousStoredFields : StoredFields
    {
        public override void Document(int doc, StoredFieldVisitor visitor)
        {
        }
    }

    private sealed class AnonymousLeafReader : LeafReader
    {
        public override int MaxDoc()
        {
            return maxDoc;
        }

        public override int NumDocs()
        {
            return maxDoc;
        }

        public override FieldInfos GetFieldInfos()
        {
            return FieldInfos.EMPTY;
        }

        public override Bits GetLiveDocs()
        {
            return null;
        }

        public override Terms Terms(string field)
        {
            return null;
        }

        public override TermVectors TermVectors()
        {
            return Index.TermVectors.EMPTY;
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

        public override void SearchNearestVectors(string field, float[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
        {
        }

        public override void SearchNearestVectors(string field, short[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
        {
        }

        public override void SearchNearestVectors(string field, byte[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
        {
        }

        public override void DoClose()
        {
        }

        public override StoredFields StoredFields()
        {
            return new AnonymousStoredFields();
        }

        public override void CheckIntegrity()
        {
        }

        public override LeafMetaData GetMetaData()
        {
            return new LeafMetaData(Util.Version.LATEST.major, Util.Version.LATEST, null, false);
        }

        public override CacheHelper GetCoreCacheHelper()
        {
            return null;
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return null;
        }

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
        IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.Slices(leafReaderContexts, 250000, RandomizedTest.RandomIntBetween(4, 10), false);
        AssertEquals(1, resultSlices.Length);
        AssertEquals(4, resultSlices[0].partitions.Length);
    }

    public virtual void TestSingleSliceWithPartitions()
    {
        IList<LeafReaderContext> leafReaderContexts = CreateLeafReaderContexts(50000, 30000, 30000, 30000);
        IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.Slices(leafReaderContexts, 250000, RandomizedTest.RandomIntBetween(4, 10), true);
        AssertEquals(1, resultSlices.Length);
        AssertEquals(4, resultSlices[0].partitions.Length);
    }

    public virtual void TestMaxSegmentsPerSlice()
    {
        IList<LeafReaderContext> leafReaderContexts = CreateLeafReaderContexts(50000, 30000, 30000, 30000);
        {
            IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.Slices(leafReaderContexts, 250000, 3, false);
            AssertEquals(2, resultSlices.Length);
            AssertEquals(3, resultSlices[0].partitions.Length);
            AssertEquals(110000, resultSlices[0].GetMaxDocs());
            AssertEquals(1, resultSlices[1].partitions.Length);
            AssertEquals(30000, resultSlices[1].GetMaxDocs());
        }

        {
            IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.Slices(leafReaderContexts, 250000, 2, false);
            AssertEquals(2, resultSlices.Length);
            AssertEquals(2, resultSlices[0].partitions.Length);
            AssertEquals(80000, resultSlices[0].GetMaxDocs());
            AssertEquals(2, resultSlices[1].partitions.Length);
            AssertEquals(60000, resultSlices[1].GetMaxDocs());
        }

        {
            IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.Slices(leafReaderContexts, 250000, 1, false);
            AssertEquals(4, resultSlices.Length);
            AssertEquals(1, resultSlices[0].partitions.Length);
            AssertEquals(50000, resultSlices[0].GetMaxDocs());
            AssertEquals(1, resultSlices[1].partitions.Length);
            AssertEquals(30000, resultSlices[1].GetMaxDocs());
            AssertEquals(1, resultSlices[2].partitions.Length);
            AssertEquals(30000, resultSlices[2].GetMaxDocs());
            AssertEquals(1, resultSlices[3].partitions.Length);
            AssertEquals(30000, resultSlices[3].GetMaxDocs());
        }
    }

    public virtual void TestMaxSegmentsPerSliceWithPartitions()
    {
        IList<LeafReaderContext> leafReaderContexts = CreateLeafReaderContexts(50000, 30000, 30000, 30000);
        {
            IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.Slices(leafReaderContexts, 250000, 3, true);
            AssertEquals(2, resultSlices.Length);
            AssertEquals(3, resultSlices[0].partitions.Length);
            AssertEquals(110000, resultSlices[0].GetMaxDocs());
            AssertEquals(1, resultSlices[1].partitions.Length);
            AssertEquals(30000, resultSlices[1].GetMaxDocs());
        }

        {
            IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.Slices(leafReaderContexts, 250000, 2, true);
            AssertEquals(2, resultSlices.Length);
            AssertEquals(2, resultSlices[0].partitions.Length);
            AssertEquals(80000, resultSlices[0].GetMaxDocs());
            AssertEquals(2, resultSlices[1].partitions.Length);
            AssertEquals(60000, resultSlices[1].GetMaxDocs());
        }

        {
            IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.Slices(leafReaderContexts, 250000, 1, true);
            AssertEquals(4, resultSlices.Length);
            AssertEquals(1, resultSlices[0].partitions.Length);
            AssertEquals(50000, resultSlices[0].GetMaxDocs());
            AssertEquals(1, resultSlices[1].partitions.Length);
            AssertEquals(30000, resultSlices[1].GetMaxDocs());
            AssertEquals(1, resultSlices[2].partitions.Length);
            AssertEquals(30000, resultSlices[2].GetMaxDocs());
            AssertEquals(1, resultSlices[3].partitions.Length);
            AssertEquals(30000, resultSlices[3].GetMaxDocs());
        }
    }

    public virtual void TestSmallSegments()
    {
        IList<LeafReaderContext> leafReaderContexts = CreateLeafReaderContexts(10000, 10000, 10000, 10000, 10000, 10000, 130000, 130000);
        {
            IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.Slices(leafReaderContexts, 250000, 5, false);
            AssertEquals(3, resultSlices.Length);
            AssertEquals(2, resultSlices[0].partitions.Length);
            AssertEquals(260000, resultSlices[0].GetMaxDocs());
            AssertEquals(5, resultSlices[1].partitions.Length);
            AssertEquals(50000, resultSlices[1].GetMaxDocs());
            AssertEquals(1, resultSlices[2].partitions.Length);
            AssertEquals(10000, resultSlices[2].GetMaxDocs());
        }

        {
            IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.Slices(leafReaderContexts, 130000, 5, false);
            AssertEquals(3, resultSlices.Length);
            // this is odd, because we allow two segments in the same slice with both size ==
            // maxDocsPerSlice
            AssertEquals(2, resultSlices[0].partitions.Length);
            AssertEquals(260000, resultSlices[0].GetMaxDocs());
            AssertEquals(5, resultSlices[1].partitions.Length);
            AssertEquals(50000, resultSlices[1].GetMaxDocs());
            AssertEquals(1, resultSlices[2].partitions.Length);
            AssertEquals(10000, resultSlices[2].GetMaxDocs());
        }
    }

    public virtual void TestSmallSegmentsWithPartitions()
    {
        IList<LeafReaderContext> leafReaderContexts = CreateLeafReaderContexts(10000, 10000, 10000, 10000, 10000, 10000, 130000, 130000);
        {
            IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.Slices(leafReaderContexts, 250000, 5, true);
            AssertEquals(3, resultSlices.Length);
            AssertEquals(2, resultSlices[0].partitions.Length);
            AssertEquals(260000, resultSlices[0].GetMaxDocs());
            AssertEquals(5, resultSlices[1].partitions.Length);
            AssertEquals(50000, resultSlices[1].GetMaxDocs());
            AssertEquals(1, resultSlices[2].partitions.Length);
            AssertEquals(10000, resultSlices[2].GetMaxDocs());
        }

        {
            IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.Slices(leafReaderContexts, 130000, 5, true);
            AssertEquals(3, resultSlices.Length);
            // this is odd, because we allow two segments in the same slice with both size ==
            // maxDocsPerSlice
            AssertEquals(2, resultSlices[0].partitions.Length);
            AssertEquals(260000, resultSlices[0].GetMaxDocs());
            AssertEquals(5, resultSlices[1].partitions.Length);
            AssertEquals(50000, resultSlices[1].GetMaxDocs());
            AssertEquals(1, resultSlices[2].partitions.Length);
            AssertEquals(10000, resultSlices[2].GetMaxDocs());
        }
    }

    public virtual void TestLargeSlices()
    {
        IList<LeafReaderContext> leafReaderContexts = CreateLeafReaderContexts(290900, 170000, 170000, 170000);
        IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.Slices(leafReaderContexts, 250000, 5, false);
        AssertEquals(3, resultSlices.Length);
        AssertEquals(1, resultSlices[0].partitions.Length);
        AssertEquals(2, resultSlices[1].partitions.Length);
        AssertEquals(1, resultSlices[2].partitions.Length);
    }

    public virtual void TestLargeSlicesWithPartitions()
    {
        IList<LeafReaderContext> leafReaderContexts = CreateLeafReaderContexts(290900, 170000, 170000, 170000);
        IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.Slices(leafReaderContexts, 250000, RandomizedTest.RandomIntBetween(5, 10), true);
        AssertEquals(4, resultSlices.Length);
        AssertEquals(1, resultSlices[0].partitions.Length);
        AssertEquals(145450, resultSlices[0].GetMaxDocs());
        AssertEquals(1, resultSlices[1].partitions.Length);
        AssertEquals(145450, resultSlices[1].GetMaxDocs());
        AssertEquals(2, resultSlices[2].partitions.Length);
        AssertEquals(340000, resultSlices[2].GetMaxDocs());
        AssertEquals(1, resultSlices[3].partitions.Length);
        AssertEquals(170000, resultSlices[3].GetMaxDocs());
    }

    public virtual void TestSingleSegmentPartitions()
    {
        IList<LeafReaderContext> leafReaderContexts = CreateLeafReaderContexts(750001);
        IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.Slices(leafReaderContexts, 250000, RandomizedTest.RandomIntBetween(1, 10), true);
        AssertEquals(4, resultSlices.Length);
        AssertEquals(1, resultSlices[0].partitions.Length);
        AssertEquals(187500, resultSlices[0].GetMaxDocs());
        AssertEquals(1, resultSlices[1].partitions.Length);
        AssertEquals(187500, resultSlices[1].GetMaxDocs());
        AssertEquals(1, resultSlices[2].partitions.Length);
        AssertEquals(187500, resultSlices[2].GetMaxDocs());
        AssertEquals(1, resultSlices[3].partitions.Length);
        AssertEquals(187501, resultSlices[3].GetMaxDocs());
    }

    public virtual void TestExtremeSegmentsPartitioning()
    {
        IList<LeafReaderContext> leafReaderContexts = CreateLeafReaderContexts(2, 5, 10);
        IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.Slices(leafReaderContexts, 1, 1, true);
        AssertEquals(12, resultSlices.Length);
        int i = 0;
        foreach (IndexSearcher.LeafSlice leafSlice in resultSlices)
        {
            if (i++ > 4)
            {
                AssertEquals(1, leafSlice.GetMaxDocs());
            }
            else
            {
                AssertEquals(2, leafSlice.GetMaxDocs());
            }

            AssertEquals(1, leafSlice.partitions.Length);
        }
    }

    public virtual void TestIntraSliceDocIDOrder()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        w.AddDocument(new Lucene.Document.Document());
        w.AddDocument(new Lucene.Document.Document());
        w.Commit();
        w.AddDocument(new Lucene.Document.Document());
        w.AddDocument(new Lucene.Document.Document());
        w.Commit();
        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher s = new IndexSearcher(r, new NoOpExecutor());
        IndexSearcher.LeafSlice[] slices = s.GetSlices();
        AssertNotNull(slices);
        foreach (IndexSearcher.LeafSlice leafSlice in slices)
        {
            int previousDocBase = leafSlice.partitions[0].ctx.docBase;
            foreach (IndexSearcher.LeafReaderContextPartition leafReaderContextPartition in leafSlice.partitions)
            {
                AssertTrue(previousDocBase <= leafReaderContextPartition.ctx.docBase);
                previousDocBase = leafReaderContextPartition.ctx.docBase;
            }
        }

        IOUtils.Dispose(r, dir);
    }

    private sealed class NoOpExecutor : Executor
    {
        public override void Execute(Runnable work)
        {
        }
    }

    public virtual void TestIntraSliceDocIDOrderWithPartitions()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        w.AddDocument(new Lucene.Document.Document());
        w.AddDocument(new Lucene.Document.Document());
        w.Commit();
        w.AddDocument(new Lucene.Document.Document());
        w.AddDocument(new Lucene.Document.Document());
        w.Commit();
        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher s = new AnonymousIndexSearcher(r, ((_) =>
        {
        }));
        IndexSearcher.LeafSlice[] slices = s.GetSlices();
        AssertNotNull(slices);
        foreach (IndexSearcher.LeafSlice leafSlice in slices)
        {
            int previousDocBase = leafSlice.partitions[0].ctx.docBase;
            foreach (IndexSearcher.LeafReaderContextPartition leafReaderContextPartition in leafSlice.partitions)
            {
                AssertTrue(previousDocBase <= leafReaderContextPartition.ctx.docBase);
                previousDocBase = leafReaderContextPartition.ctx.docBase;
            }
        }

        IOUtils.Dispose(r, dir);
    }

    private sealed class AnonymousIndexSearcher : IndexSearcher
    {
        private Action<object> value;

        public AnonymousIndexSearcher(IndexReader r, Action<object> value) : base(r)
        {
            this.value = value;
        }

        protected override LeafSlice[] Slices(IList<LeafReaderContext> leaves)
        {
            // force partitioning of segment with max docs per slice set to 1: 1 doc per partition.
            return Slices(leaves, 1, 1, true);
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

        IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.Slices(leafReaderContexts, 250000, 5, Random().NextBoolean());
        AssertTrue(resultSlices.Length > 0);
    }
}