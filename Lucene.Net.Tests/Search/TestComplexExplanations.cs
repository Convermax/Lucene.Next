using Lucene.Index;
using static Lucene.Search.BooleanClause;
using Lucene.Search.Similarities;
using Lucene.Tests.Search;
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
public class TestComplexExplanations : BaseExplanationTestCase
{
    public override void SetUp()
    {
        base.SetUp();
        // TODO: switch to BM25?
        searcher.SetSimilarity(new ClassicSimilarity());
    }

    public override void TearDown()
    {
        searcher.SetSimilarity(IndexSearcher.GetDefaultSimilarity());
        base.TearDown();
    }

    public virtual void TestT3()
    {
        TermQuery query = new TermQuery(new Term(FIELD, "w1"));
        Bqtest(new BoostQuery(query, 0), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestMA3()
    {
        Query q = MatchAllDocsQuery.INSTANCE;
        Bqtest(new BoostQuery(q, 0), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestFQ5()
    {
        TermQuery query = new TermQuery(new Term(FIELD, "xx"));
        Query filtered = new BooleanQuery.Builder().Add(new BoostQuery(query, 0), Occur.MUST).Add(MatchTheseItems(new int[] { 1, 3 }), Occur.FILTER).Build();
        Bqtest(filtered, new int[] { 3 });
    }

    public virtual void TestCSQ4()
    {
        Query q = new ConstantScoreQuery(MatchTheseItems(new int[] { 3 }));
        Bqtest(new BoostQuery(q, 0), new int[] { 3 });
    }

    public virtual void TestDMQ10()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FIELD, "yy")), Occur.SHOULD);
        TermQuery boostedQuery = new TermQuery(new Term(FIELD, "w5"));
        query.Add(new BoostQuery(boostedQuery, 100), Occur.SHOULD);
        TermQuery xxBoostedQuery = new TermQuery(new Term(FIELD, "xx"));
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(DummyArrays.AsList<Query>(query.Build(), new BoostQuery(xxBoostedQuery, 0)), 0.5F);
        Bqtest(new BoostQuery(q, 0), new int[] { 0, 2, 3 });
    }

    public virtual void TestMPQ7()
    {
        MultiPhraseQuery.Builder qb = new MultiPhraseQuery.Builder();
        qb.Add(Ta(new string[] { "w1" }));
        qb.Add(Ta(new string[] { "w2" }));
        qb.SetSlop(1);
        Bqtest(new BoostQuery(qb.Build(), 0), new int[] { 0, 1, 2 });
    }

    public virtual void TestBQ12()
    {
        // NOTE: using qtest not bqtest
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FIELD, "w1")), Occur.SHOULD);
        TermQuery boostedQuery = new TermQuery(new Term(FIELD, "w2"));
        query.Add(new BoostQuery(boostedQuery, 0), Occur.SHOULD);
        Qtest(query.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ13()
    {
        // NOTE: using qtest not bqtest
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FIELD, "w1")), Occur.SHOULD);
        TermQuery boostedQuery = new TermQuery(new Term(FIELD, "w5"));
        query.Add(new BoostQuery(boostedQuery, 0), Occur.MUST_NOT);
        Qtest(query.Build(), new int[] { 1, 2, 3 });
    }

    public virtual void TestBQ18()
    {
        // NOTE: using qtest not bqtest
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        TermQuery boostedQuery = new TermQuery(new Term(FIELD, "w1"));
        query.Add(new BoostQuery(boostedQuery, 0), Occur.MUST);
        query.Add(new TermQuery(new Term(FIELD, "w2")), Occur.SHOULD);
        Qtest(query.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ21()
    {
        BooleanQuery.Builder builder = new BooleanQuery.Builder();
        builder.Add(new TermQuery(new Term(FIELD, "w1")), Occur.MUST);
        builder.Add(new TermQuery(new Term(FIELD, "w2")), Occur.SHOULD);
        Query query = builder.Build();
        Bqtest(new BoostQuery(query, 0), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ22()
    {
        BooleanQuery.Builder builder = new BooleanQuery.Builder();
        TermQuery boostedQuery = new TermQuery(new Term(FIELD, "w1"));
        builder.Add(new BoostQuery(boostedQuery, 0), Occur.MUST);
        builder.Add(new TermQuery(new Term(FIELD, "w2")), Occur.SHOULD);
        BooleanQuery query = builder.Build();
        Bqtest(new BoostQuery(query, 0), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestExplainFailingOptionalClauses()
    {
        // minShouldMatch not satisfied, show failing SHOULD.
        BooleanQuery msm = new BooleanQuery.Builder().Add(new TermQuery(new Term(FIELD, "w1")), Occur.SHOULD).Add(new TermQuery(new Term(FIELD, "xx")), Occur.SHOULD).Add(new TermQuery(new Term(FIELD, "zz")), Occur.SHOULD).SetMinimumNumberShouldMatch(2).Build();
        string msmExpl = searcher.Explain(msm, 0).ToString();
        AssertTrue(msmExpl.Contains("Failure to match minimum number of optional clauses: 2, matched: 1"));
        AssertTrue(msmExpl.Contains("no match on optional clause (field:xx)"));
        AssertTrue(msmExpl.Contains("no match on optional clause (field:zz)"));
        AssertFalse(msmExpl.Contains("no match on optional clause (field:w1)"));
        // nothing matches in disjunction, show failing SHOULD.
        BooleanQuery disj = new BooleanQuery.Builder().Add(new TermQuery(new Term(FIELD, "xx")), Occur.SHOULD).Add(new TermQuery(new Term(FIELD, "zz")), Occur.SHOULD).Build();
        string disjExpl = searcher.Explain(disj, 0).ToString();
        AssertTrue(disjExpl.Contains("no match on optional clause (field:xx)"));
        AssertTrue(disjExpl.Contains("no match on optional clause (field:zz)"));
        // MUST clause fails, failing SHOULD are not shown.
        BooleanQuery mustFail = new BooleanQuery.Builder().Add(new TermQuery(new Term(FIELD, "missing")), Occur.MUST).Add(new TermQuery(new Term(FIELD, "xx")), Occur.SHOULD).Build();
        AssertFalse(searcher.Explain(mustFail, 0).ToString().Contains("no match on optional clause"));
    }
}