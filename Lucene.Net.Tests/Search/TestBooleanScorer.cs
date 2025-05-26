using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Search.BooleanClause;
using static Org.Apache.Lucene.Search.Weight;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Search;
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

namespace Org.Apache.Lucene.Search;
public class TestBooleanScorer : LuceneTestCase
{
    private static readonly string FIELD = "category";
    public virtual void TestMethod()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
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
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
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
                    Debug.Fail("min==0");
                collector.SetScorer(new Score());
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

        public override bool Equals(object obj)
        {
            return this == obj;
        }

        public override int GetHashCode()
        {
            return System.IdentityHashCode(this);
        }
    }

    /// <summary>
    /// Make sure BooleanScorer can embed another BooleanScorer.
    /// </summary>
    public virtual void TestEmbeddedBooleanScorer()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("foo", "bar", Store.NO));
        w.AddDocument(doc);
        IndexReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        // so that weights are not wrapped
        searcher.SetQueryCache(null);
        LeafReaderContext ctx = reader.Leaves()[0];
        Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.SHOULD).Add(new TermQuery(new Term("missing_field", "baz")), Occur.SHOULD).Build();
        // no scores -> term scorer
        Weight weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE_NO_SCORES, 1);
        ScorerSupplier ss = weight.ScorerSupplier(ctx);
        BulkScorer scorer = ((BooleanScorerSupplier)(ss)).BooleanScorer();
        // term scorer
        AssertTrue(scorer is DefaultBulkScorer);
        // scores -> term scorer too
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "baz")), Occur.SHOULD).Build();
        weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE, 1);
        ss = weight.ScorerSupplier(ctx);
        scorer = ((BooleanScorerSupplier)(ss)).BooleanScorer();
        // term scorer
        AssertTrue(scorer is DefaultBulkScorer);
        w.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestOptimizeProhibitedClauses()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("foo", "bar", Store.NO));
        doc.Add(new StringField("foo", "baz", Store.NO));
        w.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("foo", "baz", Store.NO));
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
        AssertTrue(scorer is ReqExclBulkScorer);
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "baz")), Occur.SHOULD).Add(new MatchAllDocsQuery(), Occur.SHOULD).Add(new TermQuery(new Term("foo", "bar")), Occur.MUST_NOT).Build();
        weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE, 1);
        ss = weight.ScorerSupplier(ctx);
        scorer = ((BooleanScorerSupplier)(ss)).BooleanScorer();
        AssertTrue(scorer is ReqExclBulkScorer);
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "baz")), Occur.MUST).Add(new TermQuery(new Term("foo", "bar")), Occur.MUST_NOT).Build();
        weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE, 1);
        ss = weight.ScorerSupplier(ctx);
        scorer = ((BooleanScorerSupplier)(ss)).BooleanScorer();
        AssertTrue(scorer is ReqExclBulkScorer);
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "baz")), Occur.FILTER).Add(new TermQuery(new Term("foo", "bar")), Occur.MUST_NOT).Build();
        weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE, 1);
        ss = weight.ScorerSupplier(ctx);
        scorer = ((BooleanScorerSupplier)(ss)).BooleanScorer();
        AssertTrue(scorer is ReqExclBulkScorer);
        w.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestSparseClauseOptimization()
    {
        // When some windows have only one scorer that can match, the scorer will
        // directly call the collector in this window
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document emptyDoc = new Org.Apache.Lucene.Document.Document();
        int numDocs = AtLeast(10);
        int numEmptyDocs = AtLeast(200);
        for (int d = 0; d < numDocs; ++d)
        {
            for (int i = numEmptyDocs; i >= 0; --i)
            {
                w.AddDocument(emptyDoc);
            }

            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            foreach (string value in DummyArrays.AsList("foo", "bar", "baz"))
            {
                if (Random().NextBoolean())
                {
                    doc.Add(new StringField("field", value, Store.NO));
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("foo", "bar", Store.NO));
        doc.Add(new StringField("foo", "bat", Store.NO));
        doc.Add(new StringField("foo", "baz", Store.NO));
        w.AddDocument(doc);
        IndexReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        searcher.SetQueryCache(null);
        {
            // single filter rewrites to a constant score query
            Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.FILTER).Build();
            Query rewrite = searcher.Rewrite(query);
            AssertTrue(rewrite is BoostQuery);
            AssertTrue(((BoostQuery)(rewrite)).GetQuery() is ConstantScoreQuery);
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
            foreach (ScoreMode scoreMode in ScoreMode.Values())
            {
                Weight weight = searcher.CreateWeight(rewrite, scoreMode, 1F);
                Scorer scorer = weight.Scorer(reader.Leaves()[0]);
                if (scoreMode == ScoreMode.TOP_SCORES)
                {
                    AssertTrue(scorer is ConstantScoreScorer);
                }
                else
                {
                    AssertFalse(scorer is ConstantScoreScorer);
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
            foreach (ScoreMode scoreMode in ScoreMode.Values())
            {
                Weight weight = searcher.CreateWeight(rewrite, scoreMode, 1F);
                Scorer scorer = weight.Scorer(reader.Leaves()[0]);
                AssertFalse(scorer is ConstantScoreScorer);
            }
        }

        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }
}