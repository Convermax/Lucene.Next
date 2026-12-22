using Lucene.Document;
using static Lucene.Document.Field;
using Lucene.Index;
using static Lucene.Search.BooleanClause;
using static Lucene.Search.Weight;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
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

using static System.MatcherAssert.Matchers;
namespace Lucene.Search;
public class TestBooleanScorer : LuceneTestCase
{
    private static readonly string FIELD = "category";
    public virtual void TestMethod()
    {
        Lucene.Store.Directory directory = NewDirectory();
        string[] values = new string[]
        {
            "1",
            "2",
            "3",
            "4"
        };
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        for (int i = 0; i < values.Length; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewStringField(FIELD, values[i], Field.Store.YES));
            writer.AddDocument(doc);
        }

        IndexReader ir = writer.GetReader();
        writer.Dispose();
        BooleanQuery.Builder booleanQuery1 = new BooleanQuery.Builder();
        booleanQuery1.Add(new TermQuery(new Term(FIELD, "1")), BooleanClause.Occur.SHOULD);
        booleanQuery1.Add(new TermQuery(new Term(FIELD, "2")), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(booleanQuery1.Build(), BooleanClause.Occur.MUST);
        query.Add(new TermQuery(new Term(FIELD, "9")), BooleanClause.Occur.MUST_NOT);
        IndexSearcher indexSearcher = NewSearcher(ir);
        ScoreDoc[] hits = indexSearcher.Search(query.Build(), 1000).scoreDocs;
        AssertEquals("Number of matched documents", 2, hits.Length);
        ir.Dispose();
        directory.Dispose();
    }

    /// <summary>
    /// Throws UOE if Weight.scorer is called
    /// </summary>
    private class CrazyMustUseBulkScorerQuery : Query
    {
        public override string ToString(string field)
        {
            return "MustUseBulkScorerQuery";
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return new AnonymousWeight(this);
        }

        private sealed class AnonymousBulkScorer : BulkScorer
        {
            public override int Score(LeafCollector collector, Bits acceptDocs, int min, int max)
            {
                if (!(min == 0))
                    throw new InvalidOperationException("min==0");
                collector.SetScorer(new SimpleScorable());
                collector.Collect(0);
                return DocIdSetIterator.NO_MORE_DOCS;
            }

            public override long Cost()
            {
                return 1;
            }
        }

        private sealed class AnonymousScorerSupplier : ScorerSupplier
        {
            public override Scorer Get(long leadCost)
            {
                throw new NotSupportedException();
            }

            public override long Cost()
            {
                throw new NotSupportedException();
            }

            public override BulkScorer BulkScorer()
            {
                return new AnonymousBulkScorer();
            }
        }

        private sealed class AnonymousWeight : Weight
        {
            public AnonymousWeight(Query query) : base(query)
            {
            }

            public override Explanation Explain(LeafReaderContext context, int doc)
            {
                throw new NotSupportedException();
            }

            public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
            {
                return new AnonymousScorerSupplier();
            }

            public override bool IsCacheable(LeafReaderContext ctx)
            {
                return false;
            }
        }

        public override void Visit(QueryVisitor visitor)
        {
        }

        public override bool Equals(Query obj)
        {
            return this == obj;
        }

        public override int GetHashCode()
        {
            return DummySystem.IdentityHashCode(this);
        }
    }

    /// <summary>
    /// Make sure BooleanScorer can embed another BooleanScorer.
    /// </summary>
    public virtual void TestEmbeddedBooleanScorer()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("field", "doctors are people who prescribe medicines of which they know little, to cure diseases of which they know less, in human beings of whom they know nothing", Field.Store.NO));
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher s = new IndexSearcher(r);
        BooleanQuery.Builder q1 = new BooleanQuery.Builder();
        q1.Add(new TermQuery(new Term("field", "little")), BooleanClause.Occur.SHOULD);
        q1.Add(new TermQuery(new Term("field", "diseases")), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder q2 = new BooleanQuery.Builder();
        q2.Add(q1.Build(), BooleanClause.Occur.SHOULD);
        q2.Add(new CrazyMustUseBulkScorerQuery(), BooleanClause.Occur.SHOULD);
        AssertEquals(1, s.Count(q2.Build()));
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestOptimizeTopLevelClauseOrNull()
    {
        // When there is a single non-null scorer, this scorer should be used
        // directly
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("foo", "bar", Field.Store.NO));
        w.AddDocument(doc);
        IndexReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        // so that weights are not wrapped
        searcher.SetQueryCache(null);
        LeafReaderContext ctx = reader.Leaves()[0];
        Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.SHOULD).Add(new TermQuery(new Term("missing_field", "baz")), Occur.SHOULD).Build();
        // no scores -> constant-score term scorer
        Weight weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE_NO_SCORES, 1);
        ScorerSupplier ss = weight.ScorerSupplier(ctx);
        BulkScorer scorer = ((BooleanScorerSupplier)(ss)).BooleanScorer();
        // term scorer
        AssertThat(scorer, InstanceOf(typeof(ConstantScoreBulkScorer)));
        // scores -> term scorer too
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "baz")), Occur.SHOULD).Build();
        weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE, 1);
        ss = weight.ScorerSupplier(ctx);
        scorer = ((BooleanScorerSupplier)(ss)).BooleanScorer();
        // term scorer
        AssertThat(scorer, InstanceOf(typeof(BatchScoreBulkScorer)));
        w.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestConstantScoreScorerSupplierUsesIntoBitSet()
    {
        int[] docs = new[]
        {
            1,
            2,
            4097,
            5000,
            8195
        };
        CountingDocIdSetIterator iterator = new CountingDocIdSetIterator(docs);
        FixedBitSet liveDocs = new FixedBitSet(9000);
        liveDocs.Set(0, 9000);
        liveDocs.Clear(2);
        liveDocs.Clear(4097);
        liveDocs.Clear(5000);
        int[] collected = new int[docs.Length];
        int[] count = new int[1];
        LeafCollector collector = new AnonymousLeafCollector(docs, collected, count);
        BulkScorer bulkScorer = ConstantScoreScorerSupplier.FromIterator(iterator, 1F, ScoreMode.COMPLETE_NO_SCORES, 9000).BulkScorer();
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, bulkScorer.Score(collector, liveDocs, 0, 9000));
        AssertArrayEquals(new int[] { 1, 8195 }, DummyArrays.CopyOf(collected, count[0]));
        AssertEquals(3, iterator.intoBitSetCalls);
    }

    private sealed class AnonymousLeafCollector : LeafCollector
    {
        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            Fail("ConstantScoreBulkScorer should collect via DocIdStream");
        }

        public void Collect(DocIdStream stream)
        {
            int[] buffer = new int[docs.Length];
            for (int size = stream.IntoArray(buffer); size != 0; size = stream.IntoArray(buffer))
            {
                Array.Copy(buffer, 0, collected, count[0], size);
                count[0] += size;
            }
        }

        private readonly int[] docs;
        private readonly int[] collected;
        private readonly int[] count;
        public AnonymousLeafCollector(int[] docs, int[] collected, int[] count)
        {
            this.docs = docs;
            this.collected = collected;
            this.count = count;
        }
    }

    public virtual void TestConstantScoreBulkScorerRejectsScoreModeThatNeedsScores()
    {
        ExpectThrows(typeof(ArgumentException), (() => new ConstantScoreBulkScorer(1F, ScoreMode.COMPLETE, new CountingDocIdSetIterator(new int[] { 1 }))));
    }

    public virtual void TestConstantScoreScorerSupplierBulkCollectsTwoPhaseWithMatcher()
    {
        int[] docs = new[]
        {
            1,
            2,
            3
        };
        CountingDocIdSetIterator approximation = new CountingDocIdSetIterator(docs);
        DocIdSetIterator iterator = TwoPhaseIterator.AsDocIdSetIterator(new AnonymousTwoPhaseIterator(approximation));
        int[] collected = new int[docs.Length];
        int[] count = new int[1];
        LeafCollector collector = new AnonymousLeafCollector1(collected, count);
        // A no-score two-phase iterator is bulk-collected through ConstantScoreBulkScorer; its matcher
        // is preserved because TwoPhaseIterator#intoBitSet confirms matches() while loading the window.
        BulkScorer bulkScorer = ConstantScoreScorerSupplier.FromIterator(iterator, 1F, ScoreMode.COMPLETE_NO_SCORES, 9000).BulkScorer();
        AssertThat(bulkScorer, InstanceOf(typeof(ConstantScoreBulkScorer)));
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, bulkScorer.Score(collector, null, 0, 9000));
        // doc 2 is excluded by matches(), so the matcher is honored even via the bulk path.
        AssertArrayEquals(new int[] { 1, 3 }, DummyArrays.CopyOf(collected, count[0]));
        // Confirmation runs through matches(), not the approximation's own bulk intoBitSet.
        AssertEquals(0, approximation.intoBitSetCalls);
    }

    private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
    {
        public AnonymousTwoPhaseIterator(DocIdSetIterator approximation) : base(approximation)
        {
        }

        public override bool Matches()
        {
            return approximation.DocID() != 2;
        }

        public override float MatchCost()
        {
            return 1F;
        }
    }

    private sealed class AnonymousLeafCollector1 : LeafCollector
    {
        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            collected[count[0]++] = doc;
        }

        public void Collect(DocIdStream stream)
        {
            stream.ForEach(((doc) => collected[count[0]++] = doc));
        }

        private readonly int[] collected;
        private readonly int[] count;
        public AnonymousLeafCollector1(int[] collected, int[] count)
        {
            this.collected = collected;
            this.count = count;
        }
    }

    public virtual void TestDefaultBulkScorerDoesNotUseDocIdStreamForTopScores()
    {
        AssertDefaultBulkScorerDoesNotUseDocIdStreamForScores(ScoreMode.TOP_SCORES);
    }

    public virtual void TestDefaultBulkScorerDoesNotUseDocIdStreamWhenScoresAreNeeded()
    {
        AssertDefaultBulkScorerDoesNotUseDocIdStreamForScores(ScoreMode.COMPLETE);
    }

    private static void AssertDefaultBulkScorerDoesNotUseDocIdStreamForScores(ScoreMode scoreMode)
    {
        int[] docs = new[]
        {
            1,
            2,
            4097
        };
        CountingDocIdSetIterator iterator = new CountingDocIdSetIterator(docs);
        Scorer scorer = new ConstantScoreScorer(1F, scoreMode, iterator);
        int[] collected = new int[docs.Length];
        int[] count = new int[1];
        LeafCollector collector = new AnonymousLeafCollector2(collected, count, scoreMode);
        BulkScorer bulkScorer = new DefaultBulkScorer(scorer);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, bulkScorer.Score(collector, null, 0, 9000));
        AssertArrayEquals(docs, DummyArrays.CopyOf(collected, count[0]));
        AssertEquals(0, iterator.intoBitSetCalls);
    }

    private sealed class AnonymousLeafCollector2 : LeafCollector
    {
        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            collected[count[0]++] = doc;
        }

        public void Collect(DocIdStream stream)
        {
            Fail("ScoreMode " + scoreMode + " must preserve per-doc collection");
        }

        private readonly int[] collected;
        private readonly int[] count;
        private readonly ScoreMode scoreMode;
        public AnonymousLeafCollector2(int[] collected, int[] count, ScoreMode scoreMode)
        {
            this.collected = collected;
            this.count = count;
            this.scoreMode = scoreMode;
        }
    }

    private class CountingDocIdSetIterator : DocIdSetIterator
    {
        private readonly int[] docs;
        private int index = -1;
        private int doc = -1;
        internal int intoBitSetCalls;
        internal CountingDocIdSetIterator(int[] docs)
        {
            this.docs = docs;
        }

        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            if (++index == docs.Length)
            {
                return doc = NO_MORE_DOCS;
            }

            return doc = docs[index];
        }

        public override int Advance(int target)
        {
            do
            {
                NextDoc();
            }
            while (doc < target);
            return doc;
        }

        public override long Cost()
        {
            return docs.Length;
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            intoBitSetCalls++;
            while (doc < upTo)
            {
                bitSet.Set(doc - offset);
                NextDoc();
            }
        }
    }

    public virtual void TestOptimizeProhibitedClauses()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("foo", "bar", Field.Store.NO));
        doc.Add(new StringField("foo", "baz", Field.Store.NO));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("foo", "baz", Field.Store.NO));
        w.AddDocument(doc);
        w.ForceMerge(1);
        IndexReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        // so that weights are not wrapped
        searcher.SetQueryCache(null);
        LeafReaderContext ctx = reader.Leaves()[0];
        Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "baz")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "bar")), Occur.MUST_NOT).Build();
        Weight weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE, 1);
        ScorerSupplier ss = weight.ScorerSupplier(ctx);
        BulkScorer scorer = ((BooleanScorerSupplier)(ss)).BooleanScorer();
        AssertThat(scorer, InstanceOf(typeof(ReqExclBulkScorer)));
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "baz")), Occur.SHOULD).Add(MatchAllDocsQuery.INSTANCE, Occur.SHOULD).Add(new TermQuery(new Term("foo", "bar")), Occur.MUST_NOT).Build();
        weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE, 1);
        ss = weight.ScorerSupplier(ctx);
        scorer = ((BooleanScorerSupplier)(ss)).BooleanScorer();
        AssertThat(scorer, InstanceOf(typeof(ReqExclBulkScorer)));
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "baz")), Occur.MUST).Add(new TermQuery(new Term("foo", "bar")), Occur.MUST_NOT).Build();
        weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE, 1);
        ss = weight.ScorerSupplier(ctx);
        scorer = ((BooleanScorerSupplier)(ss)).BooleanScorer();
        AssertThat(scorer, InstanceOf(typeof(ReqExclBulkScorer)));
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "baz")), Occur.FILTER).Add(new TermQuery(new Term("foo", "bar")), Occur.MUST_NOT).Build();
        weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE, 1);
        ss = weight.ScorerSupplier(ctx);
        scorer = ((BooleanScorerSupplier)(ss)).BooleanScorer();
        AssertThat(scorer, InstanceOf(typeof(ReqExclBulkScorer)));
        w.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestSparseClauseOptimization()
    {
        // When some windows have only one scorer that can match, the scorer will
        // directly call the collector in this window
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document emptyDoc = new Lucene.Document.Document();
        int numDocs = AtLeast(10);
        int numEmptyDocs = AtLeast(200);
        for (int d = 0; d < numDocs; ++d)
        {
            for (int i = numEmptyDocs; i >= 0; --i)
            {
                w.AddDocument(emptyDoc);
            }

            Lucene.Document.Document doc = new Lucene.Document.Document();
            foreach (string value in DummyArrays.AsList("foo", "bar", "baz"))
            {
                if (Random().NextBoolean())
                {
                    doc.Add(new StringField("field", value, Field.Store.NO));
                }
            }
        }

        numEmptyDocs = AtLeast(200);
        for (int i = numEmptyDocs; i >= 0; --i)
        {
            w.AddDocument(emptyDoc);
        }

        if (Random().NextBoolean())
        {
            w.ForceMerge(1);
        }

        IndexReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        Query query = new BooleanQuery.Builder().Add(new BoostQuery(new TermQuery(new Term("field", "foo")), 3), Occur.SHOULD).Add(new BoostQuery(new TermQuery(new Term("field", "bar")), 3), Occur.SHOULD).Add(new BoostQuery(new TermQuery(new Term("field", "baz")), 3), Occur.SHOULD).Build();
        // duel BS1 vs. BS2
        QueryUtils.Check(Random(), query, searcher);
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestFilterConstantScore()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("foo", "bar", Field.Store.NO));
        doc.Add(new StringField("foo", "bat", Field.Store.NO));
        doc.Add(new StringField("foo", "baz", Field.Store.NO));
        w.AddDocument(doc);
        IndexReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        searcher.SetQueryCache(null);
        {
            // single filter rewrites to a constant score query
            Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.FILTER).Build();
            Query rewrite = searcher.Rewrite(query);
            AssertThat(rewrite, InstanceOf(typeof(BoostQuery)));
            AssertThat(((BoostQuery)(rewrite)).GetQuery(), InstanceOf(typeof(ConstantScoreQuery)));
        }

        Query[] queries = new Query[]
        {
            new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.FILTER).Add(new TermQuery(new Term("foo", "baz")), Occur.FILTER).Build(),
            new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "baz")), Occur.FILTER).Add(new TermQuery(new Term("foo", "arf")), Occur.SHOULD).Build(),
            new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "baz")), Occur.FILTER).Add(new TermQuery(new Term("foo", "baz")), Occur.FILTER).Add(new TermQuery(new Term("foo", "arf")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "arw")), Occur.SHOULD).Build()
        };
        foreach (Query query in queries)
        {
            Query rewrite = searcher.Rewrite(query);
            foreach (ScoreMode scoreMode in Enum.GetValues<ScoreMode>())
            {
                Weight weight = searcher.CreateWeight(rewrite, scoreMode, 1F);
                Scorer scorer = weight.Scorer(reader.Leaves()[0]);
                if (scoreMode == ScoreMode.TOP_SCORES)
                {
                    AssertThat(scorer, InstanceOf(typeof(ConstantScoreScorer)));
                }
                else
                {
                    AssertThat(scorer, Not(InstanceOf(typeof(ConstantScoreScorer))));
                }
            }
        }

        queries = new Query[]
        {
            new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.FILTER).Add(new TermQuery(new Term("foo", "baz")), Occur.SHOULD).Build(),
            new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.FILTER).Add(new TermQuery(new Term("foo", "baz")), Occur.MUST).Add(new TermQuery(new Term("foo", "arf")), Occur.SHOULD).Build(),
            new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.FILTER).Add(new TermQuery(new Term("foo", "baz")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "arf")), Occur.MUST).Build()
        };
        foreach (Query query in queries)
        {
            Query rewrite = searcher.Rewrite(query);
            foreach (ScoreMode scoreMode in Enum.GetValues<ScoreMode>())
            {
                Weight weight = searcher.CreateWeight(rewrite, scoreMode, 1F);
                Scorer scorer = weight.Scorer(reader.Leaves()[0]);
                AssertThat(scorer, Not(InstanceOf(typeof(ConstantScoreScorer))));
            }
        }

        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestCollectNoThresholdWhenOnlyFilter()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        FieldType fieldType = new FieldType();
        fieldType.SetIndexOptions(IndexOptions.DOCS);
        for (int i = 0; i < 50; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new Lucene.Document.Field("foo", "bar" + (i % 2), fieldType));
            doc.Add(new LongPoint("field", i % 4));
            w.AddDocument(doc);
        }

        IndexReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        searcher.SetQueryCache(null);
        TermQuery termQuery = new TermQuery(new Term("foo", "bar0"));
        BooleanQuery.Builder builder = new BooleanQuery.Builder();
        builder.Add(termQuery, BooleanClause.Occur.FILTER);
        Query indexQuery = LongPoint.NewRangeQuery("field", 1, long.MaxValue);
        builder.Add(indexQuery, BooleanClause.Occur.FILTER);
        int totalHitsThreshold = 7;
        TopScoreDocCollectorManager topScoreDocCollectorManager = new TopScoreDocCollectorManager(3, null, totalHitsThreshold);
        TopDocs topDocs = searcher.Search(builder.Build(), topScoreDocCollectorManager);
        AssertEquals(totalHitsThreshold + 1, topDocs.totalHits.value);
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Make sure a SHOULD-only BooleanQuery with TOP_SCORES and minShouldMatch > 1 is dispatched to
    /// WandScorer
    /// </summary>
    public virtual void TestTopScoresWithMinShouldMatchFallsBackToWand()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        for (int i = 0; i < 100; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StringField("foo", "bar", Field.Store.NO));
            doc.Add(new StringField("foo", "baz", Field.Store.NO));
            doc.Add(new StringField("foo", "qux", Field.Store.NO));
            w.AddDocument(doc);
        }

        IndexReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        // so that weights are not wrapped
        searcher.SetQueryCache(null);
        LeafReaderContext ctx = reader.Leaves()[0];
        Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "baz")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "qux")), Occur.SHOULD).SetMinimumNumberShouldMatch(2).Build();
        Weight weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.TOP_SCORES, 1);
        ScorerSupplier ss = weight.ScorerSupplier(ctx);
        AssertNull("TOP_SCORES + minShouldMatch > 1 must skip BooleanScorer and fall back to BS2/WAND", ((BooleanScorerSupplier)(ss)).BooleanScorer());
        // Sanity: bulkScorer() itself returns a non-null BS2 (DefaultBulkScorer
        // wrapping WANDScorer).
        AssertTrue(ss.BulkScorer() is DefaultBulkScorer);
        // Non-TOP_SCORES with minShouldMatch > 1 still uses BooleanScorer when
        // matches are dense.
        weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE, 1);
        ss = weight.ScorerSupplier(ctx);
        AssertTrue("COMPLETE + minShouldMatch > 1 (dense) should still use BooleanScorer", ((BooleanScorerSupplier)(ss)).BooleanScorer() is BooleanScorer);
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }
}