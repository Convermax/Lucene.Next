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
internal abstract class DisjunctionScorer : Scorer
{
    private readonly bool needsScores;
    private readonly DisiPriorityQueue subScorers;
    private readonly DocIdSetIterator approximation;
    private readonly TwoPhase twoPhase;
    protected DisjunctionScorer(IList<Scorer> subScorers, ScoreMode scoreMode)
    {
        if (subScorers.Count <= 1)
        {
            throw new ArgumentException("There must be at least 2 subScorers");
        }

        this.subScorers = new DisiPriorityQueue(subScorers.Count);
        foreach (Scorer scorer in subScorers)
        {
            DisiWrapper w = new DisiWrapper(scorer);
            this.subScorers.Add(w);
        }

        this.needsScores = scoreMode != ScoreMode.COMPLETE_NO_SCORES;
        this.approximation = new DisjunctionDISIApproximation(this.subScorers);
        bool hasApproximation = false;
        float sumMatchCost = 0;
        long sumApproxCost = 0;
        // Compute matchCost as the average over the matchCost of the subScorers.
        // This is weighted by the cost, which is an expected number of matching documents.
        foreach (DisiWrapper w in this.subScorers)
        {
            long costWeight = (w.cost <= 1) ? 1 : w.cost;
            sumApproxCost += costWeight;
            if (w.twoPhaseView != null)
            {
                hasApproximation = true;
                sumMatchCost += w.matchCost * costWeight;
            }
        }

        if (hasApproximation == false)
        {
            // no sub scorer supports approximations
            twoPhase = null;
        }
        else
        {
            float matchCost = sumMatchCost / sumApproxCost;
            twoPhase = new TwoPhase(approximation, matchCost);
        }
    }

    public override DocIdSetIterator GetEnumerator()
    {
        if (twoPhase != null)
        {
            return TwoPhaseIterator.AsDocIdSetIterator(twoPhase);
        }
        else
        {
            return approximation;
        }
    }

    public override TwoPhaseIterator TwoPhaseIterator()
    {
        return twoPhase;
    }

    private class TwoPhase : TwoPhaseIterator
    {
        private readonly float matchCost;
        // list of verified matches on the current doc
        internal DisiWrapper verifiedMatches;
        // priority queue of approximations on the current doc that have not been verified yet
        internal readonly PriorityQueue<DisiWrapper> unverifiedMatches;
        private TwoPhase(DocIdSetIterator approximation, float matchCost) : base(approximation)
        {
            this.matchCost = matchCost;
            unverifiedMatches = new AnonymousPriorityQueue(this.subScorers.Count);
        }

        private sealed class AnonymousPriorityQueue : PriorityQueue<DisiWrapper>
        {
            protected override bool LessThan(DisiWrapper a, DisiWrapper b)
            {
                return a.matchCost < b.matchCost;
            }
        }

        internal virtual DisiWrapper GetSubMatches()
        {
            // iteration order does not matter
            foreach (DisiWrapper w in unverifiedMatches)
            {
                if (w.twoPhaseView.Matches())
                {
                    w.next = verifiedMatches;
                    verifiedMatches = w;
                }
            }

            unverifiedMatches.Clear();
            return verifiedMatches;
        }

        public override bool Matches()
        {
            verifiedMatches = null;
            unverifiedMatches.Clear();
            for (DisiWrapper w = this.pclass.subScorers.TopList(); w != null;)
            {
                DisiWrapper next = w.next;
                if (w.twoPhaseView == null)
                {
                    // implicitly verified, move it to verifiedMatches
                    w.next = verifiedMatches;
                    verifiedMatches = w;
                    if (this.pclass.needsScores == false)
                    {
                        // we can stop here
                        return true;
                    }
                }
                else
                {
                    unverifiedMatches.Add(w);
                }

                w = next;
            }

            if (verifiedMatches != null)
            {
                return true;
            }

            // verify subs that have an two-phase iterator
            // least-costly ones first
            while (unverifiedMatches.Count() > 0)
            {
                DisiWrapper w = unverifiedMatches.Pop();
                if (w.twoPhaseView.Matches())
                {
                    w.next = null;
                    verifiedMatches = w;
                    return true;
                }
            }

            return false;
        }

        public override float MatchCost()
        {
            return matchCost;
        }

        private readonly DisjunctionScorer pclass;
    }

    public override int DocID()
    {
        return subScorers.Top().doc;
    }

    internal virtual DisiWrapper GetSubMatches()
    {
        if (twoPhase == null)
        {
            return subScorers.TopList();
        }
        else
        {
            return twoPhase.GetSubMatches();
        }
    }

    public override float Score()
    {
        return Score(GetSubMatches());
    }

    /// <summary>
    /// Compute the score for the given linked list of scorers.
    /// </summary>
    protected abstract float Score(DisiWrapper topList);
    public override Collection<ChildScorable> GetChildren()
    {
        List<ChildScorable> children = new List();
        for (DisiWrapper scorer = GetSubMatches(); scorer != null; scorer = scorer.next)
        {
            children.Add(new ChildScorable(scorer.scorer, "SHOULD"));
        }

        return children;
    }
}
