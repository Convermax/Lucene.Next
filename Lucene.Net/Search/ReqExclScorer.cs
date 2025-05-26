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
internal class ReqExclScorer : Scorer
{
    private readonly Scorer reqScorer;
    // approximations of the scorers, or the scorers themselves if they don't support approximations
    private readonly DocIdSetIterator reqApproximation;
    private readonly DocIdSetIterator exclApproximation;
    // two-phase views of the scorers, or null if they do not support approximations
    private readonly TwoPhaseIterator reqTwoPhaseIterator;
    private readonly TwoPhaseIterator exclTwoPhaseIterator;
    /// <summary>
    /// Construct a <code>ReqExclScorer</code>.
    /// </summary>
    /// <param name = "reqScorer">The scorer that must match, except where</param>
    /// <param name = "exclScorer">indicates exclusion.</param>
    public ReqExclScorer(Scorer reqScorer, Scorer exclScorer)
    {
        this.reqScorer = reqScorer;
        reqTwoPhaseIterator = reqScorer.TwoPhaseIterator();
        if (reqTwoPhaseIterator == null)
        {
            reqApproximation = reqScorer.GetEnumerator();
        }
        else
        {
            reqApproximation = reqTwoPhaseIterator.Approximation();
        }

        exclTwoPhaseIterator = exclScorer.TwoPhaseIterator();
        if (exclTwoPhaseIterator == null)
        {
            exclApproximation = exclScorer.GetEnumerator();
        }
        else
        {
            exclApproximation = exclTwoPhaseIterator.Approximation();
        }
    }

    /// <summary>
    /// Confirms whether or not the given {@link TwoPhaseIterator} matches on the current document.
    /// </summary>
    private static bool MatchesOrNull(TwoPhaseIterator it)
    {
        return it == null || it.Matches();
    }

    public override DocIdSetIterator GetEnumerator()
    {
        return TwoPhaseIterator.AsDocIdSetIterator(TwoPhaseIterator());
    }

    public override int DocID()
    {
        return reqApproximation.DocID();
    }

    public override float Score()
    {
        // reqScorer may be null when next() or skipTo() already return false
        return reqScorer.Score();
    }

    public override int AdvanceShallow(int target)
    {
        return reqScorer.AdvanceShallow(target);
    }

    public override float GetMaxScore(int upTo)
    {
        return reqScorer.GetMaxScore(upTo);
    }

    public override void SetMinCompetitiveScore(float score)
    {
        // The score of this scorer is the same as the score of 'reqScorer'.
        reqScorer.SetMinCompetitiveScore(score);
    }

    public override Collection<ChildScorable> GetChildren()
    {
        return Collections.Singleton(new ChildScorable(reqScorer, "MUST"));
    }

    /// <summary>
    /// Estimation of the number of operations required to call DISI.advance. This is likely completely
    /// wrong, especially given that the cost of this method usually depends on how far you want to
    /// advance, but it's probably better than nothing.
    /// </summary>
    private static readonly int ADVANCE_COST = 10;
    private static float MatchCost(DocIdSetIterator reqApproximation, TwoPhaseIterator reqTwoPhaseIterator, DocIdSetIterator exclApproximation, TwoPhaseIterator exclTwoPhaseIterator)
    {
        // we perform 2 comparisons to advance exclApproximation
        float matchCost = 2;
        if (reqTwoPhaseIterator != null)
        {
            // this two-phase iterator must always be matched
            matchCost += reqTwoPhaseIterator.MatchCost();
        }

        // match cost of the prohibited clause: we need to advance the approximation
        // and match the two-phased iterator
        float exclMatchCost = ADVANCE_COST + (exclTwoPhaseIterator == null ? 0 : exclTwoPhaseIterator.MatchCost());
        // upper value for the ratio of documents that reqApproximation matches that
        // exclApproximation also matches
        float ratio;
        if (reqApproximation.Cost() <= 0)
        {
            ratio = 1F;
        }
        else if (exclApproximation.Cost() <= 0)
        {
            ratio = 0F;
        }
        else
        {
            ratio = (float)(Math.Min(reqApproximation.Cost(), exclApproximation.Cost())) / reqApproximation.Cost();
        }

        matchCost += ratio * exclMatchCost;
        return matchCost;
    }

    public override TwoPhaseIterator TwoPhaseIterator()
    {
        float matchCost = MatchCost(reqApproximation, reqTwoPhaseIterator, exclApproximation, exclTwoPhaseIterator);
        if (reqTwoPhaseIterator == null || (exclTwoPhaseIterator != null && reqTwoPhaseIterator.MatchCost() <= exclTwoPhaseIterator.MatchCost()))
        {
            // reqTwoPhaseIterator is LESS costly than exclTwoPhaseIterator, check it first
            return new AnonymousTwoPhaseIterator(reqApproximation, this, matchCost);
        }
        else
        {
            // reqTwoPhaseIterator is MORE costly than exclTwoPhaseIterator, check it last
            return new AnonymousTwoPhaseIterator1(reqApproximation, this, matchCost);
        }
    }

    private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
    {
        public override bool Matches()
        {
            int doc = this.pclass.reqApproximation.DocID();
            // check if the doc is not excluded
            int exclDoc = this.pclass.exclApproximation.DocID();
            if (exclDoc < doc)
            {
                exclDoc = this.pclass.exclApproximation.Advance(doc);
            }

            if (exclDoc != doc)
            {
                return MatchesOrNull(this.pclass.reqTwoPhaseIterator);
            }

            return MatchesOrNull(this.pclass.reqTwoPhaseIterator) && !MatchesOrNull(this.pclass.exclTwoPhaseIterator);
        }

        public override float MatchCost()
        {
            return matchCost;
        }

        private readonly Org.Apache.Lucene.Search.DocIdSetIterator reqApproximation;
        private readonly ReqExclScorer pclass;
        private readonly float matchCost;
        public AnonymousTwoPhaseIterator(Org.Apache.Lucene.Search.DocIdSetIterator reqApproximation, ReqExclScorer pclass, float matchCost) : base(reqApproximation)
        {
            this.reqApproximation = reqApproximation;
            this.pclass = pclass;
            this.matchCost = matchCost;
        }
    }

    private sealed class AnonymousTwoPhaseIterator1 : TwoPhaseIterator
    {
        public override bool Matches()
        {
            int doc = this.pclass.reqApproximation.DocID();
            // check if the doc is not excluded
            int exclDoc = this.pclass.exclApproximation.DocID();
            if (exclDoc < doc)
            {
                exclDoc = this.pclass.exclApproximation.Advance(doc);
            }

            if (exclDoc != doc)
            {
                return MatchesOrNull(this.pclass.reqTwoPhaseIterator);
            }

            return !MatchesOrNull(this.pclass.exclTwoPhaseIterator) && MatchesOrNull(this.pclass.reqTwoPhaseIterator);
        }

        public override float MatchCost()
        {
            return matchCost;
        }

        private readonly Org.Apache.Lucene.Search.DocIdSetIterator reqApproximation;
        private readonly ReqExclScorer pclass;
        private readonly float matchCost;
        public AnonymousTwoPhaseIterator1(Org.Apache.Lucene.Search.DocIdSetIterator reqApproximation, ReqExclScorer pclass, float matchCost) : base(reqApproximation)
        {
            this.reqApproximation = reqApproximation;
            this.pclass = pclass;
            this.matchCost = matchCost;
        }
    }
}