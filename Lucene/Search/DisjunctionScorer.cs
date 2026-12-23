using Lucene.Util;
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
internal abstract class DisjunctionScorer : Scorer
{
    private readonly int numClauses;
    private readonly bool needsScores;
    private readonly DisjunctionDISIApproximation approximation;
    private readonly TwoPhase twoPhase;
    protected DisjunctionScorer(IList<Scorer> subScorers, ScoreMode scoreMode, long leadCost)
    {
        if (subScorers.Count <= 1)
        {
            throw new ArgumentException("There must be at least 2 subScorers");
        }

        this.numClauses = subScorers.Count;
        this.needsScores = scoreMode != ScoreMode.COMPLETE_NO_SCORES;
        bool hasApproximation = false;
        float sumMatchCost = 0;
        long sumApproxCost = 0;
        IList<DisiWrapper> wrappers = new List<DisiWrapper>();
        foreach (Scorer scorer in subScorers)
        {
            DisiWrapper w = new DisiWrapper(scorer, false);
            long costWeight = (w.cost <= 1) ? 1 : w.cost;
            sumApproxCost += costWeight;
            if (w.twoPhaseView != null)
            {
                hasApproximation = true;
                sumMatchCost += w.matchCost * costWeight;
            }

            wrappers.Add(w);
        }

        this.approximation = new DisjunctionDISIApproximation(wrappers, leadCost);
        if (hasApproximation == false)
        {
            // no sub scorer supports approximations
            twoPhase = null;
        }
        else
        {
            float matchCost = sumMatchCost / sumApproxCost;
            twoPhase = new TwoPhase(this, approximation, matchCost, subScorers);
        }
    }

    public override DocIdSetIterator GetEnumerator()
    {
        if (twoPhase != null)
        {
            return Search.TwoPhaseIterator.AsDocIdSetIterator(twoPhase);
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
        private readonly IList<Scorer> subScorers;

        // list of verified matches on the current doc
        internal DisiWrapper verifiedMatches;
        // priority queue of approximations on the current doc that have not been verified yet
        internal readonly PriorityQueue<DisiWrapper> unverifiedMatches;
        internal TwoPhase(DisjunctionScorer pclass, DocIdSetIterator approximation, float matchCost, IList<Scorer> subScorers) : base(approximation)
        {
            this.pclass = pclass;
            this.matchCost = matchCost;
            unverifiedMatches = PriorityQueue<DisiWrapper>.UsingComparator(this.pclass.numClauses, FloatComparator.Comparing<DisiWrapper>(((d) => d.matchCost)));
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
            if (Asserts.Enabled && !(AssertVerifiedMatchesApproximationDocID()))
                throw new InvalidOperationException("AssertVerifiedMatchesApproximationDocID()");
            return verifiedMatches;
        }

        private bool AssertVerifiedMatchesApproximationDocID()
        {
            int docID = this.pclass.DocID();
            for (DisiWrapper w = verifiedMatches; w != null; w = w.next)
            {
                if (w.doc != docID)
                {
                    return false;
                }
            }

            return true;
        }

        public override bool Matches()
        {
            verifiedMatches = null;
            unverifiedMatches.Clear();
            for (DisiWrapper w = this.pclass.approximation.TopList(); w != null;)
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
            while (unverifiedMatches.Size() > 0)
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
        return approximation.DocID();
    }

    internal virtual DisiWrapper GetSubMatches()
    {
        if (twoPhase == null)
        {
            return approximation.TopList();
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
    public override ICollection<ChildScorable> GetChildren()
    {
        List<ChildScorable> children = new List<ChildScorable>();
        for (DisiWrapper scorer = GetSubMatches(); scorer != null; scorer = scorer.next)
        {
            children.Add(new ChildScorable(scorer.scorer, "SHOULD"));
        }

        return children;
    }
}
