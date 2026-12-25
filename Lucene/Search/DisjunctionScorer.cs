using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Base class for Scorers that score disjunctions.
/// </summary>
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
        this.needsScores = scoreMode != ScoreMode.CompleteNoScores;
        bool hasApproximation = false;
        float sumMatchCost = 0;
        long sumApproxCost = 0;
        IList<DisiWrapper> wrappers = new List<DisiWrapper>();
        foreach (Scorer scorer in subScorers)
        {
            DisiWrapper w = new DisiWrapper(scorer, false);
            long costWeight = (w.Cost <= 1) ? 1 : w.Cost;
            sumApproxCost += costWeight;
            if (w.TwoPhaseView != null)
            {
                hasApproximation = true;
                sumMatchCost += w.MatchCost * costWeight;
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

    public override DocIdSetIterator GetIterator()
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

    public override TwoPhaseIterator GetTwoPhaseIterator()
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
        internal TwoPhase(DisjunctionScorer pclass, DocIdSetIterator approximation, float matchCost, IList<Scorer> subScorers) : base(approximation)
        {
            this.pclass = pclass;
            this.matchCost = matchCost;
            unverifiedMatches = PriorityQueue<DisiWrapper>.UsingComparator(this.pclass.numClauses, IFloatComparator.Comparing<DisiWrapper>((d) => d.MatchCost));
        }

        internal virtual DisiWrapper GetSubMatches()
        {
            // iteration order does not matter
            foreach (DisiWrapper w in unverifiedMatches)
            {
                if (w.TwoPhaseView.Matches())
                {
                    w.Next = verifiedMatches;
                    verifiedMatches = w;
                }
            }

            unverifiedMatches.Clear();
            if (Asserts.Enabled && !AssertVerifiedMatchesApproximationDocID())
                throw new InvalidOperationException("AssertVerifiedMatchesApproximationDocID()");
            return verifiedMatches;
        }

        private bool AssertVerifiedMatchesApproximationDocID()
        {
            int docID = this.pclass.DocID;
            for (DisiWrapper w = verifiedMatches; w != null; w = w.Next)
            {
                if (w.Doc != docID)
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
            for (DisiWrapper w = this.pclass.approximation.GetTopList(); w != null;)
            {
                DisiWrapper next = w.Next;
                if (w.TwoPhaseView == null)
                {
                    // implicitly verified, move it to verifiedMatches
                    w.Next = verifiedMatches;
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
            while (unverifiedMatches.Count > 0)
            {
                DisiWrapper w = unverifiedMatches.Pop();
                if (w.TwoPhaseView.Matches())
                {
                    w.Next = null;
                    verifiedMatches = w;
                    return true;
                }
            }

            return false;
        }

        public override float MatchCost => matchCost;

        private readonly DisjunctionScorer pclass;
    }

    public override int DocID => approximation.DocID;

    internal virtual DisiWrapper GetSubMatches()
    {
        if (twoPhase == null)
        {
            return approximation.GetTopList();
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
        for (DisiWrapper scorer = GetSubMatches(); scorer != null; scorer = scorer.Next)
        {
            children.Add(new ChildScorable(scorer.Scorer, "SHOULD"));
        }

        return children;
    }
}
