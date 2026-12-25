using Lucene.Search;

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
        DocStart,
        /// <summary>
        /// two-phase iterator has moved to a new docid, but {@link TwoPhaseIterator#matches()} has not
        /// been called or it returned false (so you should not do things with the enum)
        /// </summary>
        DocUnverified,
        /// <summary>
        /// iterator set to a valid docID, but position iteration has not yet begun ({@link
        /// #startPosition() == -1})
        /// </summary>
        PosStart,
        /// <summary>
        /// iterator set to a valid docID, and positioned (-1 < { @ link # startPosition ( ) } < { @ link / / / # NO_MORE_POSITIONS } )
        /// </summary>
        Iterating,
        /// <summary>
        /// positions exhausted ({@link #startPosition()} = {@link #NoMorePositions})
        /// </summary>
        PosFinished,
        /// <summary>
        /// documents exhausted ({@link #docID()} = {@link #NoMoreDocs})
        /// </summary>
        DocFinished
    }

    internal State state = State.DocStart;
    internal AssertingSpans(Spans @in)
    {
        this.@in = @in;
    }

    public override int NextStartPosition()
    {
        if (Asserts.Enabled && !(state != State.DocStart))
            throw new InvalidOperationException("invalid position access, state=" + state.Name() + ": " + @in);
        if (Asserts.Enabled && !(state != State.DocFinished))
            throw new InvalidOperationException("invalid position access, state=" + state.Name() + ": " + @in);
        if (Asserts.Enabled && !(state != State.DocUnverified))
            throw new InvalidOperationException("invalid position access, state=" + state.Name() + ": " + @in);
        CheckCurrentPositions();
        // move to next position
        int prev = @in.StartPosition;
        int start = @in.NextStartPosition();
        if (Asserts.Enabled && !(start >= prev))
            throw new InvalidOperationException("invalid startPosition (positions went backwards, previous=" + prev + "): " + @in);
        // transition state if necessary
        if (start == NoMorePositions)
        {
            state = State.PosFinished;
        }
        else
        {
            state = State.Iterating;
        }

        // check new positions
        CheckCurrentPositions();
        return start;
    }

    private void CheckCurrentPositions()
    {
        int start = @in.StartPosition;
        int end = @in.EndPosition;
        if (state == State.DocStart || state == State.DocUnverified || state == State.PosStart)
        {
            if (Asserts.Enabled && !(start == -1))
                throw new InvalidOperationException("invalid startPosition (should be -1): " + @in);
            if (Asserts.Enabled && !(end == -1))
                throw new InvalidOperationException("invalid endPosition (should be -1): " + @in);
        }
        else if (state == State.PosFinished)
        {
            if (Asserts.Enabled && !(start == NoMorePositions))
                throw new InvalidOperationException("invalid startPosition (should be NO_MORE_POSITIONS): " + @in);
            if (Asserts.Enabled && !(end == NoMorePositions))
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

    public override int StartPosition
    {
        get
        {
            CheckCurrentPositions();
            return @in.StartPosition;
        }
    }

    public override int EndPosition
    {
        get
        {
            CheckCurrentPositions();
            return @in.EndPosition;
        }
    }

    public override int Width
    {
        get
        {
            if (Asserts.Enabled && !(state == State.Iterating))
                throw new InvalidOperationException("state==State.ITERATING");
            int distance = @in.Width;
            if (Asserts.Enabled && !(distance >= 0))
                throw new InvalidOperationException("distance>=0");
            return distance;
        }
    }

    public override void Collect(ISpanCollector collector)
    {
        if (Asserts.Enabled && !(state == State.Iterating))
            throw new InvalidOperationException("collect() called in illegal state: " + state.Name() + ": " + @in);
        @in.Collect(collector);
    }

    public override int DocID
    {
        get
        {
            int doc = @in.DocID;
            if (Asserts.Enabled && !(doc == this.doc))
                throw new InvalidOperationException("broken docID() impl: docID() = " + doc + ", but next/advance last returned: " + this.doc + ": " + @in);
            return doc;
        }
    }

    public override int NextDoc()
    {
        if (Asserts.Enabled && !(state != State.DocFinished))
            throw new InvalidOperationException("nextDoc() called after NO_MORE_DOCS: " + @in);
        int nextDoc = @in.NextDoc();
        if (Asserts.Enabled && !(nextDoc > doc))
            throw new InvalidOperationException("backwards nextDoc from " + doc + " to " + nextDoc + ": " + @in);
        if (nextDoc == NoMoreDocs)
        {
            state = State.DocFinished;
        }
        else
        {
            if (Asserts.Enabled && !(@in.StartPosition == -1))
                throw new InvalidOperationException("invalid initial startPosition() [should be -1]: " + @in);
            if (Asserts.Enabled && !(@in.EndPosition == -1))
                throw new InvalidOperationException("invalid initial endPosition() [should be -1]: " + @in);
            state = State.PosStart;
        }

        doc = nextDoc;
        return DocID;
    }

    public override int Advance(int target)
    {
        if (Asserts.Enabled && !(state != State.DocFinished))
            throw new InvalidOperationException("advance() called after NO_MORE_DOCS: " + @in);
        if (Asserts.Enabled && !(target > doc))
            throw new InvalidOperationException("target must be > docID(), got " + target + " <= " + doc + ": " + @in);
        int advanced = @in.Advance(target);
        if (Asserts.Enabled && !(advanced >= target))
            throw new InvalidOperationException("backwards advance from: " + target + " to: " + advanced + ": " + @in);
        if (advanced == NoMoreDocs)
        {
            state = State.DocFinished;
        }
        else
        {
            if (Asserts.Enabled && !(@in.StartPosition == -1))
                throw new InvalidOperationException("invalid initial startPosition() [should be -1]: " + @in);
            if (Asserts.Enabled && !(@in.EndPosition == -1))
                throw new InvalidOperationException("invalid initial endPosition() [should be -1]: " + @in);
            state = State.PosStart;
        }

        doc = advanced;
        return DocID;
    }

    public override string ToString()
    {
        return "Asserting(" + @in + ")";
    }

    public override long Cost => @in.Cost;

    public override float PositionsCost
    {
        get
        {
            float cost = @in.PositionsCost;
            if (Asserts.Enabled && !(!float.IsNaN(cost)))
                throw new InvalidOperationException("positionsCost() should not be NaN");
            if (Asserts.Enabled && !(cost > 0))
                throw new InvalidOperationException("positionsCost() must be positive");
            return cost;
        }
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
        internal AssertingTwoPhaseView(AssertingSpans pclass, TwoPhaseIterator iterator) : base(new AssertingDISI(pclass, iterator.Approximation))
        {
            this.pclass = pclass;
            this.@in = iterator;
        }

        public override bool Matches()
        {
            if (approximation.DocID == -1 || approximation.DocID == NoMoreDocs)
            {
                throw new InvalidOperationException("matches() should not be called on doc ID " + approximation.DocID);
            }

            if (lastDoc == approximation.DocID)
            {
                throw new InvalidOperationException("matches() has been called twice on doc ID " + approximation.DocID);
            }

            lastDoc = approximation.DocID;
            bool v = @in.Matches();
            if (v)
            {
                this.pclass.state = State.PosStart;
            }

            return v;
        }

        public override float MatchCost
        {
            get
            {
                float cost = @in.MatchCost;
                if (float.IsNaN(cost))
                {
                    throw new InvalidOperationException("matchCost()=" + cost + " should not be NaN on doc ID " + approximation.DocID);
                }

                if (cost < 0)
                {
                    throw new InvalidOperationException("matchCost()=" + cost + " should be non negative on doc ID " + approximation.DocID);
                }

                return cost;
            }
        }

        private readonly AssertingSpans pclass;
    }

    internal class AssertingDISI : FilterDocIdSetIterator
    {
        internal AssertingDISI(AssertingSpans pclass, DocIdSetIterator @in) : base(@in)
        {
            this.pclass = pclass;
        }

        public override int DocID
        {
            get
            {
                if (Asserts.Enabled && !(@in.DocID == pclass.DocID))
                    throw new InvalidOperationException("@in.DocID()==this.DocID()");
                return @in.DocID;
            }
        }

        public override int NextDoc()
        {
            if (Asserts.Enabled && !(this.pclass.state != State.DocFinished))
                throw new InvalidOperationException("nextDoc() called after NO_MORE_DOCS: " + @in);
            int nextDoc = @in.NextDoc();
            if (Asserts.Enabled && !(nextDoc > this.pclass.doc))
                throw new InvalidOperationException("backwards nextDoc from " + this.pclass.doc + " to " + nextDoc + ": " + @in);
            if (nextDoc == DocIdSetIterator.NoMoreDocs)
            {
                this.pclass.state = State.DocFinished;
            }
            else
            {
                this.pclass.state = State.DocUnverified;
            }

            this.pclass.doc = nextDoc;
            return DocID;
        }

        public override int Advance(int target)
        {
            if (Asserts.Enabled && !(this.pclass.state != State.DocFinished))
                throw new InvalidOperationException("advance() called after NO_MORE_DOCS: " + @in);
            if (Asserts.Enabled && !(target > this.pclass.doc))
                throw new InvalidOperationException("target must be > docID(), got " + target + " <= " + this.pclass.doc + ": " + @in);
            int advanced = @in.Advance(target);
            if (Asserts.Enabled && !(advanced >= target))
                throw new InvalidOperationException("backwards advance from: " + target + " to: " + advanced + ": " + @in);
            if (advanced == DocIdSetIterator.NoMoreDocs)
            {
                this.pclass.state = State.DocFinished;
            }
            else
            {
                this.pclass.state = State.DocUnverified;
            }

            this.pclass.doc = advanced;
            return DocID;
        }

        private readonly AssertingSpans pclass;
    }
}
