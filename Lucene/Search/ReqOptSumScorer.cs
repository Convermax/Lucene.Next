using static Lucene.Search.DocIdSetIterator;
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
internal class ReqOptSumScorer : Scorer
{
    private readonly Scorer reqScorer;
    private readonly Scorer optScorer;
    private readonly DocIdSetIterator reqApproximation;
    private readonly DocIdSetIterator optApproximation;
    private readonly TwoPhaseIterator optTwoPhase;
    private readonly DocIdSetIterator approximation;
    private readonly TwoPhaseIterator twoPhase;
    private float minScore = 0;
    private readonly float reqMaxScore;
    private bool optIsRequired;
    /// <summary>
    /// Construct a <code>ReqOptScorer</code>.
    /// </summary>
    /// <param name = "reqScorer">The required scorer. This must match.</param>
    /// <param name = "optScorer">The optional scorer. This is used for scoring only.</param>
    /// <param name = "scoreMode">How the produced scorers will be consumed.</param>
    public ReqOptSumScorer(Scorer reqScorer, Scorer optScorer, ScoreMode scoreMode)
    {
        if (Asserts.Enabled && !(reqScorer != null))
            throw new InvalidOperationException("reqScorer!=null");
        if (Asserts.Enabled && !(optScorer != null))
            throw new InvalidOperationException("optScorer!=null");
        this.reqScorer = reqScorer;
        this.optScorer = optScorer;
        TwoPhaseIterator reqTwoPhase = reqScorer.TwoPhaseIterator();
        this.optTwoPhase = optScorer.TwoPhaseIterator();
        if (reqTwoPhase == null)
        {
            reqApproximation = reqScorer.GetEnumerator();
        }
        else
        {
            reqApproximation = reqTwoPhase.approximation;
        }

        if (optTwoPhase == null)
        {
            optApproximation = optScorer.GetEnumerator();
        }
        else
        {
            optApproximation = optTwoPhase.approximation;
        }

        if (scoreMode != ScoreMode.TOP_SCORES)
        {
            approximation = reqApproximation;
            this.reqMaxScore = float.PositiveInfinity;
        }
        else
        {
            reqScorer.AdvanceShallow(0);
            optScorer.AdvanceShallow(0);
            this.reqMaxScore = reqScorer.GetMaxScore(NO_MORE_DOCS);
            this.approximation = new AnonymousFilterDocIdSetIterator(reqApproximation, this);
        }

        if (reqTwoPhase == null && optTwoPhase == null)
        {
            this.twoPhase = null;
        }
        else
        {
            this.twoPhase = new AnonymousTwoPhaseIterator(approximation, this, reqTwoPhase);
        }
    }

    private sealed class AnonymousFilterDocIdSetIterator : FilterDocIdSetIterator
    {
        internal int upTo = -1;
        internal float maxScore;
        private void MoveToNextBlock(int target)
        {
            upTo = this.pclass.AdvanceShallow(target);
            float reqMaxScoreBlock = this.pclass.reqScorer.GetMaxScore(upTo);
            maxScore = this.pclass.GetMaxScore(upTo);
            this.pclass.// Potentially move to a conjunction
            optIsRequired = reqMaxScoreBlock < this.pclass.minScore;
        }

        private int AdvanceImpacts(int target)
        {
            if (target > upTo)
            {
                MoveToNextBlock(target);
            }

            while (true)
            {
                if (maxScore >= this.pclass.minScore)
                {
                    return target;
                }

                if (upTo == NO_MORE_DOCS)
                {
                    return NO_MORE_DOCS;
                }

                target = upTo + 1;
                MoveToNextBlock(target);
            }
        }

        public override int NextDoc()
        {
            return AdvanceInternal(this.pclass.reqApproximation.DocID() + 1);
        }

        public override int Advance(int target)
        {
            return AdvanceInternal(target);
        }

        private int AdvanceInternal(int target)
        {
            if (target == NO_MORE_DOCS)
            {
                this.pclass.reqApproximation.Advance(target);
                return NO_MORE_DOCS;
            }

            int reqDoc = target;
                for (;;)
                {
                    if (this.pclass.minScore != 0)
                    {
                        reqDoc = AdvanceImpacts(reqDoc);
                    }

                    if (this.pclass.reqApproximation.DocID() < reqDoc)
                    {
                        reqDoc = this.pclass.reqApproximation.Advance(reqDoc);
                    }

                    if (reqDoc == NO_MORE_DOCS || this.pclass.optIsRequired == false)
                    {
                        return reqDoc;
                    }

                    int upperBound = this.pclass.reqMaxScore < this.pclass.minScore ? NO_MORE_DOCS : upTo;
                    if (reqDoc > upperBound)
                    {
                        continue;
                    }

                    // Find the next common doc within the current block
                    for (;;)
                    {
                        // invariant: reqDoc >= optDoc
                        int optDoc = this.pclass.optApproximation.DocID();
                        if (optDoc < reqDoc)
                        {
                            optDoc = this.pclass.optApproximation.Advance(reqDoc);
                        }

                        if (optDoc > upperBound)
                        {
                            reqDoc = upperBound + 1;
                            goto continueAdvanceHead;
                        }

                        if (optDoc != reqDoc)
                        {
                            reqDoc = this.pclass.reqApproximation.Advance(optDoc);
                            if (reqDoc > upperBound)
                            {
                                goto continueAdvanceHead;
                            }
                        }

                        if (reqDoc == NO_MORE_DOCS || optDoc == reqDoc)
                        {
                            return reqDoc;
                        }
                    }

                    continueAdvanceHead:;
                }
        }

        private readonly Lucene.Search.DocIdSetIterator reqApproximation;
        private readonly ReqOptSumScorer pclass;
        public AnonymousFilterDocIdSetIterator(Lucene.Search.DocIdSetIterator reqApproximation, ReqOptSumScorer pclass) : base(reqApproximation)
        {
            this.reqApproximation = reqApproximation;
            this.pclass = pclass;
        }
    }

    private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
    {
        public override bool Matches()
        {
            if (reqTwoPhase != null && reqTwoPhase.Matches() == false)
            {
                return false;
            }

            if (this.pclass.optTwoPhase != null)
            {
                if (this.pclass.optIsRequired)
                {
                    // The below condition is rare and can only happen if we transitioned to
                    // optIsRequired=true
                    // after the opt approximation was advanced and before it was confirmed.
                    if (this.pclass.reqScorer.DocID() != this.pclass.optApproximation.DocID())
                    {
                        if (this.pclass.optApproximation.DocID() < this.pclass.reqScorer.DocID())
                        {
                            this.pclass.optApproximation.Advance(this.pclass.reqScorer.DocID());
                        }

                        if (this.pclass.reqScorer.DocID() != this.pclass.optApproximation.DocID())
                        {
                            return false;
                        }
                    }

                    if (this.pclass.optTwoPhase.Matches() == false)
                    {
                        this.pclass.// Advance the iterator to make it clear it doesn't match the current doc id
                        optApproximation.NextDoc();
                        return false;
                    }
                }
                else if (this.pclass.optApproximation.DocID() == this.pclass.reqScorer.DocID() && this.pclass.optTwoPhase.Matches() == false)
                {
                    this.pclass.// Advance the iterator to make it clear it doesn't match the current doc id
                    optApproximation.NextDoc();
                }
            }

            return true;
        }

        public override float MatchCost()
        {
            float matchCost = 1;
            if (reqTwoPhase != null)
            {
                matchCost += reqTwoPhase.MatchCost();
            }

            if (this.pclass.optTwoPhase != null)
            {
                matchCost += this.pclass.optTwoPhase.MatchCost();
            }

            return matchCost;
        }

        private readonly Lucene.Search.DocIdSetIterator approximation;
        private readonly ReqOptSumScorer pclass;
        private readonly TwoPhaseIterator reqTwoPhase;
        public AnonymousTwoPhaseIterator(Lucene.Search.DocIdSetIterator approximation, ReqOptSumScorer pclass, TwoPhaseIterator reqTwoPhase) : base(approximation)
        {
            this.approximation = approximation;
            this.pclass = pclass;
            this.reqTwoPhase = reqTwoPhase;
        }
    }

    public override TwoPhaseIterator TwoPhaseIterator()
    {
        return twoPhase;
    }

    public override DocIdSetIterator GetEnumerator()
    {
        if (twoPhase == null)
        {
            return approximation;
        }
        else
        {
            return Search.TwoPhaseIterator.AsDocIdSetIterator(twoPhase);
        }
    }

    public override int DocID()
    {
        return reqScorer.DocID();
    }

    public override float Score()
    {
        // TODO: sum into a double and cast to float if we ever send required clauses to BS1
        int curDoc = reqScorer.DocID();
        float score = reqScorer.Score();
        int optScorerDoc = optApproximation.DocID();
        if (optScorerDoc < curDoc)
        {
            optScorerDoc = optApproximation.Advance(curDoc);
            if (optTwoPhase != null && optScorerDoc == curDoc && optTwoPhase.Matches() == false)
            {
                optScorerDoc = optApproximation.NextDoc();
            }
        }

        if (optScorerDoc == curDoc)
        {
            score += optScorer.Score();
        }

        return score;
    }

    public override int AdvanceShallow(int target)
    {
        int upTo = reqScorer.AdvanceShallow(target);
        if (optScorer.DocID() <= target)
        {
            upTo = Math.Min(upTo, optScorer.AdvanceShallow(target));
        }
        else if (optScorer.DocID() != NO_MORE_DOCS)
        {
            upTo = Math.Min(upTo, optScorer.DocID() - 1);
        }

        return upTo;
    }

    public override float GetMaxScore(int upTo)
    {
        float maxScore = reqScorer.GetMaxScore(upTo);
        if (optScorer.DocID() <= upTo)
        {
            maxScore += optScorer.GetMaxScore(upTo);
        }

        return maxScore;
    }

    public override void SetMinCompetitiveScore(float minScore)
    {
        this.minScore = minScore;
        // Potentially move to a conjunction
        if (reqMaxScore < minScore)
        {
            optIsRequired = true;
            if (reqMaxScore == 0)
            {
                // If the required clause doesn't contribute scores, we can propagate the minimum
                // competitive score to the optional clause. This happens when the required clause is a
                // FILTER clause.
                // In theory we could generalize this and set minScore - reqMaxScore as a minimum
                // competitive score, but it's unlikely to help in practice unless reqMaxScore is much
                // smaller than typical scores of the optional clause.
                optScorer.SetMinCompetitiveScore(minScore);
            }
        }
    }

    public override ICollection<ChildScorable> GetChildren()
    {
        List<ChildScorable> children = new List<ChildScorable>(2);
        children.Add(new ChildScorable(reqScorer, "MUST"));
        children.Add(new ChildScorable(optScorer, "SHOULD"));
        return children;
    }
}