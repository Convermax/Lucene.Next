using static Lucene.Index.VectorSimilarityFunction;
using static Lucene.Search.DocIdSetIterator;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search.Knn;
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
using static System.RandomizedTest;

namespace Lucene.Search;
public class TestKnnFloatVectorQuery : BaseKnnVectorQueryTestCase
{
    internal override KnnFloatVectorQuery GetKnnVectorQuery(string field, float[] query, int k, Query queryFilter)
    {
        return new KnnFloatVectorQuery(field, query, k, queryFilter);
    }

    internal override AbstractKnnVectorQuery GetThrowingKnnVectorQuery(string field, float[] vec, int k, Query query)
    {
        return new ThrowingKnnVectorQuery(field, vec, k, query);
    }

    internal override AbstractKnnVectorQuery GetCappedResultsThrowingKnnVectorQuery(string field, float[] vec, int k, Query query, int maxResults)
    {
        return new CappedResultsThrowingKnnVectorQuery(field, vec, k, query, maxResults);
    }

    internal override float[] RandomVector(int dim)
    {
        return TestVectorUtil.RandomVector(dim);
    }

    internal override Lucene.Document.Field GetKnnVectorField(string name, float[] vector, VectorSimilarityFunction similarityFunction)
    {
        return new KnnFloatVectorField(name, vector, similarityFunction);
    }

    internal override Lucene.Document.Field GetKnnVectorField(string name, float[] vector)
    {
        return new KnnFloatVectorField(name, vector);
    }

    public virtual void TestToString()
    {
        using (Lucene.Store.Directory indexStore = GetIndexStore("field", new float[] { 0, 1 }, new float[] { 1, 2 }, new float[] { 0, 0 }))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            AbstractKnnVectorQuery query = GetKnnVectorQuery("field", new float[] { 0.0F, 1.0F }, 10);
            AssertEquals("KnnFloatVectorQuery:field[0.0,...][10]", query.ToString("ignored"));
            AssertDocScoreQueryToString(query.Rewrite(NewSearcher(reader)));
            // test with filter
            Query filter = new TermQuery(new Term("id", "text"));
            query = GetKnnVectorQuery("field", new float[] { 0.0F, 1.0F }, 10, filter);
            AssertEquals("KnnFloatVectorQuery:field[0.0,...][10][id:text]", query.ToString("ignored"));
        }
    }

    public virtual void TestVectorEncodingMismatch()
    {
        using (Lucene.Store.Directory indexStore = GetIndexStore("field", new float[] { 0, 1 }, new float[] { 1, 2 }, new float[] { 0, 0 }))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            Query filter = null;
            if (Random().NextBoolean())
            {
                filter = MatchAllDocsQuery.INSTANCE;
            }

            AbstractKnnVectorQuery query = new KnnByteVectorQuery("field", new byte[] { 0, 1 }, 10, filter);
            IndexSearcher searcher = NewSearcher(reader);
            ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() => searcher.Search(query, 10)));
        }
    }

    public virtual void TestGetTarget()
    {
        float[] queryVector = new float[]
        {
            0,
            1
        };
        KnnFloatVectorQuery q1 = new KnnFloatVectorQuery("f1", queryVector, 10);
        AssertArrayEquals(queryVector, q1.GetTargetCopy(), 0);
        AssertNotEquals(queryVector, q1.GetTargetCopy());
    }

    public virtual void TestScoreNegativeDotProduct()
    {
        using (Lucene.Store.Directory d = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(d, new Lucene.Index.IndexWriterConfig()))
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(GetKnnVectorField("field", new float[] { -1, 0 }, DOT_PRODUCT));
                w.AddDocument(doc);
                doc = new Lucene.Document.Document();
                doc.Add(GetKnnVectorField("field", new float[] { 1, 0 }, DOT_PRODUCT));
                w.AddDocument(doc);
            }

            using (IndexReader reader = DirectoryReader.Open(d))
            {
                AssertEquals(1, reader.Leaves().Count);
                IndexSearcher searcher = new IndexSearcher(reader);
                AbstractKnnVectorQuery query = GetKnnVectorQuery("field", new float[] { 1, 0 }, 2);
                Query rewritten = query.Rewrite(searcher);
                Weight weight = searcher.CreateWeight(rewritten, ScoreMode.COMPLETE, 1);
                Scorer scorer = weight.Scorer(reader.Leaves()[0]);
                // scores are normalized to lie in [0, 1]
                DocIdSetIterator it = scorer.GetEnumerator();
                AssertEquals(2, it.Cost());
                AssertEquals(0, it.NextDoc());
                AssertTrue(0 <= scorer.Score());
                AssertEquals(1, it.Advance(1));
                AssertEquals(1, scorer.Score(), EPSILON);
            }
        }
    }

    public virtual void TestScoreDotProduct()
    {
        using (Lucene.Store.Directory d = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(d, ConfigStandardCodec()))
            {
                for (int j = 1; j <= 5; j++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(GetKnnVectorField("field", VectorUtil.L2normalize(new float[] { j, j * j }), DOT_PRODUCT));
                    w.AddDocument(doc);
                }
            }

            using (IndexReader reader = DirectoryReader.Open(d))
            {
                AssertEquals(1, reader.Leaves().Count);
                IndexSearcher searcher = new IndexSearcher(reader);
                AbstractKnnVectorQuery query = GetKnnVectorQuery("field", VectorUtil.L2normalize(new float[] { 2, 3 }), 3);
                Query rewritten = query.Rewrite(searcher);
                Weight weight = searcher.CreateWeight(rewritten, ScoreMode.COMPLETE, 1);
                Scorer scorer = weight.Scorer(reader.Leaves()[0]);
                // prior to advancing, score is undefined
                AssertEquals(-1, scorer.DocID());
                ExpectThrows<IndexOutOfBoundsException>(typeof(IndexOutOfBoundsException), () => scorer.Score());
                /* score0 = ((2,3) * (1, 1) = 5) / (||2, 3|| * ||1, 1|| = sqrt(26)), then
                 * normalized by (1 + x) /2.
                 */
                float score0 = (float)(((1 + (2 * 1 + 3 * 1) / Math.Sqrt((2 * 2 + 3 * 3) * (1 * 1 + 1 * 1))) / 2));
                /* score1 = ((2,3) * (2, 4) = 16) / (||2, 3|| * ||2, 4|| = sqrt(260)), then
                 * normalized by (1 + x) /2
                 */
                float score1 = (float)(((1 + (2 * 2 + 3 * 4) / Math.Sqrt((2 * 2 + 3 * 3) * (2 * 2 + 4 * 4))) / 2));
                // doc 1 happens to have the max score
                AssertEquals(score1, scorer.GetMaxScore(2), 0.001);
                AssertEquals(score1, scorer.GetMaxScore(int.MaxValue), 0.0001);
                DocIdSetIterator it = scorer.GetEnumerator();
                AssertEquals(3, it.Cost());
                AssertEquals(0, it.NextDoc());
                // doc 0 has (1, 1)
                AssertEquals(score0, scorer.Score(), 0.0001);
                AssertEquals(1, it.Advance(1));
                AssertEquals(score1, scorer.Score(), 0.0001);
                // since topK was 3
                AssertEquals(NO_MORE_DOCS, it.Advance(4));
                ExpectThrows<IndexOutOfBoundsException>(typeof(IndexOutOfBoundsException), () => scorer.Score());
            }
        }
    }

    public virtual void TestDocAndScoreQueryBasics()
    {
        using (Lucene.Store.Directory directory = NewDirectory())
        {
            Lucene.Index.DirectoryReader reader;
            using (RandomIndexWriter iw = new RandomIndexWriter(Random(), directory))
            {
                for (int i = 0; i < 50; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new StringField("field", "value" + i, Field.Store.NO));
                    iw.AddDocument(doc);
                    if (i % 10 == 0)
                    {
                        iw.Flush();
                    }
                }

                reader = iw.GetReader();
            }

            using (reader)
            {
                IndexSearcher searcher = LuceneTestCase.NewSearcher(reader);
                IList<ScoreDoc> scoreDocsList = new List<ScoreDoc>();
                for (int doc = 0; doc < 30; doc += 1 + Random().NextInt(5))
                {
                    scoreDocsList.Add(new ScoreDoc(doc, RandomFloat()));
                }

                ScoreDoc[] scoreDocs = scoreDocsList.ToArray<ScoreDoc[]>();
                int[] docs = new int[scoreDocs.Length];
                float[] scores = new float[scoreDocs.Length];
                float maxScore = float.MinValue;
                for (int i = 0; i < scoreDocs.Length; i++)
                {
                    docs[i] = scoreDocs[i].doc;
                    scores[i] = scoreDocs[i].score;
                    maxScore = Math.Max(maxScore, scores[i]);
                }

                IndexReader indexReader = searcher.GetIndexReader();
                int[] segments = DocAndScoreQuery.FindSegmentStarts(indexReader.Leaves(), docs);
                DocAndScoreQuery query = new DocAndScoreQuery(docs, scores, maxScore, segments, scoreDocs.Length, indexReader.GetContext().Id(), 0);
                Weight w = query.CreateWeight(searcher, ScoreMode.TOP_SCORES, 1.0F);
                TopDocs topDocs = searcher.Search(query, 100);
                AssertEquals(scoreDocs.Length, topDocs.totalHits.Value());
                AssertEquals(query.Visited(), topDocs.totalHits.Value());
                AssertEquals(TotalHits.Relation.EQUAL_TO, topDocs.totalHits.Relation());
                DummyArrays.Sort(topDocs.scoreDocs, Comparator.ComparingInt(((scoreDoc) => scoreDoc.doc)));
                AssertEquals(scoreDocs.Length, topDocs.scoreDocs.Length);
                AssertEquals(0, query.ReentryCount());
                for (int i = 0; i < scoreDocs.Length; i++)
                {
                    AssertEquals(scoreDocs[i].doc, topDocs.scoreDocs[i].doc);
                    AssertEquals(scoreDocs[i].score, topDocs.scoreDocs[i].score, 0.0001F);
                    AssertTrue(searcher.Explain(query, scoreDocs[i].doc).IsMatch());
                }

                foreach (LeafReaderContext leafReaderContext in searcher.GetLeafContexts())
                {
                    Scorer scorer = w.Scorer(leafReaderContext);
                    int count = w.Count(leafReaderContext);
                    if (scorer == null)
                    {
                        AssertEquals(0, count);
                    }
                    else
                    {
                        AssertTrue(leafReaderContext.ToString(), scorer.GetMaxScore(NO_MORE_DOCS) > 0.0F);
                        AssertTrue(count > 0);
                        int iteratorCount = 0;
                        while (scorer.GetEnumerator().NextDoc() != NO_MORE_DOCS)
                        {
                            iteratorCount++;
                        }

                        AssertEquals(iteratorCount, count);
                    }
                }
            }
        }
    }

    internal class ThrowingKnnVectorQuery : KnnFloatVectorQuery
    {
        public ThrowingKnnVectorQuery(string field, float[] target, int k, Query filter) : base(field, target, k, filter, new KnnSearchStrategy.Hnsw(0))
        {
        }

        protected override TopDocs ExactSearch(LeafReaderContext context, DocIdSetIterator acceptIterator, QueryTimeout queryTimeout)
        {
            throw new NotSupportedException("exact search is not supported");
        }

        public override string ToString(string field)
        {
            return null;
        }
    }

    internal class CappedResultsThrowingKnnVectorQuery : ThrowingKnnVectorQuery
    {
        private readonly int maxResults;
        public CappedResultsThrowingKnnVectorQuery(string field, float[] target, int k, Query filter, int maxResults) : base(field, target, k, filter)
        {
            this.maxResults = maxResults;
        }

        protected override TopDocs ApproximateSearch(LeafReaderContext context, AcceptDocs acceptDocs, int visitedLimit, KnnCollectorManager knnCollectorManager)
        {
            TopDocs topDocs = base.ApproximateSearch(context, acceptDocs, int.MaxValue, knnCollectorManager);
            long results = Math.Min(topDocs.totalHits.Value(), maxResults);
            ScoreDoc[] scoreDocs = new ScoreDoc[(int)(results)];
            Array.Copy(topDocs.scoreDocs, 0, scoreDocs, 0, scoreDocs.Length);
            return new TopDocs(new TotalHits(results, TotalHits.Relation.EQUAL_TO), scoreDocs);
        }
    }
}