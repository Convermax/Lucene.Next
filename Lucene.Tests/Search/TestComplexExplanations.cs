using Lucene.Index;
using Lucene.Search.Similarities;
using Lucene.Tests.Search;

namespace Lucene.Search;

public class TestComplexExplanations : BaseExplanationTestCase
{
    public TestComplexExplanations()
    {
        // TODO: switch to BM25?
        searcher.SetSimilarity(new ClassicSimilarity());
    }

    public override void Dispose()
    {
        searcher.SetSimilarity(IndexSearcher.GetDefaultSimilarity());
        base.Dispose();
    }

    public virtual void TestT3()
    {
        TermQuery query = new TermQuery(new Term(FieldName, "w1"));
        Bqtest(new BoostQuery(query, 0), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestMA3()
    {
        Query q = MatchAllDocsQuery.Instance;
        Bqtest(new BoostQuery(q, 0), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestFQ5()
    {
        TermQuery query = new TermQuery(new Term(FieldName, "xx"));
        Query filtered = new BooleanQuery.Builder().Add(new BoostQuery(query, 0), Occur.Must).Add(MatchTheseItems(new int[] { 1, 3 }), Occur.Filter).Build();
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
        query.Add(new TermQuery(new Term(FieldName, "yy")), Occur.Should);
        TermQuery boostedQuery = new TermQuery(new Term(FieldName, "w5"));
        query.Add(new BoostQuery(boostedQuery, 100), Occur.Should);
        TermQuery xxBoostedQuery = new TermQuery(new Term(FieldName, "xx"));
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(Arrays.AsList<Query>(query.Build(), new BoostQuery(xxBoostedQuery, 0)), 0.5F);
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
        query.Add(new TermQuery(new Term(FieldName, "w1")), Occur.Should);
        TermQuery boostedQuery = new TermQuery(new Term(FieldName, "w2"));
        query.Add(new BoostQuery(boostedQuery, 0), Occur.Should);
        Qtest(query.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ13()
    {
        // NOTE: using qtest not bqtest
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FieldName, "w1")), Occur.Should);
        TermQuery boostedQuery = new TermQuery(new Term(FieldName, "w5"));
        query.Add(new BoostQuery(boostedQuery, 0), Occur.MustNot);
        Qtest(query.Build(), new int[] { 1, 2, 3 });
    }

    public virtual void TestBQ18()
    {
        // NOTE: using qtest not bqtest
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        TermQuery boostedQuery = new TermQuery(new Term(FieldName, "w1"));
        query.Add(new BoostQuery(boostedQuery, 0), Occur.Must);
        query.Add(new TermQuery(new Term(FieldName, "w2")), Occur.Should);
        Qtest(query.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ21()
    {
        BooleanQuery.Builder builder = new BooleanQuery.Builder();
        builder.Add(new TermQuery(new Term(FieldName, "w1")), Occur.Must);
        builder.Add(new TermQuery(new Term(FieldName, "w2")), Occur.Should);
        Query query = builder.Build();
        Bqtest(new BoostQuery(query, 0), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ22()
    {
        BooleanQuery.Builder builder = new BooleanQuery.Builder();
        TermQuery boostedQuery = new TermQuery(new Term(FieldName, "w1"));
        builder.Add(new BoostQuery(boostedQuery, 0), Occur.Must);
        builder.Add(new TermQuery(new Term(FieldName, "w2")), Occur.Should);
        BooleanQuery query = builder.Build();
        Bqtest(new BoostQuery(query, 0), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestExplainFailingOptionalClauses()
    {
        // minShouldMatch not satisfied, show failing SHOULD.
        BooleanQuery msm = new BooleanQuery.Builder().Add(new TermQuery(new Term(FieldName, "w1")), Occur.Should).Add(new TermQuery(new Term(FieldName, "xx")), Occur.Should).Add(new TermQuery(new Term(FieldName, "zz")), Occur.Should).SetMinimumNumberShouldMatch(2).Build();
        string msmExpl = searcher.Explain(msm, 0).ToString();
        AssertTrue(msmExpl.Contains("Failure to match minimum number of optional clauses: 2, matched: 1"));
        AssertTrue(msmExpl.Contains("no match on optional clause (field:xx)"));
        AssertTrue(msmExpl.Contains("no match on optional clause (field:zz)"));
        AssertFalse(msmExpl.Contains("no match on optional clause (field:w1)"));
        // nothing matches in disjunction, show failing SHOULD.
        BooleanQuery disj = new BooleanQuery.Builder().Add(new TermQuery(new Term(FieldName, "xx")), Occur.Should).Add(new TermQuery(new Term(FieldName, "zz")), Occur.Should).Build();
        string disjExpl = searcher.Explain(disj, 0).ToString();
        AssertTrue(disjExpl.Contains("no match on optional clause (field:xx)"));
        AssertTrue(disjExpl.Contains("no match on optional clause (field:zz)"));
        // MUST clause fails, failing SHOULD are not shown.
        BooleanQuery mustFail = new BooleanQuery.Builder().Add(new TermQuery(new Term(FieldName, "missing")), Occur.Must).Add(new TermQuery(new Term(FieldName, "xx")), Occur.Should).Build();
        AssertFalse(searcher.Explain(mustFail, 0).ToString().Contains("no match on optional clause"));
    }
}
