using Lucene.Index;
using Lucene.Tests.Search;

namespace Lucene.Search;

public class TestApproximationSearchEquivalence : SearchEquivalenceTestBase
{
    public virtual void TestConjunction()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        TermQuery q1 = new TermQuery(t1);
        TermQuery q2 = new TermQuery(t2);
        BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
        bq1.Add(q1, Occur.Must);
        bq1.Add(q2, Occur.Must);
        BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
        bq2.Add(new RandomApproximationQuery(q1, Random()), Occur.Must);
        bq2.Add(new RandomApproximationQuery(q2, Random()), Occur.Must);
        AssertSameScores(bq1.Build(), bq2.Build());
    }

    public virtual void TestNestedConjunction()
    {
        Term t1 = RandomTerm();
        Term t2;
        do
        {
            t2 = RandomTerm();
        }
        while (t1.Equals(t2));
        Term t3 = RandomTerm();
        TermQuery q1 = new TermQuery(t1);
        TermQuery q2 = new TermQuery(t2);
        TermQuery q3 = new TermQuery(t3);
        BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
        bq1.Add(q1, Occur.Must);
        bq1.Add(q2, Occur.Must);
        BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
        bq2.Add(bq1.Build(), Occur.Must);
        bq2.Add(q3, Occur.Must);
        BooleanQuery.Builder bq3 = new BooleanQuery.Builder();
        bq3.Add(new RandomApproximationQuery(q1, Random()), Occur.Must);
        bq3.Add(new RandomApproximationQuery(q2, Random()), Occur.Must);
        BooleanQuery.Builder bq4 = new BooleanQuery.Builder();
        bq4.Add(bq3.Build(), Occur.Must);
        bq4.Add(q3, Occur.Must);
        AssertSameScores(bq2.Build(), bq4.Build());
    }

    public virtual void TestDisjunction()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        TermQuery q1 = new TermQuery(t1);
        TermQuery q2 = new TermQuery(t2);
        BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
        bq1.Add(q1, Occur.Should);
        bq1.Add(q2, Occur.Should);
        BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
        bq2.Add(new RandomApproximationQuery(q1, Random()), Occur.Should);
        bq2.Add(new RandomApproximationQuery(q2, Random()), Occur.Should);
        AssertSameScores(bq1.Build(), bq2.Build());
    }

    public virtual void TestNestedDisjunction()
    {
        Term t1 = RandomTerm();
        Term t2;
        do
        {
            t2 = RandomTerm();
        }
        while (t1.Equals(t2));
        Term t3 = RandomTerm();
        TermQuery q1 = new TermQuery(t1);
        TermQuery q2 = new TermQuery(t2);
        TermQuery q3 = new TermQuery(t3);
        BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
        bq1.Add(q1, Occur.Should);
        bq1.Add(q2, Occur.Should);
        BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
        bq2.Add(bq1.Build(), Occur.Should);
        bq2.Add(q3, Occur.Should);
        BooleanQuery.Builder bq3 = new BooleanQuery.Builder();
        bq3.Add(new RandomApproximationQuery(q1, Random()), Occur.Should);
        bq3.Add(new RandomApproximationQuery(q2, Random()), Occur.Should);
        BooleanQuery.Builder bq4 = new BooleanQuery.Builder();
        bq4.Add(bq3.Build(), Occur.Should);
        bq4.Add(q3, Occur.Should);
        AssertSameScores(bq2.Build(), bq4.Build());
    }

    public virtual void TestDisjunctionInConjunction()
    {
        Term t1 = RandomTerm();
        Term t2;
        do
        {
            t2 = RandomTerm();
        }
        while (t1.Equals(t2));
        Term t3 = RandomTerm();
        TermQuery q1 = new TermQuery(t1);
        TermQuery q2 = new TermQuery(t2);
        TermQuery q3 = new TermQuery(t3);
        BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
        bq1.Add(q1, Occur.Should);
        bq1.Add(q2, Occur.Should);
        BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
        bq2.Add(bq1.Build(), Occur.Must);
        bq2.Add(q3, Occur.Must);
        BooleanQuery.Builder bq3 = new BooleanQuery.Builder();
        bq3.Add(new RandomApproximationQuery(q1, Random()), Occur.Should);
        bq3.Add(new RandomApproximationQuery(q2, Random()), Occur.Should);
        BooleanQuery.Builder bq4 = new BooleanQuery.Builder();
        bq4.Add(bq3.Build(), Occur.Must);
        bq4.Add(q3, Occur.Must);
        AssertSameScores(bq2.Build(), bq4.Build());
    }

    public virtual void TestConjunctionInDisjunction()
    {
        Term t1 = RandomTerm();
        Term t2;
        do
        {
            t2 = RandomTerm();
        }
        while (t1.Equals(t2));
        Term t3 = RandomTerm();
        TermQuery q1 = new TermQuery(t1);
        TermQuery q2 = new TermQuery(t2);
        TermQuery q3 = new TermQuery(t3);
        BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
        bq1.Add(q1, Occur.Must);
        bq1.Add(q2, Occur.Must);
        BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
        bq2.Add(bq1.Build(), Occur.Should);
        bq2.Add(q3, Occur.Should);
        BooleanQuery.Builder bq3 = new BooleanQuery.Builder();
        bq3.Add(new RandomApproximationQuery(q1, Random()), Occur.Must);
        bq3.Add(new RandomApproximationQuery(q2, Random()), Occur.Must);
        BooleanQuery.Builder bq4 = new BooleanQuery.Builder();
        bq4.Add(bq3.Build(), Occur.Should);
        bq4.Add(q3, Occur.Should);
        AssertSameScores(bq2.Build(), bq4.Build());
    }

    public virtual void TestConstantScore()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        TermQuery q1 = new TermQuery(t1);
        TermQuery q2 = new TermQuery(t2);
        BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
        bq1.Add(new ConstantScoreQuery(q1), Occur.Must);
        bq1.Add(new ConstantScoreQuery(q2), Occur.Must);
        BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
        bq2.Add(new ConstantScoreQuery(new RandomApproximationQuery(q1, Random())), Occur.Must);
        bq2.Add(new ConstantScoreQuery(new RandomApproximationQuery(q2, Random())), Occur.Must);
        AssertSameScores(bq1.Build(), bq2.Build());
    }

    public virtual void TestExclusion()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        TermQuery q1 = new TermQuery(t1);
        TermQuery q2 = new TermQuery(t2);
        BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
        bq1.Add(q1, Occur.Must);
        bq1.Add(q2, Occur.MustNot);
        BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
        bq2.Add(new RandomApproximationQuery(q1, Random()), Occur.Must);
        bq2.Add(new RandomApproximationQuery(q2, Random()), Occur.MustNot);
        AssertSameScores(bq1.Build(), bq2.Build());
    }

    public virtual void TestNestedExclusion()
    {
        Term t1 = RandomTerm();
        Term t2;
        do
        {
            t2 = RandomTerm();
        }
        while (t1.Equals(t2));
        Term t3 = RandomTerm();
        TermQuery q1 = new TermQuery(t1);
        TermQuery q2 = new TermQuery(t2);
        TermQuery q3 = new TermQuery(t3);
        BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
        bq1.Add(q1, Occur.Must);
        bq1.Add(q2, Occur.MustNot);
        BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
        bq2.Add(bq1.Build(), Occur.Must);
        bq2.Add(q3, Occur.Must);
        // Both req and excl have approximations
        BooleanQuery.Builder bq3 = new BooleanQuery.Builder();
        bq3.Add(new RandomApproximationQuery(q1, Random()), Occur.Must);
        bq3.Add(new RandomApproximationQuery(q2, Random()), Occur.MustNot);
        BooleanQuery.Builder bq4 = new BooleanQuery.Builder();
        bq4.Add(bq3.Build(), Occur.Must);
        bq4.Add(q3, Occur.Must);
        AssertSameScores(bq2.Build(), bq4.Build());
        // Only req has an approximation
        bq3 = new BooleanQuery.Builder();
        bq3.Add(new RandomApproximationQuery(q1, Random()), Occur.Must);
        bq3.Add(q2, Occur.MustNot);
        bq4 = new BooleanQuery.Builder();
        bq4.Add(bq3.Build(), Occur.Must);
        bq4.Add(q3, Occur.Must);
        AssertSameScores(bq2.Build(), bq4.Build());
        // Only excl has an approximation
        bq3 = new BooleanQuery.Builder();
        bq3.Add(q1, Occur.Must);
        bq3.Add(new RandomApproximationQuery(q2, Random()), Occur.MustNot);
        bq4 = new BooleanQuery.Builder();
        bq4.Add(bq3.Build(), Occur.Must);
        bq4.Add(q3, Occur.Must);
        AssertSameScores(bq2.Build(), bq4.Build());
    }

    public virtual void TestReqOpt()
    {
        Term t1 = RandomTerm();
        Term t2;
        do
        {
            t2 = RandomTerm();
        }
        while (t1.Equals(t2));
        Term t3 = RandomTerm();
        TermQuery q1 = new TermQuery(t1);
        TermQuery q2 = new TermQuery(t2);
        TermQuery q3 = new TermQuery(t3);
        BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
        bq1.Add(q1, Occur.Must);
        bq1.Add(q2, Occur.Should);
        BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
        bq2.Add(bq1.Build(), Occur.Must);
        bq2.Add(q3, Occur.Must);
        BooleanQuery.Builder bq3 = new BooleanQuery.Builder();
        bq3.Add(new RandomApproximationQuery(q1, Random()), Occur.Must);
        bq3.Add(new RandomApproximationQuery(q2, Random()), Occur.Should);
        BooleanQuery.Builder bq4 = new BooleanQuery.Builder();
        bq4.Add(bq3.Build(), Occur.Must);
        bq4.Add(q3, Occur.Must);
        AssertSameScores(bq2.Build(), bq4.Build());
    }
}
