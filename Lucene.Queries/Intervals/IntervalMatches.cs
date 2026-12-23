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
using static Lucene.Queries.Intervals.IntervalMatches.State;

namespace Lucene.Queries.Intervals;
internal sealed class IntervalMatches
{
    internal static IntervalMatchesIterator AsMatches(IntervalIterator iterator, IntervalMatchesIterator source, int doc)
    {
        if (source == null)
        {
            return null;
        }

        if (iterator.Advance(doc) != doc)
        {
            return null;
        }

        if (iterator.NextInterval() == IntervalIterator.NO_MORE_INTERVALS)
        {
            return null;
        }

        return new AnonymousIntervalMatchesIterator(iterator, source);
    }

    private sealed class AnonymousIntervalMatchesIterator : IntervalMatchesIterator
    {
        internal bool cached = true;
        public bool Next()
        {
            if (cached)
            {
                cached = false;
                return true;
            }

            return iterator.NextInterval() != IntervalIterator.NO_MORE_INTERVALS;
        }

        public int StartPosition()
        {
            return iterator.Start();
        }

        public int EndPosition()
        {
            return iterator.End();
        }

        public int StartOffset()
        {
            return source.StartOffset();
        }

        public int EndOffset()
        {
            return source.EndOffset();
        }

        public int Gaps()
        {
            return iterator.Gaps();
        }

        public int Width()
        {
            return iterator.Width();
        }

        public MatchesIterator GetSubMatches()
        {
            return source.GetSubMatches();
        }

        public Query GetQuery()
        {
            return source.GetQuery();
        }

        private readonly IntervalIterator iterator;
        private readonly IntervalMatchesIterator source;
        public AnonymousIntervalMatchesIterator(IntervalIterator iterator, IntervalMatchesIterator source)
        {
            this.iterator = iterator;
            this.source = source;
        }
    }

    internal enum State
    {
        UNPOSITIONED,
        ITERATING,
        NO_MORE_INTERVALS,
        EXHAUSTED
    }

    internal static IntervalIterator WrapMatches(IntervalMatchesIterator mi, int doc)
    {
        return new AnonymousIntervalIterator(mi, doc);
    }

    private sealed class AnonymousIntervalIterator : IntervalIterator
    {
        internal State state = State.UNPOSITIONED;
        public override int Start()
        {
            if (state == State.NO_MORE_INTERVALS)
            {
                return NO_MORE_INTERVALS;
            }

            if (Asserts.Enabled && !(state == State.ITERATING))
                throw new InvalidOperationException("state==State.ITERATING");
            return mi.StartPosition();
        }

        public override int End()
        {
            if (state == State.NO_MORE_INTERVALS)
            {
                return NO_MORE_INTERVALS;
            }

            if (Asserts.Enabled && !(state == State.ITERATING))
                throw new InvalidOperationException("state==State.ITERATING");
            return mi.EndPosition();
        }

        public override int Gaps()
        {
            if (Asserts.Enabled && !(state == State.ITERATING))
                throw new InvalidOperationException("state==State.ITERATING");
            return mi.Gaps();
        }

        public override int Width()
        {
            if (Asserts.Enabled && !(state == State.ITERATING))
                throw new InvalidOperationException("state==State.ITERATING");
            return mi.Width();
        }

        public override int NextInterval()
        {
            if (Asserts.Enabled && !(state == State.ITERATING))
                throw new InvalidOperationException("state==State.ITERATING");
            if (mi.Next())
            {
                return mi.StartPosition();
            }

            state = State.NO_MORE_INTERVALS;
            return NO_MORE_INTERVALS;
        }

        public override float MatchCost()
        {
            return 1;
        }

        public override int DocID()
        {
            switch (state)
            {
                case UNPOSITIONED:
                    return -1;
                case ITERATING:
                case State.NO_MORE_INTERVALS:
                    return doc;
                case EXHAUSTED:
                    break;
            }

            return NO_MORE_DOCS;
        }

        public override int NextDoc()
        {
            switch (state)
            {
                case UNPOSITIONED:
                    state = State.ITERATING;
                    return doc;
                case ITERATING:
                case State.NO_MORE_INTERVALS:
                    state = State.EXHAUSTED;
                    break;
                case EXHAUSTED:
                    break;
            }

            return NO_MORE_DOCS;
        }

        public override int Advance(int target)
        {
            if (target == doc)
            {
                state = State.ITERATING;
                return doc;
            }

            state = State.EXHAUSTED;
            return NO_MORE_DOCS;
        }

        public override long Cost()
        {
            return 1;
        }

        private readonly IntervalMatchesIterator mi;
        private readonly int doc;
        public AnonymousIntervalIterator(IntervalMatchesIterator mi, int doc)
        {
            this.mi = mi;
            this.doc = doc;
        }
    }
}