using Lucene.Search;

namespace Lucene.Queries.Intervals;

internal sealed class IntervalMatches
{
    internal static IIntervalMatchesIterator AsMatches(IntervalIterator iterator, IIntervalMatchesIterator source, int doc)
    {
        if (source == null)
        {
            return null;
        }

        if (iterator.Advance(doc) != doc)
        {
            return null;
        }

        if (iterator.NextInterval() == IntervalIterator.NoMoreIntervals)
        {
            return null;
        }

        return new AnonymousIntervalMatchesIterator(iterator, source);
    }

    private sealed class AnonymousIntervalMatchesIterator : IIntervalMatchesIterator
    {
        internal bool cached = true;
        public bool Next()
        {
            if (cached)
            {
                cached = false;
                return true;
            }

            return iterator.NextInterval() != IntervalIterator.NoMoreIntervals;
        }

        public int StartPosition => iterator.Start;

        public int EndPosition => iterator.End;

        public int StartOffset => source.StartOffset;

        public int EndOffset => source.EndOffset;

        public int Gaps => iterator.Gaps;

        public int Width => iterator.Width;

        public IMatchesIterator GetSubMatches()
        {
            return source.GetSubMatches();
        }

        public Query Query => source.Query;

        private readonly IntervalIterator iterator;
        private readonly IIntervalMatchesIterator source;
        public AnonymousIntervalMatchesIterator(IntervalIterator iterator, IIntervalMatchesIterator source)
        {
            this.iterator = iterator;
            this.source = source;
        }
    }

    internal enum State
    {
        Unpositioned,
        Iterating,
        NoMoreIntervals,
        Exhausted
    }

    internal static IntervalIterator WrapMatches(IIntervalMatchesIterator mi, int doc)
    {
        return new AnonymousIntervalIterator(mi, doc);
    }

    private sealed class AnonymousIntervalIterator : IntervalIterator
    {
        internal State state = State.Unpositioned;
        public override int Start
        {
            get
            {
                if (state == State.NoMoreIntervals)
                {
                    return NoMoreIntervals;
                }

                if (Asserts.Enabled && !(state == State.Iterating))
                    throw new InvalidOperationException("state==State.ITERATING");
                return mi.StartPosition;
            }
        }

        public override int End
        {
            get
            {
                if (state == State.NoMoreIntervals)
                {
                    return NoMoreIntervals;
                }

                if (Asserts.Enabled && !(state == State.Iterating))
                    throw new InvalidOperationException("state==State.ITERATING");
                return mi.EndPosition;
            }
        }

        public override int Gaps
        {
            get
            {
                if (Asserts.Enabled && !(state == State.Iterating))
                    throw new InvalidOperationException("state==State.ITERATING");
                return mi.Gaps;
            }
        }

        public override int Width
        {
            get
            {
                if (Asserts.Enabled && !(state == State.Iterating))
                    throw new InvalidOperationException("state==State.ITERATING");
                return mi.Width;
            }
        }

        public override int NextInterval()
        {
            if (Asserts.Enabled && !(state == State.Iterating))
                throw new InvalidOperationException("state==State.ITERATING");
            if (mi.Next())
            {
                return mi.StartPosition;
            }

            state = State.NoMoreIntervals;
            return NoMoreIntervals;
        }

        public override float MatchCost => 1;

        public override int DocID
        {
            get
            {
                switch (state)
                {
                    case State.Unpositioned:
                        return -1;
                    case State.Iterating:
                    case State.NoMoreIntervals:
                        return doc;
                    case State.Exhausted:
                        break;
                }

                return NoMoreDocs;
            }
        }

        public override int NextDoc()
        {
            switch (state)
            {
                case State.Unpositioned:
                    state = State.Iterating;
                    return doc;
                case State.Iterating:
                case State.NoMoreIntervals:
                    state = State.Exhausted;
                    break;
                case State.Exhausted:
                    break;
            }

            return NoMoreDocs;
        }

        public override int Advance(int target)
        {
            if (target == doc)
            {
                state = State.Iterating;
                return doc;
            }

            state = State.Exhausted;
            return NoMoreDocs;
        }

        public override long Cost => 1;

        private readonly IIntervalMatchesIterator mi;
        private readonly int doc;
        public AnonymousIntervalIterator(IIntervalMatchesIterator mi, int doc)
        {
            this.mi = mi;
            this.doc = doc;
        }
    }
}
