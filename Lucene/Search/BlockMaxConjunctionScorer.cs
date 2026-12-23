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
internal sealed class BlockMaxConjunctionScorer : Scorer
{
    internal readonly Scorer[] scorers;
    internal readonly Scorable[] scorables;
    internal readonly DocIdSetIterator[] approximations;
    internal readonly TwoPhaseIterator[] twoPhases;
    internal float minScore;
    /// <summary>
    /// Create a new {@link BlockMaxConjunctionScorer} from scoring clauses.
    /// </summary>
    internal BlockMaxConjunctionScorer(ICollection<Scorer> scorersList)
    {
        this.scorers = scorersList.ToArray();
        // Sort scorer by cost
        DummyArrays.Sort(this.scorers, Comparator.ComparingLong<Scorer>(((s) => s.GetEnumerator().Cost())));
        this.scorables = DummyArrays.Stream(scorers).Map(ScorerUtil.LikelyTermScorer).ToArray();
        this.approximations = new DocIdSetIterator[scorers.Length];
        IList<TwoPhaseIterator> twoPhaseList = new List<TwoPhaseIterator>();
        for (int i = 0; i < scorers.Length; i++)
        {
            Scorer scorer = scorers[i];
            TwoPhaseIterator twoPhase = scorer.TwoPhaseIterator();
            if (twoPhase != null)
            {
                twoPhaseList.Add(twoPhase);
                approximations[i] = twoPhase.approximation;
            }
            else
            {
                approximations[i] = scorer.GetEnumerator();
            }

            approximations[i] = ScorerUtil.LikelyImpactsEnum(approximations[i]);
            scorer.AdvanceShallow(0);
        }

        this.twoPhases = twoPhaseList.ToArray();
        DummyArrays.Sort(this.twoPhases, Comparator.ComparingDouble<TwoPhaseIterator>(v=>v.MatchCost()));
    }

    public override TwoPhaseIterator TwoPhaseIterator()
    {
        if (twoPhases.Length == 0)
        {
            return null;
        }

        float matchCost = (float)(DummyArrays.Stream(twoPhases).MapToDouble(v=>v.MatchCost()).Sum());
        DocIdSetIterator approx = Approximation();
        return new AnonymousTwoPhaseIterator(approx, this, matchCost);
    }

    private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
    {
        public override bool Matches()
        {
            foreach (TwoPhaseIterator twoPhase in this.pclass.twoPhases)
            {
                if (Asserts.Enabled && !(twoPhase.approximation.DocID() == this.pclass.DocID()))
                    throw new InvalidOperationException("twoPhase.approximation.DocID()==DocID()");
                if (twoPhase.Matches() == false)
                {
                    return false;
                }
            }

            return true;
        }

        public override float MatchCost()
        {
            return matchCost;
        }

        private readonly Lucene.Search.DocIdSetIterator approx;
        private readonly BlockMaxConjunctionScorer pclass;
        private readonly float matchCost;
        public AnonymousTwoPhaseIterator(Lucene.Search.DocIdSetIterator approx, BlockMaxConjunctionScorer pclass, float matchCost) : base(approx)
        {
            this.approx = approx;
            this.pclass = pclass;
            this.matchCost = matchCost;
        }
    }

    public override DocIdSetIterator GetEnumerator()
    {
        return twoPhases.Length == 0 ? Approximation() : Search.TwoPhaseIterator.AsDocIdSetIterator(TwoPhaseIterator());
    }

    private DocIdSetIterator Approximation()
    {
        DocIdSetIterator lead = approximations[0];
        return new AnonymousFilterDocIdSetIterator(lead, this);
    }

    private sealed class AnonymousFilterDocIdSetIterator : FilterDocIdSetIterator
    {
        internal float maxScore;
        internal int upTo = -1;
        private void MoveToNextBlock(int target)
        {
            if (this.pclass.minScore == 0)
            {
                upTo = target;
                maxScore = float.PositiveInfinity;
            }
            else
            {
                upTo = this.pclass.AdvanceShallow(target);
                maxScore = this.pclass.GetMaxScore(upTo);
            }
        }

        private int AdvanceTarget(int target)
        {
            if (target > upTo)
            {
                MoveToNextBlock(target);
            }

            while (true)
            {
                if (Asserts.Enabled && !(upTo >= target))
                    throw new InvalidOperationException("upTo>=target");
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
            return Advance(DocID() + 1);
        }

        public override int Advance(int target)
        {
            return DoNext(lead.Advance(AdvanceTarget(target)));
        }

        private int DoNext(int doc)
        {
                for (;;)
                {
                    if (Asserts.Enabled && !(doc == lead.DocID()))
                        throw new InvalidOperationException("doc==lead.DocID()");
                    if (doc == NO_MORE_DOCS)
                    {
                        return NO_MORE_DOCS;
                    }

                    if (doc > upTo)
                    {
                        // This check is useful when scorers return information about blocks
                        // that do not actually have any matches. Otherwise `doc` will always
                        // be in the current block already since it is always the result of
                        // lead.advance(advanceTarget(some_doc_id))
                        int nextTarget = AdvanceTarget(doc);
                        if (nextTarget != doc)
                        {
                            doc = lead.Advance(nextTarget);
                            continue;
                        }
                    }

                    if (Asserts.Enabled && !(doc <= upTo))
                        throw new InvalidOperationException("doc<=upTo");
                    // then find agreement with other iterators
                    for (int i = 1; i < this.pclass.approximations.Length; ++i)
                    {
                        DocIdSetIterator other = this.pclass.approximations[i];
                        // other.doc may already be equal to doc if we "continued advanceHead"
                        // on the previous iteration and the advance on the lead scorer exactly matched.
                        if (other.DocID() < doc)
                        {
                            int next = other.Advance(doc);
                            if (next > doc)
                            {
                                // iterator beyond the current doc - advance lead and continue to the new highest
                                // doc.
                                doc = lead.Advance(AdvanceTarget(next));
                                goto continueAdvanceHead;
                            }
                        }

                        if (Asserts.Enabled && !(other.DocID() == doc))
                            throw new InvalidOperationException("other.DocID()==doc");
                    }

                    // success - all iterators are on the same doc and the score is competitive
                    return doc;
                    continueAdvanceHead:;
                }
        }

        private readonly Lucene.Search.DocIdSetIterator lead;
        private readonly BlockMaxConjunctionScorer pclass;
        public AnonymousFilterDocIdSetIterator(Lucene.Search.DocIdSetIterator lead, BlockMaxConjunctionScorer pclass) : base(lead)
        {
            this.pclass = pclass;
            this.lead = lead;
        }
    }

    public override int DocID()
    {
        return scorers[0].DocID();
    }

    public override float Score()
    {
        double score = 0;
        foreach (Scorable scorer in scorables)
        {
            score += scorer.Score();
        }

        return (float)(score);
    }

    public override int AdvanceShallow(int target)
    {
        // We use block boundaries of the lead scorer.
        // It is tempting to fold in other clauses as well to have better bounds of
        // the score, but then there is a risk of not progressing fast enough.
        int result = scorers[0].AdvanceShallow(target);
        // But we still need to shallow-advance other clauses, in order to have
        // better score upper bounds
        for (int i = 1; i < scorers.Length; ++i)
        {
            scorers[i].AdvanceShallow(target);
        }

        return result;
    }

    public override float GetMaxScore(int upTo)
    {
        double sum = 0;
        foreach (Scorer scorer in scorers)
        {
            sum += scorer.GetMaxScore(upTo);
        }

        return (float)(sum);
    }

    public override void SetMinCompetitiveScore(float score)
    {
        minScore = score;
    }

    public override ICollection<ChildScorable> GetChildren()
    {
        List<ChildScorable> children = new List<ChildScorable>();
        foreach (Scorer scorer in scorers)
        {
            children.Add(new ChildScorable(scorer, "MUST"));
        }

        return children;
    }
}