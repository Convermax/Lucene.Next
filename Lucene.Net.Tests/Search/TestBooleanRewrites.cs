using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Search.BooleanClause;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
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
public class TestBooleanRewrites : LuceneTestCase
{
    public virtual void TestOneClauseRewriteOptimization()
    {
        string FIELD = "content";
        string VALUE = "foo";
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        (new RandomIndexWriter(Random(), dir)).Dispose();
        IndexReader r = DirectoryReader.Open(dir);
        TermQuery expected = new TermQuery(new Term(FIELD, VALUE));
        int numLayers = AtLeast(3);
        Query actual = new TermQuery(new Term(FIELD, VALUE));
        for (int i = 0; i < numLayers; i++)
        {
            BooleanQuery.Builder bq = new BooleanQuery.Builder();
            bq.Add(actual, Random().NextBoolean() ? BooleanClause.Occur.SHOULD : BooleanClause.Occur.MUST);
            actual = bq.Build();
        }

        AssertEquals(numLayers + ": " + actual.ToString(), expected, new IndexSearcher(r).Rewrite(actual));
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestSingleFilterClause()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field f = NewTextField("field", "a", Field.Store.NO);
        doc.Add(f);
        w.AddDocument(doc);
        w.Commit();
        Org.Apache.Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        BooleanQuery.Builder query1 = new BooleanQuery.Builder();
        query1.Add(new TermQuery(new Term("field", "a")), Occur.FILTER);
        // Single clauses rewrite to a term query
        Query rewritten1 = query1.Build().Rewrite(searcher);
        AssertTrue(rewritten1 is BoostQuery);
        AssertEquals(0F, ((BoostQuery)(rewritten1)).GetBoost(), 0F);
        // When there are two clauses, we cannot rewrite, but if one of them creates
        // a null scorer we will end up with a single filter scorer and will need to
        // make sure to set score=0
        BooleanQuery.Builder query2 = new BooleanQuery.Builder();
        query2.Add(new TermQuery(new Term("field", "a")), Occur.FILTER);
        query2.Add(new TermQuery(new Term("missing_field", "b")), Occur.SHOULD);
        Weight weight = searcher.CreateWeight(searcher.Rewrite(query2.Build()), ScoreMode.COMPLETE, 1);
        Scorer scorer = weight.Scorer(reader.Leaves()[0]);
        AssertEquals(0, scorer.GetEnumerator().NextDoc());
        AssertTrue(scorer.GetType().GetName(), scorer is FilterScorer);
        AssertEquals(0F, scorer.Score(), 0F);
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestSingleMustMatchAll()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        BooleanQuery bq = new BooleanQuery.Builder().Add(new MatchAllDocsQuery(), Occur.MUST).Add(new TermQuery(new Term("foo", "bar")), Occur.FILTER).Build();
        AssertEquals(new ConstantScoreQuery(new TermQuery(new Term("foo", "bar"))), searcher.Rewrite(bq));
        bq = new BooleanQuery.Builder().Add(new BoostQuery(new MatchAllDocsQuery(), 42), Occur.MUST).Add(new TermQuery(new Term("foo", "bar")), Occur.FILTER).Build();
        AssertEquals(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "bar"))), 42), searcher.Rewrite(bq));
        bq = new BooleanQuery.Builder().Add(new MatchAllDocsQuery(), Occur.MUST).Add(new MatchAllDocsQuery(), Occur.FILTER).Build();
        AssertEquals(new MatchAllDocsQuery(), searcher.Rewrite(bq));
        bq = new BooleanQuery.Builder().Add(new BoostQuery(new MatchAllDocsQuery(), 42), Occur.MUST).Add(new MatchAllDocsQuery(), Occur.FILTER).Build();
        AssertEquals(new BoostQuery(new MatchAllDocsQuery(), 42), searcher.Rewrite(bq));
        bq = new BooleanQuery.Builder().Add(new MatchAllDocsQuery(), Occur.MUST).Add(new TermQuery(new Term("foo", "bar")), Occur.MUST_NOT).Build();
        AssertEquals(bq, searcher.Rewrite(bq));
        bq = new BooleanQuery.Builder().Add(new MatchAllDocsQuery(), Occur.MUST).Add(new MatchAllDocsQuery(), Occur.FILTER).Build();
        AssertEquals(new MatchAllDocsQuery(), searcher.Rewrite(bq));
        bq = new BooleanQuery.Builder().Add(new MatchAllDocsQuery(), Occur.MUST).Add(new TermQuery(new Term("foo", "bar")), Occur.FILTER).Add(new TermQuery(new Term("foo", "baz")), Occur.FILTER).Build();
        Query expected = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.FILTER).Add(new TermQuery(new Term("foo", "baz")), Occur.FILTER).Build();
        AssertEquals(new ConstantScoreQuery(expected), searcher.Rewrite(bq));
        bq = new BooleanQuery.Builder().Add(new MatchAllDocsQuery(), Occur.MUST).Add(new TermQuery(new Term("foo", "bar")), Occur.FILTER).Add(new TermQuery(new Term("foo", "baz")), Occur.MUST_NOT).Build();
        expected = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.FILTER).Add(new TermQuery(new Term("foo", "baz")), Occur.MUST_NOT).Build();
        AssertEquals(new ConstantScoreQuery(expected), searcher.Rewrite(bq));
        bq = new BooleanQuery.Builder().Add(new MatchAllDocsQuery(), Occur.MUST).Add(new TermQuery(new Term("foo", "bar")), Occur.SHOULD).Build();
        AssertEquals(bq, searcher.Rewrite(bq));
    }

    public virtual void TestSingleMustMatchAllWithShouldClauses()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        BooleanQuery bq = new BooleanQuery.Builder().Add(new MatchAllDocsQuery(), Occur.MUST).Add(new TermQuery(new Term("foo", "bar")), Occur.FILTER).Add(new TermQuery(new Term("foo", "baz")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "quux")), Occur.SHOULD).Build();
        BooleanQuery expected = new BooleanQuery.Builder().Add(new ConstantScoreQuery(new TermQuery(new Term("foo", "bar"))), Occur.MUST).Add(new TermQuery(new Term("foo", "baz")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "quux")), Occur.SHOULD).Build();
        AssertEquals(expected, searcher.Rewrite(bq));
    }

    public virtual void TestDeduplicateMustAndFilter()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        BooleanQuery bq = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.MUST).Add(new TermQuery(new Term("foo", "bar")), Occur.FILTER).Build();
        AssertEquals(new TermQuery(new Term("foo", "bar")), searcher.Rewrite(bq));
        bq = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.MUST).Add(new TermQuery(new Term("foo", "bar")), Occur.FILTER).Add(new TermQuery(new Term("foo", "baz")), Occur.FILTER).Build();
        BooleanQuery expected = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.MUST).Add(new TermQuery(new Term("foo", "baz")), Occur.FILTER).Build();
        AssertEquals(expected, searcher.Rewrite(bq));
    }

    // Duplicate Should and Filter query is converted to Must (with minShouldMatch -1)
    public virtual void TestConvertShouldAndFilterToMust()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        // no minShouldMatch
        BooleanQuery bq = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "bar")), Occur.FILTER).Build();
        AssertEquals(new TermQuery(new Term("foo", "bar")), searcher.Rewrite(bq));
        // minShouldMatch is set to -1
        bq = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "bar")), Occur.FILTER).Add(new TermQuery(new Term("foo", "baz")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "quz")), Occur.SHOULD).SetMinimumNumberShouldMatch(2).Build();
        BooleanQuery expected = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.MUST).Add(new TermQuery(new Term("foo", "baz")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "quz")), Occur.SHOULD).SetMinimumNumberShouldMatch(1).Build();
        AssertEquals(expected, searcher.Rewrite(bq));
    }

    // Duplicate Must or Filter with MustNot returns no match
    public virtual void TestDuplicateMustOrFilterWithMustNot()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        // Test Must with MustNot
        BooleanQuery bq = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.MUST).Add(new TermQuery(new Term("foo", "baz")), Occur.MUST).Add(new TermQuery(new Term("foo", "bad")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "bar")), Occur.MUST_NOT).Build();
        AssertEquals(new MatchNoDocsQuery(), searcher.Rewrite(bq));
        // Test Filter with MustNot
        BooleanQuery bq2 = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.FILTER).Add(new TermQuery(new Term("foo", "baz")), Occur.MUST).Add(new TermQuery(new Term("foo", "bad")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "bar")), Occur.MUST_NOT).Build();
        AssertEquals(new MatchNoDocsQuery(), searcher.Rewrite(bq2));
    }

    // MatchAllQuery as MUST_NOT clause cannot return anything
    public virtual void TestMatchAllMustNot()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        // Test Must with MatchAll MustNot
        BooleanQuery bq = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.MUST).Add(new TermQuery(new Term("foo", "baz")), Occur.FILTER).Add(new TermQuery(new Term("foo", "bad")), Occur.SHOULD).Add(new MatchAllDocsQuery(), Occur.MUST_NOT).Build();
        AssertEquals(new MatchNoDocsQuery(), searcher.Rewrite(bq));
        // Test Must with MatchAll MustNot and other MustNot
        BooleanQuery bq2 = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.MUST).Add(new TermQuery(new Term("foo", "baz")), Occur.FILTER).Add(new TermQuery(new Term("foo", "bad")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "bor")), Occur.MUST_NOT).Add(new MatchAllDocsQuery(), Occur.MUST_NOT).Build();
        AssertEquals(new MatchNoDocsQuery(), searcher.Rewrite(bq2));
    }

    public virtual void TestDeeplyNestedBooleanRewriteShouldClauses()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        Func<int, TermQuery> termQueryFunction = ((i) => new TermQuery(new Term("layer[" + i + "]", "foo")));
        int depth = TestUtil.NextInt(Random(), 10, 30);
        TestRewriteQuery rewriteQueryExpected = new TestRewriteQuery();
        TestRewriteQuery rewriteQuery = new TestRewriteQuery();
        Query expectedQuery = new BooleanQuery.Builder().Add(rewriteQueryExpected, Occur.FILTER).Build();
        Query deepBuilder = new BooleanQuery.Builder().Add(rewriteQuery, Occur.SHOULD).SetMinimumNumberShouldMatch(1).Build();
        for (int i = depth; i > 0; i--)
        {
            TermQuery tq = termQueryFunction.Apply(i);
            BooleanQuery.Builder bq = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(2).Add(tq, Occur.SHOULD).Add(deepBuilder, Occur.SHOULD);
            deepBuilder = bq.Build();
            BooleanQuery.Builder expectedBq = new BooleanQuery.Builder().Add(tq, Occur.FILTER);
            if (i == depth)
            {
                expectedBq.Add(rewriteQuery, Occur.FILTER);
            }
            else
            {
                expectedBq.Add(expectedQuery, Occur.FILTER);
            }

            expectedQuery = expectedBq.Build();
        }

        BooleanQuery bq = new BooleanQuery.Builder().Add(deepBuilder, Occur.FILTER).Build();
        expectedQuery = new BoostQuery(new ConstantScoreQuery(expectedQuery), 0.0F);
        Query rewritten = searcher.Rewrite(bq);
        AssertEquals(expectedQuery, rewritten);
        // the SHOULD clauses cause more rewrites because they incrementally change to `MUST` and then
        // `FILTER`
        AssertEquals("Depth=" + depth, depth + 1, rewriteQuery.numRewrites);
    }

    public virtual void TestDeeplyNestedBooleanRewrite()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        Func<int, TermQuery> termQueryFunction = ((i) => new TermQuery(new Term("layer[" + i + "]", "foo")));
        int depth = TestUtil.NextInt(Random(), 10, 30);
        TestRewriteQuery rewriteQueryExpected = new TestRewriteQuery();
        TestRewriteQuery rewriteQuery = new TestRewriteQuery();
        Query expectedQuery = new BooleanQuery.Builder().Add(rewriteQueryExpected, Occur.FILTER).Build();
        Query deepBuilder = new BooleanQuery.Builder().Add(rewriteQuery, Occur.MUST).Build();
        for (int i = depth; i > 0; i--)
        {
            TermQuery tq = termQueryFunction.Apply(i);
            BooleanQuery.Builder bq = new BooleanQuery.Builder().Add(tq, Occur.MUST).Add(deepBuilder, Occur.MUST);
            deepBuilder = bq.Build();
            BooleanQuery.Builder expectedBq = new BooleanQuery.Builder().Add(tq, Occur.FILTER);
            if (i == depth)
            {
                expectedBq.Add(rewriteQuery, Occur.FILTER);
            }
            else
            {
                expectedBq.Add(expectedQuery, Occur.FILTER);
            }

            expectedQuery = expectedBq.Build();
        }

        BooleanQuery bq = new BooleanQuery.Builder().Add(deepBuilder, Occur.FILTER).Build();
        expectedQuery = new BoostQuery(new ConstantScoreQuery(expectedQuery), 0.0F);
        Query rewritten = searcher.Rewrite(bq);
        AssertEquals(expectedQuery, rewritten);
        AssertEquals("Depth=" + depth, 1, rewriteQuery.numRewrites);
    }

    public virtual void TestRemoveMatchAllFilter()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        BooleanQuery bq = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.MUST).Add(new MatchAllDocsQuery(), Occur.FILTER).Build();
        AssertEquals(new TermQuery(new Term("foo", "bar")), searcher.Rewrite(bq));
        bq = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(Random().NextInt(5)).Add(new TermQuery(new Term("foo", "bar")), Occur.MUST).Add(new TermQuery(new Term("foo", "baz")), Occur.MUST).Add(new MatchAllDocsQuery(), Occur.FILTER).Build();
        Query expected = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(bq.GetMinimumNumberShouldMatch()).Add(new TermQuery(new Term("foo", "bar")), Occur.MUST).Add(new TermQuery(new Term("foo", "baz")), Occur.MUST).Build();
        AssertEquals(expected, searcher.Rewrite(bq));
        bq = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.FILTER).Add(new MatchAllDocsQuery(), Occur.FILTER).Build();
        expected = new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "bar"))), 0.0F);
        AssertEquals(expected, searcher.Rewrite(bq));
        bq = new BooleanQuery.Builder().Add(new MatchAllDocsQuery(), Occur.FILTER).Add(new MatchAllDocsQuery(), Occur.FILTER).Build();
        expected = new BoostQuery(new ConstantScoreQuery(new MatchAllDocsQuery()), 0.0F);
        AssertEquals(expected, searcher.Rewrite(bq));
    }

    public virtual void TestRandom()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        TextField f = new TextField("body", "a b c", Store.NO);
        doc.Add(f);
        w.AddDocument(doc);
        f.SetStringValue("");
        w.AddDocument(doc);
        f.SetStringValue("a b");
        w.AddDocument(doc);
        f.SetStringValue("b c");
        w.AddDocument(doc);
        f.SetStringValue("a");
        w.AddDocument(doc);
        f.SetStringValue("c");
        w.AddDocument(doc);
        int numRandomDocs = AtLeast(3);
        for (int i = 0; i < numRandomDocs; ++i)
        {
            int numTerms = Random().NextInt(20);
            StringBuilder text = new StringBuilder();
            for (int j = 0; j < numTerms; ++j)
            {
                text.Append((char)(('a' + Random().NextInt(4)))).Append(' ');
            }

            f.SetStringValue(text.ToString());
            w.AddDocument(doc);
        }

        IndexReader reader = w.GetReader();
        w.Dispose();
        IndexSearcher searcher1 = NewSearcher(reader);
        IndexSearcher searcher2 = new AnonymousIndexSearcher(reader);
        searcher2.SetSimilarity(searcher1.GetSimilarity());
        int iters = AtLeast(1000);
        for (int i = 0; i < iters; ++i)
        {
            Query query = RandomBooleanQuery(Random());
            TopDocs td1 = searcher1.Search(query, 100);
            TopDocs td2 = searcher2.Search(query, 100);
            AssertEquals(td1, td2);
        }

        searcher1.GetIndexReader().Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousIndexSearcher : IndexSearcher
    {
        public override Query Rewrite(Query original)
        {
            // no-op: disable rewriting
            return original;
        }
    }

    private Query RandomBooleanQuery(Random random)
    {
        int numClauses = random.NextInt(5);
        BooleanQuery.Builder b = new BooleanQuery.Builder();
        int numShoulds = 0;
        for (int i = 0; i < numClauses; ++i)
        {
            Org.Apache.Lucene.Search.BooleanClause.Occur occur = Occur.Values()[random.NextInt(Occur.Values().length)];
            if (occur == Occur.SHOULD)
            {
                numShoulds++;
            }

            Query query = RandomQuery(random);
            b.Add(query, occur);
        }

        b.SetMinimumNumberShouldMatch(Random().NextBoolean() ? 0 : TestUtil.NextInt(Random(), 0, numShoulds + 1));
        Query query = b.Build();
        if (random.NextBoolean())
        {
            query = RandomWrapper(random, query);
        }

        return query;
    }

    private Query RandomWrapper(Random random, Query query)
    {
        switch (random.NextInt(2))
        {
            case 0:
                return new BoostQuery(query, TestUtil.NextInt(random, 0, 4));
            case 1:
                return new ConstantScoreQuery(query);
            default:
                throw new InvalidOperationException();
                break;
        }
    }

    private Query RandomQuery(Random random)
    {
        if (random.NextInt(5) == 0)
        {
            return RandomWrapper(random, RandomQuery(random));
        }

        switch (Random().NextInt(6))
        {
            case 0:
                return new MatchAllDocsQuery();
            case 1:
                return new TermQuery(new Term("body", "a"));
            case 2:
                return new TermQuery(new Term("body", "b"));
            case 3:
                return new TermQuery(new Term("body", "c"));
            case 4:
                return new TermQuery(new Term("body", "d"));
            case 5:
                return RandomBooleanQuery(random);
            default:
                throw new InvalidOperationException();
                break;
        }
    }

    private void AssertEquals(TopDocs td1, TopDocs td2)
    {
        AssertEquals(td1.totalHits.Value(), td2.totalHits.Value());
        AssertEquals(td1.scoreDocs.Length, td2.scoreDocs.Length);
        Dictionary<int, float> expectedScores = DummyArrays.Stream(td1.scoreDocs).Collect(Collectors.ToMap(((sd) => sd.doc), ((sd) => sd.score)));
        HashSet<int> actualResultSet = DummyArrays.Stream(td2.scoreDocs).Map(((sd) => sd.doc)).Collect(Collectors.ToSet());
        AssertEquals("Set of matching documents differs", expectedScores.KeySet(), actualResultSet);
        foreach (ScoreDoc scoreDoc in td2.scoreDocs)
        {
            float expectedScore = expectedScores[scoreDoc.doc];
            float actualScore = scoreDoc.score;
            // error under 1%
            AssertEquals(expectedScore, actualScore, expectedScore / 100);
        }
    }

    public virtual void TestDeduplicateShouldClauses()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "bar")), Occur.SHOULD).Build();
        Query expected = new BoostQuery(new TermQuery(new Term("foo", "bar")), 2);
        AssertEquals(expected, searcher.Rewrite(query));
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.SHOULD).Add(new BoostQuery(new TermQuery(new Term("foo", "bar")), 2), Occur.SHOULD).Add(new TermQuery(new Term("foo", "quux")), Occur.SHOULD).Build();
        expected = new BooleanQuery.Builder().Add(new BoostQuery(new TermQuery(new Term("foo", "bar")), 3), Occur.SHOULD).Add(new TermQuery(new Term("foo", "quux")), Occur.SHOULD).Build();
        AssertEquals(expected, searcher.Rewrite(query));
        query = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(2).Add(new TermQuery(new Term("foo", "bar")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "bar")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "quux")), Occur.SHOULD).Build();
        expected = query;
        AssertEquals(expected, searcher.Rewrite(query));
    }

    public virtual void TestDeduplicateMustClauses()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.MUST).Add(new TermQuery(new Term("foo", "bar")), Occur.MUST).Build();
        Query expected = new BoostQuery(new TermQuery(new Term("foo", "bar")), 2);
        AssertEquals(expected, searcher.Rewrite(query));
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.MUST).Add(new BoostQuery(new TermQuery(new Term("foo", "bar")), 2), Occur.MUST).Add(new TermQuery(new Term("foo", "quux")), Occur.MUST).Build();
        expected = new BooleanQuery.Builder().Add(new BoostQuery(new TermQuery(new Term("foo", "bar")), 3), Occur.MUST).Add(new TermQuery(new Term("foo", "quux")), Occur.MUST).Build();
        AssertEquals(expected, searcher.Rewrite(query));
    }

    public virtual void TestFlattenInnerDisjunctions()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        Query inner = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "quux")), Occur.SHOULD).Build();
        Query query = new BooleanQuery.Builder().Add(inner, Occur.SHOULD).Add(new TermQuery(new Term("foo", "baz")), Occur.SHOULD).Build();
        Query expectedRewritten = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "quux")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "baz")), Occur.SHOULD).Build();
        AssertEquals(expectedRewritten, searcher.Rewrite(query));
        query = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(0).Add(inner, Occur.SHOULD).Add(new TermQuery(new Term("foo", "baz")), Occur.MUST).Build();
        expectedRewritten = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(0).Add(new TermQuery(new Term("foo", "bar")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "quux")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "baz")), Occur.MUST).Build();
        AssertEquals(expectedRewritten, searcher.Rewrite(query));
        query = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(1).Add(inner, Occur.SHOULD).Add(new TermQuery(new Term("foo", "baz")), Occur.MUST).Build();
        expectedRewritten = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(1).Add(new TermQuery(new Term("foo", "bar")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "quux")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "baz")), Occur.MUST).Build();
        AssertEquals(expectedRewritten, searcher.Rewrite(query));
        query = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(2).Add(inner, Occur.SHOULD).Add(new TermQuery(new Term("foo", "baz")), Occur.MUST).Build();
        AssertEquals(new MatchNoDocsQuery(), searcher.Rewrite(query));
        inner = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "quux")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "baz")), Occur.SHOULD).SetMinimumNumberShouldMatch(2).Build();
        query = new BooleanQuery.Builder().Add(inner, Occur.SHOULD).Add(new TermQuery(new Term("foo", "baz")), Occur.SHOULD).Build();
        AssertSame(query, searcher.Rewrite(query));
    }

    public virtual void TestDiscardShouldClauses()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        Query query1 = new ConstantScoreQuery(new BooleanQuery.Builder().Add(new TermQuery(new Term("field", "a")), Occur.MUST).Add(new TermQuery(new Term("field", "b")), Occur.SHOULD).Build());
        Query rewritten1 = new ConstantScoreQuery(new TermQuery(new Term("field", "a")));
        AssertEquals(rewritten1, searcher.Rewrite(query1));
        Query query2 = new ConstantScoreQuery(new BooleanQuery.Builder().Add(new TermQuery(new Term("field", "a")), Occur.MUST).Add(new TermQuery(new Term("field", "b")), Occur.SHOULD).Add(new TermQuery(new Term("field", "c")), Occur.FILTER).Build());
        Query rewritten2 = new ConstantScoreQuery(new BooleanQuery.Builder().Add(new TermQuery(new Term("field", "a")), Occur.FILTER).Add(new TermQuery(new Term("field", "c")), Occur.FILTER).Build());
        AssertEquals(rewritten2, searcher.Rewrite(query2));
        Query query3 = new ConstantScoreQuery(new BooleanQuery.Builder().Add(new TermQuery(new Term("field", "a")), Occur.SHOULD).Add(new TermQuery(new Term("field", "b")), Occur.SHOULD).Build());
        AssertSame(query3, searcher.Rewrite(query3));
        Query query4 = new ConstantScoreQuery(new BooleanQuery.Builder().Add(new TermQuery(new Term("field", "a")), Occur.SHOULD).Add(new TermQuery(new Term("field", "b")), Occur.MUST_NOT).Build());
        AssertSame(query4, searcher.Rewrite(query4));
        Query query5 = new ConstantScoreQuery(new BooleanQuery.Builder().SetMinimumNumberShouldMatch(1).Add(new TermQuery(new Term("field", "a")), Occur.SHOULD).Add(new TermQuery(new Term("field", "b")), Occur.SHOULD).Add(new TermQuery(new Term("field", "c")), Occur.FILTER).Build());
        AssertSame(query5, searcher.Rewrite(query5));
    }

    public virtual void TestShouldMatchNoDocsQuery()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.SHOULD).Add(new MatchNoDocsQuery(), Occur.SHOULD).Build();
        AssertEquals(new TermQuery(new Term("foo", "bar")), searcher.Rewrite(query));
    }

    public virtual void TestMustNotMatchNoDocsQuery()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.SHOULD).Add(new MatchNoDocsQuery(), Occur.MUST_NOT).Build();
        AssertEquals(new TermQuery(new Term("foo", "bar")), searcher.Rewrite(query));
    }

    public virtual void TestMustMatchNoDocsQuery()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.MUST).Add(new MatchNoDocsQuery(), Occur.MUST).Build();
        AssertEquals(new MatchNoDocsQuery(), searcher.Rewrite(query));
    }

    public virtual void TestFilterMatchNoDocsQuery()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.MUST).Add(new MatchNoDocsQuery(), Occur.FILTER).Build();
        AssertEquals(new MatchNoDocsQuery(), searcher.Rewrite(query));
    }

    public virtual void TestEmptyBoolean()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        BooleanQuery query = new BooleanQuery.Builder().Build();
        AssertEquals(new MatchNoDocsQuery(), searcher.Rewrite(query));
    }

    public virtual void TestSimplifyFilterClauses()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        BooleanQuery query1 = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.MUST).Add(new ConstantScoreQuery(new TermQuery(new Term("foo", "baz"))), Occur.FILTER).Build();
        BooleanQuery expected1 = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.MUST).Add(new TermQuery(new Term("foo", "baz")), Occur.FILTER).Build();
        AssertEquals(expected1, searcher.Rewrite(query1));
        BooleanQuery query2 = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.FILTER).Add(new ConstantScoreQuery(new TermQuery(new Term("foo", "bar"))), Occur.FILTER).Build();
        Query expected2 = new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "bar"))), 0);
        AssertEquals(expected2, searcher.Rewrite(query2));
    }

    public virtual void TestSimplifyMustNotClauses()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.MUST).Add(new ConstantScoreQuery(new TermQuery(new Term("foo", "baz"))), Occur.MUST_NOT).Build();
        BooleanQuery expected = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.MUST).Add(new TermQuery(new Term("foo", "baz")), Occur.MUST_NOT).Build();
        AssertEquals(expected, searcher.Rewrite(query));
    }

    public virtual void TestSimplifyNonScoringShouldClauses()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        Query query = new ConstantScoreQuery(new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.SHOULD).Add(new ConstantScoreQuery(new TermQuery(new Term("foo", "baz"))), Occur.SHOULD).Build());
        Query expected = new ConstantScoreQuery(new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "baz")), Occur.SHOULD).Build());
        AssertEquals(expected, searcher.Rewrite(query));
    }

    public virtual void TestShouldClausesLessThanOrEqualToMinimumNumberShouldMatch()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        // The only one SHOULD clause is MatchNoDocsQuery
        BooleanQuery query = new BooleanQuery.Builder().Add(new PhraseQuery.Builder().Build(), Occur.SHOULD).SetMinimumNumberShouldMatch(1).Build();
        AssertEquals(new MatchNoDocsQuery(), searcher.Rewrite(query));
        query = new BooleanQuery.Builder().Add(new PhraseQuery.Builder().Build(), Occur.SHOULD).SetMinimumNumberShouldMatch(0).Build();
        AssertEquals(new MatchNoDocsQuery(), searcher.Rewrite(query));
        // Meaningful SHOULD clause count is less than MinimumNumberShouldMatch
        query = new BooleanQuery.Builder().Add(new PhraseQuery.Builder().Build(), Occur.SHOULD).Add(new PhraseQuery.Builder().Add(new Term("field", "a")).Build(), Occur.SHOULD).SetMinimumNumberShouldMatch(2).Build();
        AssertEquals(new MatchNoDocsQuery(), searcher.Rewrite(query));
        // Meaningful SHOULD clause count is equal to MinimumNumberShouldMatch
        query = new BooleanQuery.Builder().Add(new PhraseQuery.Builder().Add(new Term("field", "b")).Build(), Occur.SHOULD).Add(new PhraseQuery.Builder().Add(new Term("field", "a")).Add(new Term("field", "c")).Build(), Occur.SHOULD).SetMinimumNumberShouldMatch(2).Build();
        BooleanQuery expected = new BooleanQuery.Builder().Add(new TermQuery(new Term("field", "b")), Occur.MUST).Add(new PhraseQuery.Builder().Add(new Term("field", "a")).Add(new Term("field", "c")).Build(), Occur.MUST).Build();
        AssertEquals(expected, searcher.Rewrite(query));
        // Invalid Inner query get removed after rewrite
        Query inner = new BooleanQuery.Builder().Add(new PhraseQuery.Builder().Build(), Occur.SHOULD).Add(new PhraseQuery.Builder().Add(new Term("field", "a")).Build(), Occur.SHOULD).SetMinimumNumberShouldMatch(2).Build();
        query = new BooleanQuery.Builder().Add(inner, Occur.SHOULD).Add(new PhraseQuery.Builder().Add(new Term("field", "b")).Build(), Occur.SHOULD).Add(new PhraseQuery.Builder().Add(new Term("field", "a")).Add(new Term("field", "c")).Build(), Occur.SHOULD).SetMinimumNumberShouldMatch(2).Build();
        AssertEquals(expected, searcher.Rewrite(query));
        query = new BooleanQuery.Builder().Add(inner, Occur.SHOULD).Add(new PhraseQuery.Builder().Add(new Term("field", "b")).Build(), Occur.SHOULD).SetMinimumNumberShouldMatch(2).Build();
        AssertEquals(new MatchNoDocsQuery(), searcher.Rewrite(query));
    }

    // Test query to count number of rewrites for its lifetime.
    private sealed class TestRewriteQuery : Query
    {
        private int numRewrites = 0;
        public override string ToString(string field)
        {
            return "TestRewriteQuery{rewrites=" + numRewrites + "}";
        }

        public override Query Rewrite(IndexSearcher indexSearcher)
        {
            numRewrites++;
            return this;
        }

        public override void Visit(QueryVisitor visitor)
        {
        }

        public override bool Equals(object obj)
        {
            return obj is TestRewriteQuery;
        }

        public override int GetHashCode()
        {
            return typeof(TestRewriteQuery).GetHashCode();
        }
    }
}