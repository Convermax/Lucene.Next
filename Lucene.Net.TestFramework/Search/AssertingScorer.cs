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
using System.Diagnostics;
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
        if (!(scoreMode == ScoreMode.TOP_SCORES))
            Debug.Fail("scoreMode==ScoreMode.TOP_SCORES");
        if (!(canCallMinCompetitiveScore))
            Debug.Fail("canCallMinCompetitiveScore");
        if (!(Float.IsNaN(score) == false))
            Debug.Fail("Float.IsNaN(score)==false");
        if (!(score >= minCompetitiveScore))
            Debug.Fail("score>=minCompetitiveScore");
        @in.SetMinCompetitiveScore(score);
        minCompetitiveScore = score;
    }

    public override int AdvanceShallow(int target)
    {
        if (!(scoreMode.NeedsScores()))
            Debug.Fail("scoreMode.NeedsScores()");
        if (!(target >= lastShallowTarget))
            Debug.Fail("called on decreasing targets: target = " + target + " < last target = " + lastShallowTarget);
        if (!(target >= DocID()))
            Debug.Fail("target = " + target + " < docID = " + DocID());
        int upTo = @in.AdvanceShallow(target);
        if (!(upTo >= target))
            Debug.Fail("upTo = " + upTo + " < target = " + target);
        lastShallowTarget = target;
        state = target != doc ? IteratorState.SHALLOW_ADVANCING : state;
        return upTo;
    }

    public override float GetMaxScore(int upTo)
    {
        if (!(scoreMode.NeedsScores()))
            Debug.Fail("scoreMode.NeedsScores()");
        if (!(upTo >= lastShallowTarget))
            Debug.Fail("uTo = " + upTo + " < last target = " + lastShallowTarget);
        if (!(DocID() >= 0 || lastShallowTarget >= 0))
            Debug.Fail("Cannot get max scores until the iterator is positioned or advanceShallow has been called");
        float maxScore = @in.GetMaxScore(upTo);
        return maxScore;
    }

    public override float Score()
    {
        if (!(scoreMode.NeedsScores()))
            Debug.Fail("scoreMode.NeedsScores()");
        if (!(Iterating()))
            Debug.Fail(state);
        float score = @in.Score();
        if (!(!Float.IsNaN(score)))
            Debug.Fail("NaN score for in=" + @in);
        if (!(lastShallowTarget == -1 || score <= GetMaxScore(DocID())))
            Debug.Fail("lastShallowTarget==-1||score<=GetMaxScore(DocID())");
        if (!(Float.Compare(score, 0F) >= 0))
            Debug.Fail(score);
        return score;
    }

    public override Collection<ChildScorable> GetChildren()
    {
        // We cannot hide that we hold a single child, else
        // collectors (e.g. ToParentBlockJoinCollector) that
        // need to walk the scorer tree will miss/skip the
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
        if (!(@in != null))
            Debug.Fail("@in!=null");
        return new AnonymousDocIdSetIterator(this);
    }

    private sealed class AnonymousDocIdSetIterator : DocIdSetIterator
    {
        public override int DocID()
        {
            if (!(this.@in.DocID() == this.pclass.@in.DocID()))
                Debug.Fail("this.@in.DocID()==@in.DocID()");
            return this.pclass.@in.DocID();
        }

        public override int NextDoc()
        {
            if (!(this.pclass.state != IteratorState.FINISHED))
                Debug.Fail("nextDoc() called after NO_MORE_DOCS");
            if (!(DocID() + 1 >= this.pclass.lastShallowTarget))
                Debug.Fail("DocID()+1>=lastShallowTarget");
            int nextDoc = this.pclass.@in.NextDoc();
            if (!(nextDoc > this.pclass.doc))
                Debug.Fail("backwards nextDoc from " + this.pclass.doc + " to " + nextDoc + " " + this.pclass.@in);
            if (nextDoc == DocIdSetIterator.NO_MORE_DOCS)
            {
                this.pclass.state = IteratorState.FINISHED;
            }
            else
            {
                this.pclass.state = IteratorState.ITERATING;
            }

            if (!(this.pclass.@in.DocID() == nextDoc))
                Debug.Fail("@in.DocID()==nextDoc");
            if (!(this.@in.DocID() == this.pclass.@in.DocID()))
                Debug.Fail("this.@in.DocID()==@in.DocID()");
            return this.pclass.doc = nextDoc;
        }

        public override int Advance(int target)
        {
            if (!(this.pclass.state != IteratorState.FINISHED))
                Debug.Fail("advance() called after NO_MORE_DOCS");
            if (!(target > this.pclass.doc))
                Debug.Fail("target must be > docID(), got " + target + " <= " + this.pclass.doc);
            if (!(target >= this.pclass.lastShallowTarget))
                Debug.Fail("target>=lastShallowTarget");
            int advanced = this.pclass.@in.Advance(target);
            if (!(advanced >= target))
                Debug.Fail("backwards advance from: " + target + " to: " + advanced);
            if (advanced == DocIdSetIterator.NO_MORE_DOCS)
            {
                this.pclass.state = IteratorState.FINISHED;
            }
            else
            {
                this.pclass.state = IteratorState.ITERATING;
            }

            if (!(this.pclass.@in.DocID() == advanced))
                Debug.Fail(this.pclass.@in.DocID() + " != " + advanced + " in " + this.pclass.@in);
            if (!(this.@in.DocID() == this.pclass.@in.DocID()))
                Debug.Fail("this.@in.DocID()==@in.DocID()");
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
        if (!(inApproximation.DocID() == doc))
            Debug.Fail("inApproximation.DocID()==doc");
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
            if (!(this.pclass.state != IteratorState.FINISHED))
                Debug.Fail("advance() called after NO_MORE_DOCS");
            if (!(DocID() + 1 >= this.pclass.lastShallowTarget))
                Debug.Fail("DocID()+1>=lastShallowTarget");
            int nextDoc = inApproximation.NextDoc();
            if (!(nextDoc > this.pclass.doc))
                Debug.Fail("backwards advance from: " + this.pclass.doc + " to: " + nextDoc);
            if (nextDoc == NO_MORE_DOCS)
            {
                this.pclass.state = IteratorState.FINISHED;
            }
            else
            {
                this.pclass.state = IteratorState.APPROXIMATING;
            }

            if (!(inApproximation.DocID() == nextDoc))
                Debug.Fail("inApproximation.DocID()==nextDoc");
            return this.pclass.doc = nextDoc;
        }

        public override int Advance(int target)
        {
            if (!(this.pclass.state != IteratorState.FINISHED))
                Debug.Fail("advance() called after NO_MORE_DOCS");
            if (!(target > this.pclass.doc))
                Debug.Fail("target must be > docID(), got " + target + " <= " + this.pclass.doc);
            if (!(target >= this.pclass.lastShallowTarget))
                Debug.Fail("target>=lastShallowTarget");
            int advanced = inApproximation.Advance(target);
            if (!(advanced >= target))
                Debug.Fail("backwards advance from: " + target + " to: " + advanced);
            if (advanced == NO_MORE_DOCS)
            {
                this.pclass.state = IteratorState.FINISHED;
            }
            else
            {
                this.pclass.state = IteratorState.APPROXIMATING;
            }

            if (!(inApproximation.DocID() == advanced))
                Debug.Fail("inApproximation.DocID()==advanced");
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
            if (!(this.pclass.state == IteratorState.APPROXIMATING))
                Debug.Fail(this.pclass.state);
            bool matches = this.pclass.@in.Matches();
            if (matches)
            {
                if (!(this.@in.GetEnumerator().DocID() == inApproximation.DocID()))
                    Debug.Fail("Approximation and scorer don't advance synchronously");
                this.pclass.doc = inApproximation.DocID();
                this.pclass.state = IteratorState.ITERATING;
            }

            return matches;
        }

        public override float MatchCost()
        {
            float matchCost = this.pclass.@in.MatchCost();
            if (!(!Float.IsNaN(matchCost)))
                Debug.Fail("!Float.IsNaN(matchCost)");
            if (!(matchCost >= 0))
                Debug.Fail("matchCost>=0");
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