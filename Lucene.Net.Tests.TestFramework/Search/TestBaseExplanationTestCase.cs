using Lucene.Index;
using Lucene.Search;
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

namespace Lucene.Tests.Search;
public class TestBaseExplanationTestCase : BaseExplanationTestCase
{
    public virtual void TestQueryNoMatchWhenExpected()
    {
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            Qtest(new TermQuery(new Term(FIELD, "BOGUS")), new int[] { 3 });
        }));
    }

    public virtual void TestQueryMatchWhenNotExpected()
    {
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            Qtest(new TermQuery(new Term(FIELD, "w1")), new int[] { 0, 1 });
        }));
    }

    public virtual void TestIncorrectExplainScores()
    {
        // sanity check what a real TermQuery matches
        Qtest(new TermQuery(new Term(FIELD, "zz")), new int[] { 1, 3 });
        // ensure when the Explanations are broken, we get an error about those matches
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            Qtest(new BrokenExplainTermQuery(new Term(FIELD, "zz"), false, true), new int[] { 1, 3 });
        }));
    }

    public virtual void TestIncorrectExplainMatches()
    {
        // sanity check what a real TermQuery matches
        Qtest(new TermQuery(new Term(FIELD, "zz")), new int[] { 1, 3 });
        // ensure when the Explanations are broken, we get an error about the non matches
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            CheckHits.CheckNoMatchExplanations(new BrokenExplainTermQuery(new Term(FIELD, "zz"), true, false), FIELD, searcher, new int[] { 1, 3 });
        }));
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
            BrokenExplainTermQuery q = (BrokenExplainTermQuery)(this.GetQuery());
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