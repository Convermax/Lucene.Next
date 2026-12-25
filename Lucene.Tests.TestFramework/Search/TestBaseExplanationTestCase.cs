using Xunit.Sdk;
using Lucene.Index;
using Lucene.Search;

namespace Lucene.Tests.Search;

public class TestBaseExplanationTestCase : BaseExplanationTestCase
{
    public virtual void TestQueryNoMatchWhenExpected()
    {
        ExpectThrows<XunitException>(typeof(XunitException), () =>
        {
            Qtest(new TermQuery(new Term(FieldName, "BOGUS")), new int[] { 3 });
        });
    }

    public virtual void TestQueryMatchWhenNotExpected()
    {
        ExpectThrows<XunitException>(typeof(XunitException), () =>
        {
            Qtest(new TermQuery(new Term(FieldName, "w1")), new int[] { 0, 1 });
        });
    }

    public virtual void TestIncorrectExplainScores()
    {
        // sanity check what a real TermQuery matches
        Qtest(new TermQuery(new Term(FieldName, "zz")), new int[] { 1, 3 });
        // ensure when the Explanations are broken, we get an error about those matches
        ExpectThrows<XunitException>(typeof(XunitException), () =>
        {
            Qtest(new BrokenExplainTermQuery(new Term(FieldName, "zz"), false, true), new int[] { 1, 3 });
        });
    }

    public virtual void TestIncorrectExplainMatches()
    {
        // sanity check what a real TermQuery matches
        Qtest(new TermQuery(new Term(FieldName, "zz")), new int[] { 1, 3 });
        // ensure when the Explanations are broken, we get an error about the non matches
        ExpectThrows<XunitException>(typeof(XunitException), () =>
        {
            CheckHits.CheckNoMatchExplanations(new BrokenExplainTermQuery(new Term(FieldName, "zz"), true, false), FieldName, searcher, new int[] { 1, 3 });
        });
    }

    public sealed class BrokenExplainTermQuery : TermQuery
    {
        public readonly bool toggleExplainMatch;
        public readonly bool breakExplainScores;
        public BrokenExplainTermQuery(Term t, bool toggleExplainMatch, bool breakExplainScores) : base(t)
        {
            this.toggleExplainMatch = toggleExplainMatch;
            this.breakExplainScores = breakExplainScores;
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return new BrokenExplainWeight(this, base.CreateWeight(searcher, scoreMode, boost));
        }
    }

    public sealed class BrokenExplainWeight : FilterWeight
    {
        public BrokenExplainWeight(BrokenExplainTermQuery q, Weight @in) : base(q, @in)
        {
        }

        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            BrokenExplainTermQuery q = (BrokenExplainTermQuery)this.GetQuery();
            Explanation result = @in.Explain(context, doc);
            if (result.IsMatch())
            {
                if (q.breakExplainScores)
                {
                    result = Explanation.Match(-1F * result.GetValue().DoubleValue(), "Broken Explanation Score", result);
                }

                if (q.toggleExplainMatch)
                {
                    result = Explanation.NoMatch("Broken Explanation Matching", result);
                }
            }
            else
            {
                if (q.toggleExplainMatch)
                {
                    result = Explanation.Match(-42.0F, "Broken Explanation Matching", result);
                }
            }

            return result;
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            var scorer = @in.Scorer(context);
            if (scorer == null)
            {
                return null;
            }

            return new DefaultScorerSupplier(scorer);
        }
    }
}
