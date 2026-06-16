using Lucene.Index;
using Lucene.Search;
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

namespace Lucene.Queries.Function;
public class TestFunctionScoreExplanations : BaseExplanationTestCase
{
    public virtual void TestOneTerm()
    {
        Query q = new TermQuery(new Term(FIELD, "w1"));
        FunctionScoreQuery fsq = new FunctionScoreQuery(q, DoubleValuesSource.Constant(5));
        Qtest(fsq, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBoost()
    {
        Query q = new TermQuery(new Term(FIELD, "w1"));
        FunctionScoreQuery csq = new FunctionScoreQuery(q, DoubleValuesSource.Constant(5));
        Qtest(new BoostQuery(csq, 4), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestTopLevelBoost()
    {
        Query q = new TermQuery(new Term(FIELD, "w1"));
        FunctionScoreQuery csq = new FunctionScoreQuery(q, DoubleValuesSource.Constant(5));
        BooleanQuery.Builder bqB = new BooleanQuery.Builder();
        bqB.Add(MatchAllDocsQuery.INSTANCE, BooleanClause.Occur.MUST);
        bqB.Add(csq, BooleanClause.Occur.MUST);
        BooleanQuery bq = bqB.Build();
        Qtest(new BoostQuery(bq, 6), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestExplanationsIncludingScore()
    {
        Query q = new TermQuery(new Term(FIELD, "w1"));
        FunctionScoreQuery fsq = new FunctionScoreQuery(q, DoubleValuesSource.SCORES);
        Qtest(fsq, new int[] { 0, 1, 2, 3 });
        Explanation e1 = searcher.Explain(q, 0);
        Explanation e = searcher.Explain(fsq, 0);
        AssertEquals(e.GetValue(), e1.GetValue());
        AssertEquals(e.GetDetails()[0], e1);
    }

    public virtual void TestSubExplanations()
    {
        Query query = new FunctionScoreQuery(MatchAllDocsQuery.INSTANCE, DoubleValuesSource.Constant(5));
        IndexSearcher searcher = NewSearcher(BaseExplanationTestCase.searcher.GetIndexReader());
        searcher.SetSimilarity(new BM25Similarity());
        Explanation expl = searcher.Explain(query, 0);
        Explanation subExpl = expl.GetDetails()[0];
        AssertEquals("constant(5.0)", subExpl.GetDescription());
        AssertEquals(0, subExpl.GetDetails().Length);
        query = new BoostQuery(query, 2);
        expl = searcher.Explain(query, 0);
        AssertEquals(2, expl.GetDetails().Length);
        // function
        AssertEquals(5F, expl.GetDetails()[1].GetValue().DoubleValue(), 0F);
        // boost
        AssertEquals("boost", expl.GetDetails()[0].GetDescription());
        AssertEquals(2F, expl.GetDetails()[0].GetValue().DoubleValue(), 0F);
        // in order to have a queryNorm != 1
        searcher.SetSimilarity(new ClassicSimilarity());
        expl = searcher.Explain(query, 0);
        AssertEquals(2, expl.GetDetails().Length);
        // function
        AssertEquals(5F, expl.GetDetails()[1].GetValue().DoubleValue(), 0F);
        // boost
        AssertEquals("boost", expl.GetDetails()[0].GetDescription());
        AssertEquals(2F, expl.GetDetails()[0].GetValue().DoubleValue(), 0F);
    }
}