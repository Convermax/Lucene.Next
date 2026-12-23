using Lucene.Search;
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

namespace Lucene.Tests.Search;
public class AssertingScorer : Scorer
{
    internal enum IteratorState
    {
        APPROXIMATING,
        ITERATING,
        SHALLOW_ADVANCING,
        FINISHED
    }

    /// <summary>
    /// Wrap the given scorer with additional checks.
    /// </summary>
    /// <param name = "other">the scorer</param>
    /// <param name = "canScore">whether the scorer is allowed to compute scores, typically true for scoring
    ///     clauses of the query if the collector needs scores</param>
    /// <param name = "canSetMinCompetitiveScore">whether the scorer is allowed to set min competitive scores,
    ///     typically true if the score mode is TOP_SCORES and this scorer is the top-level scoring
    ///     clause</param>
    public static Scorer Wrap(Scorer other, bool canScore, bool canSetMinCompetitiveScore)
    {
        if (other == null)
        {
            return null;
        }

        return new AssertingScorer(other, canScore, canSetMinCompetitiveScore);
    }

    internal readonly Scorer @in;
    internal readonly bool canScore;
    internal readonly bool canSetMinCompetitiveScore;
    internal IteratorState state = IteratorState.ITERATING;
    internal int doc;
    internal float minCompetitiveScore = 0;
    internal int lastShallowTarget = -1;
    private AssertingScorer(Scorer @in, bool canScore, bool canSetMinCompetitiveScore)
    {
        this.@in = @in;
        this.canScore = canScore;
        this.canSetMinCompetitiveScore = canSetMinCompetitiveScore;
        this.doc = @in.DocID();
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
        if (Asserts.Enabled && !(canScore))
            throw new InvalidOperationException("canScore");
        if (Asserts.Enabled && !(canSetMinCompetitiveScore))
            throw new InvalidOperationException("canSetMinCompetitiveScore");
        if (Asserts.Enabled && !(!float.IsNaN(score)))
            throw new InvalidOperationException("Float.IsNaN(score)==false");
        if (Asserts.Enabled && !(score >= minCompetitiveScore))
            throw new InvalidOperationException("score>=minCompetitiveScore");
        @in.SetMinCompetitiveScore(score);
        minCompetitiveScore = score;
    }

    public override int AdvanceShallow(int target)
    {
        if (Asserts.Enabled && !(canScore))
            throw new InvalidOperationException("canScore");
        if (Asserts.Enabled && !(target >= lastShallowTarget))
            throw new InvalidOperationException("called on decreasing targets: target = " + target + " < last target = " + lastShallowTarget);
        if (Asserts.Enabled && !(target >= DocID()))
            throw new InvalidOperationException("target = " + target + " < docID = " + DocID());
        int upTo = @in.AdvanceShallow(target);
        if (Asserts.Enabled && !(upTo >= target))
            throw new InvalidOperationException("upTo = " + upTo + " < target = " + target);
        lastShallowTarget = target;
        state = target != doc ? IteratorState.SHALLOW_ADVANCING : state;
        return upTo;
    }

    public override float GetMaxScore(int upTo)
    {
        if (Asserts.Enabled && !(canScore))
            throw new InvalidOperationException("canScore");
        if (Asserts.Enabled && !(upTo >= lastShallowTarget))
            throw new InvalidOperationException("uTo = " + upTo + " < last target = " + lastShallowTarget);
        if (Asserts.Enabled && !(DocID() >= 0 || lastShallowTarget >= 0))
            throw new InvalidOperationException("Cannot get max scores until the iterator is positioned or advanceShallow has been called");
        float maxScore = @in.GetMaxScore(upTo);
        return maxScore;
    }

    public override float Score()
    {
        if (Asserts.Enabled && !(canScore))
            throw new InvalidOperationException("canScore");
        if (Asserts.Enabled && !(Iterating()))
            throw new InvalidOperationException(Convert.ToString(state));
        float score = @in.Score();
        if (Asserts.Enabled && !(!float.IsNaN(score)))
            throw new InvalidOperationException("NaN score for in=" + @in);
        if (Asserts.Enabled && !(lastShallowTarget == -1 || score <= GetMaxScore(DocID())))
            throw new InvalidOperationException("lastShallowTarget==-1||score<=GetMaxScore(DocID())");
        if (Asserts.Enabled && !(FloatUtils.Compare(score, 0F) >= 0))
            throw new InvalidOperationException(Convert.ToString(score));
        return score;
    }

    public override ICollection<ChildScorable> GetChildren()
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
        if (Asserts.Enabled && !(@in != null))
            throw new InvalidOperationException("@in!=null");
        return new AnonymousFilterDocIdSetIterator(@in, this);
    }

    private sealed class AnonymousFilterDocIdSetIterator : FilterDocIdSetIterator
    {
        public override int DocID()
        {
            if (Asserts.Enabled && !(this.@in.DocID() == @in.DocID()))
                throw new InvalidOperationException("this.@in.DocID()==@in.DocID()");
            return @in.DocID();
        }

        public override int NextDoc()
        {
            if (Asserts.Enabled && !(this.pclass.state != IteratorState.FINISHED))
                throw new InvalidOperationException("nextDoc() called after NO_MORE_DOCS");
            if (Asserts.Enabled && !(DocID() + 1 >= this.pclass.lastShallowTarget))
                throw new InvalidOperationException("DocID()+1>=lastShallowTarget");
            int nextDoc = @in.NextDoc();
            if (Asserts.Enabled && !(nextDoc > this.pclass.doc))
                throw new InvalidOperationException("backwards nextDoc from " + this.pclass.doc + " to " + nextDoc + " " + @in);
            if (nextDoc == DocIdSetIterator.NO_MORE_DOCS)
            {
                this.pclass.state = IteratorState.FINISHED;
            }
            else
            {
                this.pclass.state = IteratorState.ITERATING;
            }

            if (Asserts.Enabled && !(@in.DocID() == nextDoc))
                throw new InvalidOperationException("@in.DocID()==nextDoc");
            if (Asserts.Enabled && !(this.@in.DocID() == @in.DocID()))
                throw new InvalidOperationException("this.@in.DocID()==@in.DocID()");
            return this.pclass.doc = nextDoc;
        }

        public override int Advance(int target)
        {
            if (Asserts.Enabled && !(this.pclass.state != IteratorState.FINISHED))
                throw new InvalidOperationException("advance() called after NO_MORE_DOCS");
            if (Asserts.Enabled && !(target > this.pclass.doc))
                throw new InvalidOperationException("target must be > docID(), got " + target + " <= " + this.pclass.doc);
            if (Asserts.Enabled && !(target >= this.pclass.lastShallowTarget))
                throw new InvalidOperationException("target>=lastShallowTarget");
            int advanced = @in.Advance(target);
            if (Asserts.Enabled && !(advanced >= target))
                throw new InvalidOperationException("backwards advance from: " + target + " to: " + advanced);
            if (advanced == DocIdSetIterator.NO_MORE_DOCS)
            {
                this.pclass.state = IteratorState.FINISHED;
            }
            else
            {
                this.pclass.state = IteratorState.ITERATING;
            }

            if (Asserts.Enabled && !(@in.DocID() == advanced))
                throw new InvalidOperationException(@in.DocID() + " != " + advanced + " in " + @in);
            if (Asserts.Enabled && !(this.@in.DocID() == @in.DocID()))
                throw new InvalidOperationException("this.@in.DocID()==@in.DocID()");
            return this.pclass.doc = advanced;
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            if (Asserts.Enabled && !(DocID() != -1))
                throw new InvalidOperationException("DocID()!=-1");
            if (Asserts.Enabled && !(offset <= DocID()))
                throw new InvalidOperationException("offset<=DocID()");
            @in.IntoBitSet(upTo, bitSet, offset);
            if (Asserts.Enabled && !(DocID() >= upTo))
                throw new InvalidOperationException("DocID()>=upTo");
        }

        public override int DocIDRunEnd()
        {
            if (Asserts.Enabled && !(this.pclass.state == IteratorState.ITERATING))
                throw new InvalidOperationException("state==IteratorState.ITERATING");
            int nextNonMatchingDocID = @in.DocIDRunEnd();
            if (Asserts.Enabled && !(nextNonMatchingDocID > DocID()))
                throw new InvalidOperationException("nextNonMatchingDocID>DocID()");
            return nextNonMatchingDocID;
        }

        private readonly Lucene.Search.DocIdSetIterator @in;
        private readonly AssertingScorer pclass;
        public AnonymousFilterDocIdSetIterator(Lucene.Search.DocIdSetIterator @in, AssertingScorer pclass) : base(@in)
        {
            this.@in = @in;
            this.pclass = pclass;
            this.@in = @in;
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
        if (Asserts.Enabled && !(inApproximation.DocID() == doc))
            throw new InvalidOperationException("inApproximation.DocID()==doc");
        DocIdSetIterator assertingApproximation = new AnonymousFilterDocIdSetIterator1(inApproximation, this);
        return new AnonymousTwoPhaseIterator(assertingApproximation, this, inApproximation, @in);
    }

    private sealed class AnonymousFilterDocIdSetIterator1 : FilterDocIdSetIterator
    {
        public override int NextDoc()
        {
            if (Asserts.Enabled && !(this.pclass.state != IteratorState.FINISHED))
                throw new InvalidOperationException("advance() called after NO_MORE_DOCS");
            if (Asserts.Enabled && !(DocID() + 1 >= this.pclass.lastShallowTarget))
                throw new InvalidOperationException("DocID()+1>=lastShallowTarget");
            int nextDoc = inApproximation.NextDoc();
            if (Asserts.Enabled && !(nextDoc > this.pclass.doc))
                throw new InvalidOperationException("backwards advance from: " + this.pclass.doc + " to: " + nextDoc);
            if (nextDoc == NO_MORE_DOCS)
            {
                this.pclass.state = IteratorState.FINISHED;
            }
            else
            {
                this.pclass.state = IteratorState.APPROXIMATING;
            }

            if (Asserts.Enabled && !(inApproximation.DocID() == nextDoc))
                throw new InvalidOperationException("inApproximation.DocID()==nextDoc");
            return this.pclass.doc = nextDoc;
        }

        public override int Advance(int target)
        {
            if (Asserts.Enabled && !(this.pclass.state != IteratorState.FINISHED))
                throw new InvalidOperationException("advance() called after NO_MORE_DOCS");
            if (Asserts.Enabled && !(target > this.pclass.doc))
                throw new InvalidOperationException("target must be > docID(), got " + target + " <= " + this.pclass.doc);
            if (Asserts.Enabled && !(target >= this.pclass.lastShallowTarget))
                throw new InvalidOperationException("target>=lastShallowTarget");
            int advanced = inApproximation.Advance(target);
            if (Asserts.Enabled && !(advanced >= target))
                throw new InvalidOperationException("backwards advance from: " + target + " to: " + advanced);
            if (advanced == NO_MORE_DOCS)
            {
                this.pclass.state = IteratorState.FINISHED;
            }
            else
            {
                this.pclass.state = IteratorState.APPROXIMATING;
            }

            if (Asserts.Enabled && !(inApproximation.DocID() == advanced))
                throw new InvalidOperationException("inApproximation.DocID()==advanced");
            return this.pclass.doc = advanced;
        }

        private readonly Lucene.Search.DocIdSetIterator inApproximation;
        private readonly AssertingScorer pclass;
        public AnonymousFilterDocIdSetIterator1(Lucene.Search.DocIdSetIterator inApproximation, AssertingScorer pclass) : base(inApproximation)
        {
            this.inApproximation = inApproximation;
            this.pclass = pclass;
        }
    }

    private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
    {
        public override bool Matches()
        {
            if (Asserts.Enabled && !(this.pclass.state == IteratorState.APPROXIMATING))
                throw new InvalidOperationException(this.pclass.state.ToString());
            bool matches = @in.Matches();
            if (matches)
            {
                if (Asserts.Enabled && !(this.pclass.@in.GetEnumerator().DocID() == inApproximation.DocID()))
                    throw new InvalidOperationException("Approximation and scorer don't advance synchronously");
                this.pclass.doc = inApproximation.DocID();
                this.pclass.state = IteratorState.ITERATING;
            }

            return matches;
        }

        public override float MatchCost()
        {
            float matchCost = @in.MatchCost();
            if (Asserts.Enabled && !(!float.IsNaN(matchCost)))
                throw new InvalidOperationException("!Float.IsNaN(matchCost)");
            if (Asserts.Enabled && !(matchCost >= 0))
                throw new InvalidOperationException("matchCost>=0");
            return matchCost;
        }

        public override int DocIDRunEnd()
        {
            if (Asserts.Enabled && !(this.pclass.state == IteratorState.APPROXIMATING || this.pclass.state == IteratorState.ITERATING))
                throw new InvalidOperationException(this.pclass.state.ToString());
            int runEnd = @in.DocIDRunEnd();
            // >= not >: a two-phase iterator's current doc is not necessarily a match, so
            // runEnd == docID() ("no known run") is legal, unlike the DocIdSetIterator variant.
            if (Asserts.Enabled && !(runEnd >= inApproximation.DocID()))
                throw new InvalidOperationException("docIDRunEnd() " + runEnd + " < approximation docID " + inApproximation.DocID());
            return runEnd;
        }

        public override string ToString()
        {
            return "AssertingScorer@asTwoPhaseIterator(" + this.pclass.@in + ")";
        }

        private readonly Lucene.Search.DocIdSetIterator assertingApproximation;
        private readonly AssertingScorer pclass;
        private readonly DocIdSetIterator inApproximation;
        private readonly TwoPhaseIterator @in;
        public AnonymousTwoPhaseIterator(Lucene.Search.DocIdSetIterator assertingApproximation, AssertingScorer pclass, DocIdSetIterator inApproximation, TwoPhaseIterator @in) : base(assertingApproximation)
        {
            this.assertingApproximation = assertingApproximation;
            this.pclass = pclass;
            this.inApproximation = inApproximation;
            this.@in = @in;
        }
    }

    public override void NextDocsAndScores(int upTo, Bits liveDocs, DocAndFloatFeatureBuffer buffer)
    {
        if (Asserts.Enabled && !(doc != -1))
            throw new InvalidOperationException("doc!=-1");
        @in.NextDocsAndScores(upTo, liveDocs, buffer);
        if (doc != @in.GetEnumerator().DocID())
        {
            doc = @in.GetEnumerator().DocID();
            if (doc == DocIdSetIterator.NO_MORE_DOCS)
            {
                state = IteratorState.FINISHED;
            }
            else
            {
                state = IteratorState.ITERATING;
            }
        }

        if (Asserts.Enabled && !(buffer.size != 0 || doc >= upTo))
            throw new InvalidOperationException("An empty buffer means that no doc is left before upTo=" + upTo + ", but the iterator is on doc=" + doc + ". Implementations that filter the buffer, e.g. on liveDocs, must keep loading" + " batches until one is non-empty.");
    }
}