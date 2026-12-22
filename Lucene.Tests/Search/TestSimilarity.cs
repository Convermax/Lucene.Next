using Lucene.Document;
using Lucene.Index;
using Lucene.Search.Similarities;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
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

namespace Lucene.Search;
public class TestSimilarity : LuceneTestCase
{
    public class SimpleSimilarity : ClassicSimilarity
    {
        public override float LengthNorm(int length)
        {
            return 1;
        }

        public override float Tf(float freq)
        {
            return freq;
        }

        public override float Idf(long docFreq, long docCount)
        {
            return 1.0F;
        }

        public override Explanation IdfExplain(FieldStats fieldStats, TermStats[] stats)
        {
            return Explanation.Match(1.0F, "Inexplicable");
        }
    }

    public virtual void DoTestSimilarity()
    {
        Lucene.Store.Directory store = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), store, NewIndexWriterConfig(new MockAnalyzer(Random())).SetSimilarity(new SimpleSimilarity()).SetMergePolicy(NewMergePolicy(Random(), false)));
        Lucene.Document.Document d1 = new Lucene.Document.Document();
        d1.Add(NewTextField("field", "a c", Field.Store.YES));
        Lucene.Document.Document d2 = new Lucene.Document.Document();
        d2.Add(NewTextField("field", "a c b", Field.Store.YES));
        writer.AddDocument(d1);
        writer.AddDocument(d2);
        IndexReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetSimilarity(new SimpleSimilarity());
        Term a = new Term("field", "a");
        Term b = new Term("field", "b");
        Term c = new Term("field", "c");
        AssertScore(searcher, new TermQuery(b), 1.0F);
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(new TermQuery(a), BooleanClause.Occur.SHOULD);
        bq.Add(new TermQuery(b), BooleanClause.Occur.SHOULD);
        // System.out.println(bq.toString("field"));
        searcher.Search(bq.Build(), new AnonymousCollectorManager());
        PhraseQuery pq = new PhraseQuery(a.Field(), a.Bytes(), c.Bytes());
        // System.out.println(pq.toString("field"));
        AssertScore(searcher, pq, 1.0F);
        pq = new PhraseQuery(2, a.Field(), a.Bytes(), b.Bytes());
        // System.out.println(pq.toString("field"));
        AssertScore(searcher, pq, 0.5F);
        reader.Dispose();
        store.Dispose();
    }

    private sealed class AnonymousScoreAssertingCollector : ScoreAssertingCollector
    {
        private int @base = 0;
        public override void Collect(int doc)
        {
            // System.out.println("Doc=" + doc + " score=" + score);
            AssertEquals((float)(doc) + @base + 1, scorer.Score(), 0);
        }

        protected override void DoSetNextReader(LeafReaderContext context)
        {
            @base = context.docBase;
        }
    }

    private sealed class AnonymousCollectorManager : CollectorManager<SimpleCollector, DummyVoid>
    {
        public SimpleCollector NewCollector()
        {
            return new AnonymousScoreAssertingCollector();
        }

        public DummyVoid Reduce(ICollection<SimpleCollector> collectors)
        {
            return null;
        }
    }

    public virtual void TestSimilarityTermDocNoTf()
    {
        Lucene.Store.Directory store = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), store, NewIndexWriterConfig(new MockAnalyzer(Random())).SetSimilarity(new SimpleSimilarity()).SetMergePolicy(NewMergePolicy(Random(), false)));
        FieldType fieldType = new FieldType(TextField.TYPE_STORED);
        fieldType.SetIndexOptions(IndexOptions.DOCS_AND_CUSTOM_FREQS);
        Lucene.Document.Document d1 = new Lucene.Document.Document();
        d1.Add(new Lucene.Document.Field("field", "a c", fieldType));
        Lucene.Document.Document d2 = new Lucene.Document.Document();
        d2.Add(new Lucene.Document.Field("field", "a c b", fieldType));
        writer.AddDocument(d1);
        writer.AddDocument(d2);
        IndexReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetSimilarity(new SimpleSimilarity());
        Term a = new Term("field", "a");
        Term b = new Term("field", "b");
        Term c = new Term("field", "c");
        // when no custom term freq is provided, default to 1
        AssertScore(searcher, new TermQuery(a), 1F);
        AssertScore(searcher, new TermQuery(b), 1F);
        AssertScore(searcher, new TermQuery(c), 1F);
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(new TermQuery(a), BooleanClause.Occur.SHOULD);
        bq.Add(new TermQuery(b), BooleanClause.Occur.SHOULD);
        // System.out.println(bq.toString("field"));
        searcher.Search(bq.Build(), new AnonymousCollectorManager1());
        reader.Dispose();
        store.Dispose();
    }

    private sealed class AnonymousScoreAssertingCollector1 : ScoreAssertingCollector
    {
        private int @base = 0;
        public override void Collect(int doc)
        {
            // System.out.println("Doc=" + doc + " score=" + scorer.score());
            AssertEquals(scores[@base + doc], scorer.Score(), 0);
        }

        protected override void DoSetNextReader(LeafReaderContext context)
        {
            @base = context.docBase;
        }

        private readonly // score is the sum(1) for each matching term in the doc
        int[] scores;
        public AnonymousScoreAssertingCollector1(// score is the sum(1) for each matching term in the doc
        int[] scores)
        {
            this.scores = scores;
        }
    }

    private sealed class AnonymousCollectorManager1 : CollectorManager<SimpleCollector, DummyVoid>
    {
        public SimpleCollector NewCollector()
        {
            // score is the sum(1) for each matching term in the doc
            int[] scores = new[]
            {
                1,
                2
            };
            return new AnonymousScoreAssertingCollector1(scores);
        }

        public DummyVoid Reduce(ICollection<SimpleCollector> collectors)
        {
            return null;
        }
    }

    public virtual void TestTermDocSimilarity()
    {
        using (Lucene.Store.Directory store = NewDirectory())
        {
            Func<ICharSequence, int> termFreq = ((term) => term.ToString() switch
            {
                "a" => 17,
                "b" => int.MaxValue,
                "d" => int.MaxValue,
                _ => 1
            });
            RandomIndexWriter writer = new RandomIndexWriter(Random(), store, NewIndexWriterConfig(new MockAnalyzer(Random(), termFreq)).SetSimilarity(new SimpleSimilarity()).SetMergePolicy(NewMergePolicy(Random(), false)));
            FieldType type = new FieldType(TextField.TYPE_STORED);
            type.SetIndexOptions(IndexOptions.DOCS_AND_CUSTOM_FREQS);
            Lucene.Document.Document d1 = new Lucene.Document.Document();
            d1.Add(new Lucene.Document.Field("field", "a c", type));
            Lucene.Document.Document d2 = new Lucene.Document.Document();
            d2.Add(new Lucene.Document.Field("field", "a c b d", type));
            writer.AddDocument(d1);
            writer.AddDocument(d2);
            using (IndexReader reader = writer.GetReader())
            {
                writer.Dispose();
                IndexSearcher searcher = NewSearcher(reader);
                searcher.SetSimilarity(new SimpleSimilarity());
                Term a = new Term("field", "a");
                Term b = new Term("field", "b");
                Term c = new Term("field", "c");
                Term d = new Term("field", "d");
                AssertScore(searcher, new TermQuery(a), 17F);
                AssertScore(searcher, new TermQuery(b), int.MaxValue);
                AssertScore(searcher, new TermQuery(c), 1F);
                BooleanQuery.Builder bq = new BooleanQuery.Builder();
                bq.Add(new TermQuery(a), BooleanClause.Occur.SHOULD);
                bq.Add(new TermQuery(b), BooleanClause.Occur.SHOULD);
                // BooleanScorer takes the sum of scores of disjunctive terms
                // but loss of floating precision means MAX_VALUE + 17 == MAX_VALUE.
                AssertResults(searcher, bq.Build(), new float[] { 17F, (float)(int.MaxValue) });
                bq = new BooleanQuery.Builder();
                bq.Add(new TermQuery(b), BooleanClause.Occur.SHOULD);
                bq.Add(new TermQuery(d), BooleanClause.Occur.SHOULD);
                // here we see we can sum max int value twice; there are no problems with overflow
                AssertResults(searcher, bq.Build(), new float[] { -1, 2 * (float)(int.MaxValue) });
            }
        }
    }

    private static void AssertResults(IndexSearcher searcher, Query query, float[] scores)
    {
        CollectorManager<SimpleCollector, int> collector = new AnonymousCollectorManager2(scores);
        int expectedCount = 0;
        foreach (float score in scores)
        {
            if (score >= 0)
            {
                expectedCount++;
            }
        }

        int count = searcher.Search(query, collector);
        AssertEquals(expectedCount, count);
    }

    private sealed class AnonymousScoreAssertingCollector2 : ScoreAssertingCollector
    {
        private readonly float[] scores;
        private readonly LongAdder count;
        private int @base = 0;
        public AnonymousScoreAssertingCollector2(float[] scores, LongAdder count)
        {
            this.scores = scores;
            this.count = count;
        }

        public override void Collect(int doc)
        {
            // System.out.println("Doc=" + doc + " score=" + scorer.score());
            AssertEquals(scores[doc + @base], scorer.Score(), 0);
            count.Increment();
        }

        protected override void DoSetNextReader(LeafReaderContext context)
        {
            @base = context.docBase;
        }
    }

    private sealed class AnonymousCollectorManager2 : CollectorManager<SimpleCollector, int>
    {
        private readonly float[] scores;
        internal readonly LongAdder count = new LongAdder();
        public AnonymousCollectorManager2(float[] scores)
        {
            this.scores = scores;
        }

        public SimpleCollector NewCollector()
        {
            return new AnonymousScoreAssertingCollector2(scores, count);
        }

        public int Reduce(ICollection<SimpleCollector> collectors)
        {
            return count.IntValue();
        }
    }

    private static void AssertScore(IndexSearcher searcher, Query query, float score)
    {
        searcher.Search(query, new AnonymousCollectorManager3(score));
    }

    private sealed class AnonymousScoreAssertingCollector3 : ScoreAssertingCollector
    {
        private float score;

        public AnonymousScoreAssertingCollector3(float score)
        {
            this.score = score;
        }

        public override void Collect(int doc)
        {
            // System.out.println("Doc=" + doc + " score=" + score);
            AssertEquals(score, scorer.Score(), 0);
        }
    }

    private sealed class AnonymousCollectorManager3 : CollectorManager<SimpleCollector, DummyVoid>
    {
        private float score;

        public AnonymousCollectorManager3(float score)
        {
            this.score = score;
        }

        public SimpleCollector NewCollector()
        {
            return new AnonymousScoreAssertingCollector3(score);
        }

        public DummyVoid Reduce(ICollection<SimpleCollector> collectors)
        {
            return null;
        }
    }

    private abstract class ScoreAssertingCollector : SimpleCollector
    {
        internal Scorable scorer;
        public override void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
        }

        public override ScoreMode ScoreMode()
        {
            return Lucene.Search.ScoreMode.COMPLETE;
        }
    }
}