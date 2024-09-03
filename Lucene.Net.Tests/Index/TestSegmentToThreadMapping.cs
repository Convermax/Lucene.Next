using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Index;
public class TestSegmentToThreadMapping : LuceneTestCase
{
    public virtual LeafReader DummyIndexReader(int maxDoc)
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
            return TermVectors.EMPTY;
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

        public override ByteVectorValues GetByteVectorValues(string field)
        {
            return null;
        }

        public override void SearchNearestVectors(string field, float[] target, KnnCollector knnCollector, Bits acceptDocs)
        {
        }

        public override void SearchNearestVectors(string field, byte[] target, KnnCollector knnCollector, Bits acceptDocs)
        {
        }

        protected override void DoClose()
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
            return new LeafMetaData(Version.LATEST.major, Version.LATEST, null, false);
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

    public virtual void TestSingleSlice()
    {
        LeafReader largeSegmentReader = DummyIndexReader(50000);
        LeafReader firstMediumSegmentReader = DummyIndexReader(30000);
        LeafReader secondMediumSegmentReader = DummyIndexReader(30000);
        LeafReader thirdMediumSegmentReader = DummyIndexReader(30000);
        IList<LeafReaderContext> leafReaderContexts = new List();
        leafReaderContexts.Add(new LeafReaderContext(largeSegmentReader));
        leafReaderContexts.Add(new LeafReaderContext(firstMediumSegmentReader));
        leafReaderContexts.Add(new LeafReaderContext(secondMediumSegmentReader));
        leafReaderContexts.Add(new LeafReaderContext(thirdMediumSegmentReader));
        IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.Slices(leafReaderContexts, 250000, 5);
        AssertTrue(resultSlices.Length == 1);
        LeafReaderContext[] leaves = resultSlices[0].leaves;
        AssertTrue(leaves.Length == 4);
    }

    public virtual void TestSmallSegments()
    {
        LeafReader firstMediumSegmentReader = DummyIndexReader(10000);
        LeafReader secondMediumSegmentReader = DummyIndexReader(10000);
        LeafReader thirdMediumSegmentReader = DummyIndexReader(10000);
        LeafReader fourthMediumSegmentReader = DummyIndexReader(10000);
        LeafReader fifthMediumSegmentReader = DummyIndexReader(10000);
        LeafReader sixthMediumSegmentReader = DummyIndexReader(10000);
        LeafReader seventhLargeSegmentReader = DummyIndexReader(130000);
        LeafReader eigthLargeSegmentReader = DummyIndexReader(130000);
        IList<LeafReaderContext> leafReaderContexts = new List();
        leafReaderContexts.Add(new LeafReaderContext(firstMediumSegmentReader));
        leafReaderContexts.Add(new LeafReaderContext(secondMediumSegmentReader));
        leafReaderContexts.Add(new LeafReaderContext(thirdMediumSegmentReader));
        leafReaderContexts.Add(new LeafReaderContext(fourthMediumSegmentReader));
        leafReaderContexts.Add(new LeafReaderContext(fifthMediumSegmentReader));
        leafReaderContexts.Add(new LeafReaderContext(sixthMediumSegmentReader));
        leafReaderContexts.Add(new LeafReaderContext(seventhLargeSegmentReader));
        leafReaderContexts.Add(new LeafReaderContext(eigthLargeSegmentReader));
        IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.Slices(leafReaderContexts, 250000, 5);
        AssertTrue(resultSlices.Length == 3);
        LeafReaderContext[] firstSliceleaves = resultSlices[0].leaves;
        LeafReaderContext[] secondSliceleaves = resultSlices[1].leaves;
        LeafReaderContext[] thirdSliceleaves = resultSlices[2].leaves;
        AssertTrue(firstSliceleaves.Length == 2);
        AssertTrue(secondSliceleaves.Length == 5);
        AssertTrue(thirdSliceleaves.Length == 1);
    }

    public virtual void TestLargeSlices()
    {
        LeafReader largeSegmentReader = DummyIndexReader(290900);
        LeafReader firstMediumSegmentReader = DummyIndexReader(170000);
        LeafReader secondMediumSegmentReader = DummyIndexReader(170000);
        LeafReader thirdMediumSegmentReader = DummyIndexReader(170000);
        IList<LeafReaderContext> leafReaderContexts = new List();
        leafReaderContexts.Add(new LeafReaderContext(largeSegmentReader));
        leafReaderContexts.Add(new LeafReaderContext(firstMediumSegmentReader));
        leafReaderContexts.Add(new LeafReaderContext(secondMediumSegmentReader));
        leafReaderContexts.Add(new LeafReaderContext(thirdMediumSegmentReader));
        IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.Slices(leafReaderContexts, 250000, 5);
        AssertTrue(resultSlices.Length == 3);
        LeafReaderContext[] firstSliceleaves = resultSlices[0].leaves;
        LeafReaderContext[] secondSliceleaves = resultSlices[1].leaves;
        LeafReaderContext[] thirdSliceleaves = resultSlices[2].leaves;
        AssertTrue(firstSliceleaves.Length == 1);
        AssertTrue(secondSliceleaves.Length == 2);
        AssertTrue(thirdSliceleaves.Length == 1);
    }

    public virtual void TestIntraSliceDocIDOrder()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.Commit();
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.Commit();
        IndexReader r = w.GetReader();
        w.Dispose();
        ExecutorService service = new ThreadPoolExecutor(4, 4, 0, TimeUnit.MILLISECONDS, new LinkedBlockingQueue<Runnable>(), new NamedThreadFactory("TestSegmentToThreadMapping"));
        IndexSearcher s = new IndexSearcher(r, service);
        Query query = new MatchAllDocsQuery();
        s.Search(query, int.MaxValue);
        IndexSearcher.LeafSlice[] slices = s.GetSlices();
        AssertNotNull(slices);
        foreach (IndexSearcher.LeafSlice leafSlice in slices)
        {
            LeafReaderContext[] leafReaderContexts = leafSlice.leaves;
            int previousDocBase = leafReaderContexts[0].docBase;
            foreach (LeafReaderContext leafReaderContext in leafReaderContexts)
            {
                AssertTrue(previousDocBase <= leafReaderContext.docBase);
                previousDocBase = leafReaderContext.docBase;
            }
        }

        service.Shutdown();
        IOUtils.Dispose(r, dir);
    }

    public virtual void TestRandom()
    {
        IList<LeafReaderContext> leafReaderContexts = new List();
        int max = 500000;
        int min = 10000;
        int numSegments = 1 + Random().NextInt(50);
        for (int i = 0; i < numSegments; i++)
        {
            leafReaderContexts.Add(new LeafReaderContext(DummyIndexReader(Random().NextInt((max - min) + 1) + min)));
        }

        IndexSearcher.LeafSlice[] resultSlices = IndexSearcher.Slices(leafReaderContexts, 250000, 5);
        AssertTrue(resultSlices.Length > 0);
    }
}