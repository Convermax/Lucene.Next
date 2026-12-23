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

namespace Lucene.Queries.Spans;
internal class AssertingSpans : Spans
{
    internal readonly Spans @in;
    internal int doc = -1;
    /// <summary>
    /// tracks current state of this spans
    /// </summary>
    internal enum State
    {
        /// <summary>
        /// document iteration has not yet begun ({@link #docID()} = -1)
        /// </summary>
        DOC_START,
        /// <summary>
        /// two-phase iterator has moved to a new docid, but {@link TwoPhaseIterator#matches()} has not
        /// been called or it returned false (so you should not do things with the enum)
        /// </summary>
        DOC_UNVERIFIED,
        /// <summary>
        /// iterator set to a valid docID, but position iteration has not yet begun ({@link
        /// #startPosition() == -1})
        /// </summary>
        POS_START,
        /// <summary>
        /// iterator set to a valid docID, and positioned (-1 < { @ link # startPosition ( ) } < { @ link / / / # NO_MORE_POSITIONS } )
        /// </summary>
        ITERATING,
        /// <summary>
        /// positions exhausted ({@link #startPosition()} = {@link #NO_MORE_POSITIONS})
        /// </summary>
        POS_FINISHED,
        /// <summary>
        /// documents exhausted ({@link #docID()} = {@link #NO_MORE_DOCS})
        /// </summary>
        DOC_FINISHED
    }

    internal State state = State.DOC_START;
    internal AssertingSpans(Spans @in)
    {
        this.@in = @in;
    }

    public override int NextStartPosition()
    {
        if (Asserts.Enabled && !(state != State.DOC_START))
            throw new InvalidOperationException("invalid position access, state=" + state + ": " + @in);
        if (Asserts.Enabled && !(state != State.DOC_FINISHED))
            throw new InvalidOperationException("invalid position access, state=" + state + ": " + @in);
        if (Asserts.Enabled && !(state != State.DOC_UNVERIFIED))
            throw new InvalidOperationException("invalid position access, state=" + state + ": " + @in);
        CheckCurrentPositions();
        // move to next position
        int prev = @in.StartPosition();
        int start = @in.NextStartPosition();
        if (Asserts.Enabled && !(start >= prev))
            throw new InvalidOperationException("invalid startPosition (positions went backwards, previous=" + prev + "): " + @in);
        // transition state if necessary
        if (start == NO_MORE_POSITIONS)
        {
            state = State.POS_FINISHED;
        }
        else
        {
            state = State.ITERATING;
        }

        // check new positions
        CheckCurrentPositions();
        return start;
    }

    private void CheckCurrentPositions()
    {
        int start = @in.StartPosition();
        int end = @in.EndPosition();
        if (state == State.DOC_START || state == State.DOC_UNVERIFIED || state == State.POS_START)
        {
            if (Asserts.Enabled && !(start == -1))
                throw new InvalidOperationException("invalid startPosition (should be -1): " + @in);
            if (Asserts.Enabled && !(end == -1))
                throw new InvalidOperationException("invalid endPosition (should be -1): " + @in);
        }
        else if (state == State.POS_FINISHED)
        {
            if (Asserts.Enabled && !(start == NO_MORE_POSITIONS))
                throw new InvalidOperationException("invalid startPosition (should be NO_MORE_POSITIONS): " + @in);
            if (Asserts.Enabled && !(end == NO_MORE_POSITIONS))
                throw new InvalidOperationException("invalid endPosition (should be NO_MORE_POSITIONS): " + @in);
        }
        else
        {
            if (Asserts.Enabled && !(start >= 0))
                throw new InvalidOperationException("invalid startPosition (negative): " + @in);
            if (Asserts.Enabled && !(start <= end))
                throw new InvalidOperationException("invalid startPosition (> endPosition): " + @in);
        }
    }

    public override int StartPosition()
    {
        CheckCurrentPositions();
        return @in.StartPosition();
    }

    public override int EndPosition()
    {
        CheckCurrentPositions();
        return @in.EndPosition();
    }

    public override int Width()
    {
        if (Asserts.Enabled && !(state == State.ITERATING))
            throw new InvalidOperationException("state==State.ITERATING");
        int distance = @in.Width();
        if (Asserts.Enabled && !(distance >= 0))
            throw new InvalidOperationException("distance>=0");
        return distance;
    }

    public override void Collect(SpanCollector collector)
    {
        if (Asserts.Enabled && !(state == State.ITERATING))
            throw new InvalidOperationException("collect() called in illegal state: " + state + ": " + @in);
        @in.Collect(collector);
    }

    public override int DocID()
    {
        int doc = @in.DocID();
        if (Asserts.Enabled && !(doc == this.doc))
            throw new InvalidOperationException("broken docID() impl: docID() = " + doc + ", but next/advance last returned: " + this.doc + ": " + @in);
        return doc;
    }

    public override int NextDoc()
    {
        if (Asserts.Enabled && !(state != State.DOC_FINISHED))
            throw new InvalidOperationException("nextDoc() called after NO_MORE_DOCS: " + @in);
        int nextDoc = @in.NextDoc();
        if (Asserts.Enabled && !(nextDoc > doc))
            throw new InvalidOperationException("backwards nextDoc from " + doc + " to " + nextDoc + ": " + @in);
        if (nextDoc == NO_MORE_DOCS)
        {
            state = State.DOC_FINISHED;
        }
        else
        {
            if (Asserts.Enabled && !(@in.StartPosition() == -1))
                throw new InvalidOperationException("invalid initial startPosition() [should be -1]: " + @in);
            if (Asserts.Enabled && !(@in.EndPosition() == -1))
                throw new InvalidOperationException("invalid initial endPosition() [should be -1]: " + @in);
            state = State.POS_START;
        }

        doc = nextDoc;
        return DocID();
    }

    public override int Advance(int target)
    {
        if (Asserts.Enabled && !(state != State.DOC_FINISHED))
            throw new InvalidOperationException("advance() called after NO_MORE_DOCS: " + @in);
        if (Asserts.Enabled && !(target > doc))
            throw new InvalidOperationException("target must be > docID(), got " + target + " <= " + doc + ": " + @in);
        int advanced = @in.Advance(target);
        if (Asserts.Enabled && !(advanced >= target))
            throw new InvalidOperationException("backwards advance from: " + target + " to: " + advanced + ": " + @in);
        if (advanced == NO_MORE_DOCS)
        {
            state = State.DOC_FINISHED;
        }
        else
        {
            if (Asserts.Enabled && !(@in.StartPosition() == -1))
                throw new InvalidOperationException("invalid initial startPosition() [should be -1]: " + @in);
            if (Asserts.Enabled && !(@in.EndPosition() == -1))
                throw new InvalidOperationException("invalid initial endPosition() [should be -1]: " + @in);
            state = State.POS_START;
        }

        doc = advanced;
        return DocID();
    }

    public override string ToString()
    {
        return "Asserting(" + @in + ")";
    }

    public override long Cost()
    {
        return @in.Cost();
    }

    public override float PositionsCost()
    {
        float cost = @in.PositionsCost();
        if (Asserts.Enabled && !(!float.IsNaN(cost)))
            throw new InvalidOperationException("positionsCost() should not be NaN");
        if (Asserts.Enabled && !(cost > 0))
            throw new InvalidOperationException("positionsCost() must be positive");
        return cost;
    }

    public override TwoPhaseIterator AsTwoPhaseIterator()
    {
        TwoPhaseIterator iterator = @in.AsTwoPhaseIterator();
        if (iterator == null)
        {
            return null;
        }

        return new AssertingTwoPhaseView(this, iterator);
    }

    internal class AssertingTwoPhaseView : TwoPhaseIterator
    {
        internal readonly TwoPhaseIterator @in;
        internal int lastDoc = -1;
        internal AssertingTwoPhaseView(AssertingSpans pclass, TwoPhaseIterator iterator) : base(new AssertingDISI(pclass, iterator.Approximation()))
        {
            this.pclass = pclass;
            this.@in = iterator;
        }

        public override bool Matches()
        {
            if (approximation.DocID() == -1 || approximation.DocID() == NO_MORE_DOCS)
            {
                throw new InvalidOperationException("matches() should not be called on doc ID " + approximation.DocID());
            }

            if (lastDoc == approximation.DocID())
            {
                throw new InvalidOperationException("matches() has been called twice on doc ID " + approximation.DocID());
            }

            lastDoc = approximation.DocID();
            bool v = @in.Matches();
            if (v)
            {
                this.pclass.state = State.POS_START;
            }

            return v;
        }

        public override float MatchCost()
        {
            float cost = @in.MatchCost();
            if (float.IsNaN(cost))
            {
                throw new InvalidOperationException("matchCost()=" + cost + " should not be NaN on doc ID " + approximation.DocID());
            }

            if (cost < 0)
            {
                throw new InvalidOperationException("matchCost()=" + cost + " should be non negative on doc ID " + approximation.DocID());
            }

            return cost;
        }

        private readonly AssertingSpans pclass;
    }

    internal class AssertingDISI : FilterDocIdSetIterator
    {
        internal AssertingDISI(AssertingSpans pclass, DocIdSetIterator @in) : base(@in)
        {
            this.pclass = pclass;
        }

        public override int DocID()
        {
            if (Asserts.Enabled && !(@in.DocID() == pclass.DocID()))
                throw new InvalidOperationException("@in.DocID()==this.DocID()");
            return @in.DocID();
        }

        public override int NextDoc()
        {
            if (Asserts.Enabled && !(this.pclass.state != State.DOC_FINISHED))
                throw new InvalidOperationException("nextDoc() called after NO_MORE_DOCS: " + @in);
            int nextDoc = @in.NextDoc();
            if (Asserts.Enabled && !(nextDoc > this.pclass.doc))
                throw new InvalidOperationException("backwards nextDoc from " + this.pclass.doc + " to " + nextDoc + ": " + @in);
            if (nextDoc == DocIdSetIterator.NO_MORE_DOCS)
            {
                this.pclass.state = State.DOC_FINISHED;
            }
            else
            {
                this.pclass.state = State.DOC_UNVERIFIED;
            }

            this.pclass.doc = nextDoc;
            return DocID();
        }

        public override int Advance(int target)
        {
            if (Asserts.Enabled && !(this.pclass.state != State.DOC_FINISHED))
                throw new InvalidOperationException("advance() called after NO_MORE_DOCS: " + @in);
            if (Asserts.Enabled && !(target > this.pclass.doc))
                throw new InvalidOperationException("target must be > docID(), got " + target + " <= " + this.pclass.doc + ": " + @in);
            int advanced = @in.Advance(target);
            if (Asserts.Enabled && !(advanced >= target))
                throw new InvalidOperationException("backwards advance from: " + target + " to: " + advanced + ": " + @in);
            if (advanced == DocIdSetIterator.NO_MORE_DOCS)
            {
                this.pclass.state = State.DOC_FINISHED;
            }
            else
            {
                this.pclass.state = State.DOC_UNVERIFIED;
            }

            this.pclass.doc = advanced;
            return DocID();
        }

        private readonly AssertingSpans pclass;
    }
}