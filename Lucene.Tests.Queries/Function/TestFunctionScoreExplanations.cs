using Lucene.Index;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Tests.Search;

namespace Lucene.Queries.Function;

public class TestFunctionScoreExplanations : BaseExplanationTestCase
{
    public virtual void TestOneTerm()
    {
        Query q = new TermQuery(new Term(FieldName, "w1"));
        FunctionScoreQuery fsq = new FunctionScoreQuery(q, DoubleValuesSource.Constant(5));
        Qtest(fsq, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBoost()
    {
        Query q = new TermQuery(new Term(FieldName, "w1"));
        FunctionScoreQuery csq = new FunctionScoreQuery(q, DoubleValuesSource.Constant(5));
        Qtest(new BoostQuery(csq, 4), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestTopLevelBoost()
    {
        Query q = new TermQuery(new Term(FieldName, "w1"));
        FunctionScoreQuery csq = new FunctionScoreQuery(q, DoubleValuesSource.Constant(5));
        BooleanQuery.Builder bqB = new BooleanQuery.Builder();
        bqB.Add(MatchAllDocsQuery.Instance, Occur.Must);
        bqB.Add(csq, Occur.Must);
        BooleanQuery bq = bqB.Build();
        Qtest(new BoostQuery(bq, 6), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestExplanationsIncludingScore()
    {
        Query q = new TermQuery(new Term(FieldName, "w1"));
        FunctionScoreQuery fsq = new FunctionScoreQuery(q, DoubleValuesSource.Scores);
        Qtest(fsq, new int[] { 0, 1, 2, 3 });
        Explanation e1 = searcher.Explain(q, 0);
        Explanation e = searcher.Explain(fsq, 0);
        AssertEquals(e.Value, e1.Value);
        AssertEquals(e.Details[0], e1);
    }

    public virtual void TestSubExplanations()
    {
        Query query = new FunctionScoreQuery(MatchAllDocsQuery.Instance, DoubleValuesSource.Constant(5));
        IndexSearcher searcher = NewSearcher(BaseExplanationTestCase.searcher.IndexReader);
        searcher.Similarity = new BM25Similarity();
        Explanation expl = searcher.Explain(query, 0);
        Explanation subExpl = expl.Details[0];
        AssertEquals("constant(5.0)", subExpl.Description);
        AssertEquals(0, subExpl.Details.Length);
        query = new BoostQuery(query, 2);
        expl = searcher.Explain(query, 0);
        AssertEquals(2, expl.Details.Length);
        // function
        AssertEquals(5F, expl.Details[1].Value.DoubleValue, 0F);
        // boost
        AssertEquals("boost", expl.Details[0].Description);
        AssertEquals(2F, expl.Details[0].Value.DoubleValue, 0F);
        // in order to have a queryNorm != 1
        searcher.Similarity = new ClassicSimilarity();
        expl = searcher.Explain(query, 0);
        AssertEquals(2, expl.Details.Length);
        // function
        AssertEquals(5F, expl.Details[1].Value.DoubleValue, 0F);
        // boost
        AssertEquals("boost", expl.Details[0].Description);
        AssertEquals(2F, expl.Details[0].Value.DoubleValue, 0F);
    }
}
