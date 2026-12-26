using Lucene.Codecs.Lucene99;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search.Knn;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Codecs.Lucene99.Lucene99HnswVectorsFormat;
using static Lucene.Search.TestKnnByteVectorQuery;

namespace Lucene.Search;

public class TestSeededKnnByteVectorQuery : BaseKnnVectorQueryTestCase
{
    private static readonly Query MatchNone = MatchNoDocsQuery.Instance;
    internal override AbstractKnnVectorQuery GetKnnVectorQuery(string field, float[] query, int k, Query queryFilter)
    {
        KnnByteVectorQuery knnByteVectorQuery = new KnnByteVectorQuery(field, FloatToBytes(query), k, queryFilter);
        return SeededKnnVectorQuery.FromByteQuery(knnByteVectorQuery, MatchNone);
    }

    internal override AbstractKnnVectorQuery GetThrowingKnnVectorQuery(string field, float[] vec, int k, Query query)
    {
        KnnByteVectorQuery knnByteVectorQuery = new TestKnnByteVectorQuery.ThrowingKnnVectorQuery(field, FloatToBytes(vec), k, query);
        return SeededKnnVectorQuery.FromByteQuery(knnByteVectorQuery, MatchNone);
    }

    internal override AbstractKnnVectorQuery GetCappedResultsThrowingKnnVectorQuery(string field, float[] vec, int k, Query query, int maxResults)
    {
        KnnByteVectorQuery knnByteVectorQuery = new TestKnnByteVectorQuery.CappedResultsThrowingKnnVectorQuery(field, FloatToBytes(vec), k, query, maxResults);
        return SeededKnnVectorQuery.FromByteQuery(knnByteVectorQuery, MatchNone);
    }

    internal override float[] RandomVector(int dim)
    {
        byte[] b = TestVectorUtil.RandomVectorBytes(dim);
        float[] v = new float[b.Length];
        int vi = 0;
        for (int i = 0; i < v.Length; i++)
        {
            v[vi++] = (sbyte)b[i];
        }

        return v;
    }

    internal override Field GetKnnVectorField(string name, float[] vector, VectorSimilarityFunction similarityFunction)
    {
        return new KnnByteVectorField(name, FloatToBytes(vector), similarityFunction);
    }

    internal override Field GetKnnVectorField(string name, float[] vector)
    {
        return new KnnByteVectorField(name, FloatToBytes(vector), VectorSimilarityFunction.Euclidean);
    }

    public virtual void TestSeedWithTimeout()
    {
        int numDocs = AtLeast(50);
        int dimension = AtLeast(5);
        int numIters = AtLeast(5);
        using (Directory d = NewDirectoryForTest())
        {
            IndexWriterConfig iwc = new IndexWriterConfig() { Codec = TestUtil.GetDefaultCodec() };
            RandomIndexWriter w = new RandomIndexWriter(Random(), d, iwc);
            for (int i = 0; i < numDocs; i++)
            {
                Document doc = new Document();
                doc.Add(GetKnnVectorField("field", RandomVector(dimension)));
                doc.Add(new NumericDocValuesField("tag", i));
                doc.Add(new IntPoint("tag", i));
                w.AddDocument(doc);
            }

            w.Dispose();
            using (IndexReader reader = DirectoryReader.Open(d))
            {
                IndexSearcher searcher = NewSearcher(reader);
                searcher.Timeout = () => true;
                int k = Random().NextInt(80) + 1;
                for (int i = 0; i < numIters; i++)
                {
                    // All documents as seeds
                    Query seed = Random().NextBoolean() ? IntPoint.NewRangeQuery("tag", 1, 6) : MatchAllDocsQuery.Instance;
                    Query filter = Random().NextBoolean() ? null : MatchAllDocsQuery.Instance;
                    KnnByteVectorQuery byteVectorQuery = new KnnByteVectorQuery("field", FloatToBytes(RandomVector(dimension)), k, filter);
                    Query knnQuery = SeededKnnVectorQuery.FromByteQuery(byteVectorQuery, seed);
                    AssertEquals(0, searcher.Count(knnQuery));
                    // No seed documents -- falls back on full approx search
                    seed = MatchNoDocsQuery.Instance;
                    knnQuery = SeededKnnVectorQuery.FromByteQuery(byteVectorQuery, seed);
                    AssertEquals(0, searcher.Count(knnQuery));
                }
            }
        }
    }

    /// <summary>
    /// Tests with random vectors and a random seed. Uses RandomIndexWriter.
    /// </summary>
    public virtual void TestRandomWithSeed()
    {
        int numDocs = 1000;
        int dimension = AtLeast(5);
        int numIters = AtLeast(10);
        int numDocsWithVector = 0;
        using (Directory d = NewDirectoryForTest())
        {
            // Always use the default kNN format to have predictable behavior around when it hits
            // visitedLimit. This is fine since the test targets AbstractKnnVectorQuery logic, not the kNN
            // format
            // implementation.
            IndexWriterConfig iwc = new IndexWriterConfig() { Codec = TestUtil.AlwaysKnnVectorsFormat(new Lucene99HnswVectorsFormat(DefaultMaxConn, DefaultBeamWidth, 0)) };
            RandomIndexWriter w = new RandomIndexWriter(Random(), d, iwc);
            for (int i = 0; i < numDocs; i++)
            {
                Document doc = new Document();
                if (Random().NextBoolean())
                {
                    // Randomly skip some vectors to test the mapping from docid to ordinals
                    doc.Add(GetKnnVectorField("field", RandomVector(dimension)));
                    numDocsWithVector += 1;
                }

                doc.Add(new NumericDocValuesField("tag", i));
                doc.Add(new IntPoint("tag", i));
                w.AddDocument(doc);
            }

            w.ForceMerge(1);
            w.Dispose();
            using (IndexReader reader = DirectoryReader.Open(d))
            {
                IndexSearcher searcher = NewSearcher(reader);
                for (int i = 0; i < numIters; i++)
                {
                    // verify timeout collector wrapping is used
                    if (Random().NextBoolean())
                    {
                        searcher.Timeout = () => false;
                    }
                    else
                    {
                        searcher.Timeout = null;
                    }

                    int k = Random().NextInt(10) + 1;
                    int n = Random().NextInt(100) + 1;
                    // we may get fewer results than requested if there are deletions, but this test doesn't
                    // check that
                    if (Asserts.Enabled && !(reader.HasDeletions == false))
                        throw new InvalidOperationException("reader.HasDeletions()==false");
                    // All documents as seeds
                    AtomicInt32 seedCalls = new AtomicInt32();
                    Query seed1 = MatchAllDocsQuery.Instance;
                    Query filter = Random().NextBoolean() ? null : MatchAllDocsQuery.Instance;
                    KnnByteVectorQuery byteVectorQuery = new KnnByteVectorQuery("field", FloatToBytes(RandomVector(dimension)), k, filter);
                    AssertingSeededKnnVectorQuery query = new AssertingSeededKnnVectorQuery(byteVectorQuery, seed1, null, seedCalls);
                    TopDocs results = searcher.Search(query, n);
                    AssertEquals(seedCalls.Get(), 1);
                    int expected = Math.Min(Math.Min(n, k), numDocsWithVector);
                    AssertEquals(expected, results.ScoreDocs.Length);
                    AssertTrue(results.TotalHits.Value >= results.ScoreDocs.Length);
                    // verify the results are in descending score order
                    float last = float.MaxValue;
                    foreach (ScoreDoc scoreDoc in results.ScoreDocs)
                    {
                        AssertTrue(scoreDoc.Score <= last);
                        last = scoreDoc.Score;
                    }

                    // Restrictive seed query -- 6 documents
                    Query seed2 = IntPoint.NewRangeQuery("tag", 1, 6);
                    int seedCount = searcher.Count(new BooleanQuery.Builder().Add(seed2, Occur.Must).Add(new FieldExistsQuery("field"), Occur.Must).Build());
                    byteVectorQuery = new KnnByteVectorQuery("field", FloatToBytes(RandomVector(dimension)), k, null);
                    query = new AssertingSeededKnnVectorQuery(byteVectorQuery, seed2, null, seedCount > 0 ? seedCalls : null);
                    results = searcher.Search(query, n);
                    AssertEquals(seedCalls.Get(), seedCount > 0 ? 2 : 1);
                    expected = Math.Min(Math.Min(n, k), reader.NumDocs);
                    AssertEquals(expected, results.ScoreDocs.Length);
                    AssertTrue(results.TotalHits.Value >= results.ScoreDocs.Length);
                    // verify the results are in descending score order
                    last = float.MaxValue;
                    foreach (ScoreDoc scoreDoc in results.ScoreDocs)
                    {
                        AssertTrue(scoreDoc.Score <= last);
                        last = scoreDoc.Score;
                    }

                    // No seed documents -- falls back on full approx search
                    Query seed3 = MatchNoDocsQuery.Instance;
                    query = new AssertingSeededKnnVectorQuery(byteVectorQuery, seed3, null, null);
                    results = searcher.Search(query, n);
                    expected = Math.Min(Math.Min(n, k), reader.NumDocs);
                    AssertEquals(expected, results.ScoreDocs.Length);
                    AssertTrue(results.TotalHits.Value >= results.ScoreDocs.Length);
                    // verify the results are in descending score order
                    last = float.MaxValue;
                    foreach (ScoreDoc scoreDoc in results.ScoreDocs)
                    {
                        AssertTrue(scoreDoc.Score <= last);
                        last = scoreDoc.Score;
                    }
                }
            }
        }
    }

    internal class AssertingSeededKnnVectorQuery : SeededKnnVectorQuery
    {
        private readonly AtomicInt32 seedCalls;
        public AssertingSeededKnnVectorQuery(AbstractKnnVectorQuery query, Query seed, Weight seedWeight, AtomicInt32 seedCalls) : base(query, seed, seedWeight, query.field, query.k, query.filter, query.searchStrategy)
        {
            this.seedCalls = seedCalls;
        }

        public override Query Rewrite(IndexSearcher indexSearcher)
        {
            if (seedWeight != null)
            {
                return base.Rewrite(indexSearcher);
            }

            AssertingSeededKnnVectorQuery rewritten = new AssertingSeededKnnVectorQuery(@delegate, seed, CreateSeedWeight(indexSearcher), seedCalls);
            return rewritten.Rewrite(indexSearcher);
        }

        protected internal override TopDocs ApproximateSearch(LeafReaderContext context, AcceptDocs acceptDocs, int visitedLimit, IKnnCollectorManager knnCollectorManager)
        {
            return @delegate.ApproximateSearch(context, acceptDocs, visitedLimit, new AssertingSeededCollectorManager(new SeededCollectorManager(knnCollectorManager, this), this));
        }

        internal class AssertingSeededCollectorManager : SeededCollectorManager
        {
            public AssertingSeededCollectorManager(SeededCollectorManager @delegate, AssertingSeededKnnVectorQuery pclass) : base(@delegate, pclass)
            {
                this.pclass = pclass;
            }

            public override IKnnCollector NewCollector(int numVisited, KnnSearchStrategy searchStrategy, LeafReaderContext context)
            {
                IKnnCollector knnCollector = knnCollectorManager.NewCollector(numVisited, searchStrategy, context);
                if (knnCollector.SearchStrategy is KnnSearchStrategy.Seeded seeded)
                {
                    if (this.pclass.seedCalls is null && seeded.NumberOfEntryPoints > 0)
                    {
                        Fail("Expected non-seeded collector but received: " + knnCollector);
                    }

                    return new AssertingKnnCollector(this.pclass, knnCollector);
                }

                if (this.pclass.seedCalls is not null)
                {
                    Fail("Expected seeded collector but received: " + knnCollector);
                }

                return knnCollector;
            }

            private readonly AssertingSeededKnnVectorQuery pclass;
        }

        internal class AssertingKnnCollector : IKnnCollector.Decorator
        {
            public AssertingKnnCollector(AssertingSeededKnnVectorQuery pclass, IKnnCollector collector) : base(collector)
            {
                this.pclass = pclass;
            }

            public override KnnSearchStrategy SearchStrategy
            {
                get
                {
                    KnnSearchStrategy searchStrategy = collector.SearchStrategy;
                    if (searchStrategy is KnnSearchStrategy.Seeded seeded)
                    {
                        return new AssertingSeededStrategy(this, seeded);
                    }

                    return searchStrategy;
                }
            }

            internal class AssertingSeededStrategy : KnnSearchStrategy.Seeded
            {
                private readonly KnnSearchStrategy.Seeded seeded;
                public AssertingSeededStrategy(AssertingKnnCollector pclass, KnnSearchStrategy.Seeded seeded) : base(seeded.EntryPoints, seeded.NumberOfEntryPoints, seeded.OriginalStrategy)
                {
                    this.pclass = pclass;
                    this.seeded = seeded;
                }

                public override int NumberOfEntryPoints => seeded.NumberOfEntryPoints;

                public override DocIdSetIterator EntryPoints
                {
                    get
                    {
                        DocIdSetIterator iterator = seeded.EntryPoints;
                        if (Asserts.Enabled && !(iterator.Cost > 0))
                            throw new InvalidOperationException("iterator.Cost()>0");
                        this.pclass.pclass.seedCalls.IncrementAndGet();
                        return iterator;
                    }
                }

                private readonly AssertingKnnCollector pclass;
            }

            private readonly AssertingSeededKnnVectorQuery pclass;
        }
    }
}
