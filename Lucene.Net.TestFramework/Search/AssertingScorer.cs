using Org.Apache.Lucene.Search;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Tests.Search;
public class AssertingScorer : Scorer
{
    internal enum IteratorState
    {
        APPROXIMATING,
        ITERATING,
        SHALLOW_ADVANCING,
        FINISHED
    }

    public static Scorer Wrap(Random random, Scorer other, ScoreMode scoreMode, bool canCallMinCompetitiveScore)
    {
        if (other == null)
        {
            return null;
        }

        return new AssertingScorer(random, other, scoreMode, canCallMinCompetitiveScore);
    }

    internal readonly Random random;
    internal readonly Scorer @in;
    internal readonly ScoreMode scoreMode;
    internal readonly bool canCallMinCompetitiveScore;
    internal IteratorState state = IteratorState.ITERATING;
    internal int doc;
    internal float minCompetitiveScore = 0;
    internal int lastShallowTarget = -1;
    private AssertingScorer(Random random, Scorer @in, ScoreMode scoreMode, bool canCallMinCompetitiveScore)
    {
        this.random = random;
        this.@in = @in;
        this.scoreMode = scoreMode;
        this.doc = @in.DocID();
        this.canCallMinCompetitiveScore = canCallMinCompetitiveScore;
    }

    public virtual Scorer GetIn()
    {
        return @in;
    }

    internal virtual bool Iterating()
    {
        // we cannot assert that state == ITERATING because of CachingScorerWrapper
        switch (DocID())
        {
            case -1:
            case DocIdSetIterator.NO_MORE_DOCS:
                return false;
            default:
                return state == IteratorState.ITERATING;
                break;
        }
    }

    public override void SetMinCompetitiveScore(float score)
    {
        @in.SetMinCompetitiveScore(score);
        minCompetitiveScore = score;
    }

    public override int AdvanceShallow(int target)
    {
        int upTo = @in.AdvanceShallow(target);
        lastShallowTarget = target;
        state = target != doc ? IteratorState.SHALLOW_ADVANCING : state;
        return upTo;
    }

    public override float GetMaxScore(int upTo)
    {
        float maxScore = @in.GetMaxScore(upTo);
        return maxScore;
    }

    public override float Score()
    {
        float score = @in.Score();
        return score;
    }

    public override Collection<ChildScorable> GetChildren()
    {
        // Scorer we wrap:
        return Collections.SingletonList(new ChildScorable(@in, "SHOULD"));
    }

    public override int DocID()
    {
        return @in.DocID();
    }

    public override string ToString()
    {
        return "AssertingScorer(" + @in + ")";
    }

    public override DocIdSetIterator GetEnumerator()
    {
        DocIdSetIterator @in = this.@in.GetEnumerator();
        return new AnonymousDocIdSetIterator(this);
    }

    private sealed class AnonymousDocIdSetIterator : DocIdSetIterator
    {
        public override int DocID()
        {
            return this.pclass.@in.DocID();
        }

        public override int NextDoc()
        {
            int nextDoc = this.pclass.@in.NextDoc();
            if (nextDoc == DocIdSetIterator.NO_MORE_DOCS)
            {
                this.pclass.state = IteratorState.FINISHED;
            }
            else
            {
                this.pclass.state = IteratorState.ITERATING;
            }

            return this.pclass.doc = nextDoc;
        }

        public override int Advance(int target)
        {
            int advanced = this.pclass.@in.Advance(target);
            if (advanced == DocIdSetIterator.NO_MORE_DOCS)
            {
                this.pclass.state = IteratorState.FINISHED;
            }
            else
            {
                this.pclass.state = IteratorState.ITERATING;
            }

            return this.pclass.doc = advanced;
        }

        public override long Cost()
        {
            return this.pclass.@in.Cost();
        }

        private readonly AssertingScorer pclass;
        public AnonymousDocIdSetIterator(AssertingScorer pclass)
        {
            this.pclass = pclass;
        }
    }

    public override TwoPhaseIterator TwoPhaseIterator()
    {
        TwoPhaseIterator @in = this.@in.TwoPhaseIterator();
        if (@in == null)
        {
            return null;
        }

        DocIdSetIterator inApproximation = @in.Approximation();
        DocIdSetIterator assertingApproximation = new AnonymousDocIdSetIterator1(this, inApproximation);
        return new AnonymousTwoPhaseIterator(assertingApproximation, this, inApproximation);
    }

    private sealed class AnonymousDocIdSetIterator1 : DocIdSetIterator
    {
        public override int DocID()
        {
            return inApproximation.DocID();
        }

        public override int NextDoc()
        {
            int nextDoc = inApproximation.NextDoc();
            if (nextDoc == NO_MORE_DOCS)
            {
                this.pclass.state = IteratorState.FINISHED;
            }
            else
            {
                this.pclass.state = IteratorState.APPROXIMATING;
            }

            return this.pclass.doc = nextDoc;
        }

        public override int Advance(int target)
        {
            int advanced = inApproximation.Advance(target);
            if (advanced == NO_MORE_DOCS)
            {
                this.pclass.state = IteratorState.FINISHED;
            }
            else
            {
                this.pclass.state = IteratorState.APPROXIMATING;
            }

            return this.pclass.doc = advanced;
        }

        public override long Cost()
        {
            return inApproximation.Cost();
        }

        private readonly AssertingScorer pclass;
        private readonly DocIdSetIterator inApproximation;
        public AnonymousDocIdSetIterator1(AssertingScorer pclass, DocIdSetIterator inApproximation)
        {
            this.pclass = pclass;
            this.inApproximation = inApproximation;
        }
    }

    private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
    {
        public override bool Matches()
        {
            bool matches = this.pclass.@in.Matches();
            if (matches)
            {
                this.pclass.doc = inApproximation.DocID();
                this.pclass.state = IteratorState.ITERATING;
            }

            return matches;
        }

        public override float MatchCost()
        {
            float matchCost = this.pclass.@in.MatchCost();
            return matchCost;
        }

        public override string ToString()
        {
            return "AssertingScorer@asTwoPhaseIterator(" + this.pclass.@in + ")";
        }

        private readonly Org.Apache.Lucene.Search.DocIdSetIterator assertingApproximation;
        private readonly AssertingScorer pclass;
        private readonly DocIdSetIterator inApproximation;
        public AnonymousTwoPhaseIterator(Org.Apache.Lucene.Search.DocIdSetIterator assertingApproximation, AssertingScorer pclass, DocIdSetIterator inApproximation) : base(assertingApproximation)
        {
            this.assertingApproximation = assertingApproximation;
            this.pclass = pclass;
            this.inApproximation = inApproximation;
        }
    }
}