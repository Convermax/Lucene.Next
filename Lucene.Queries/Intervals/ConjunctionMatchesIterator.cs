using Lucene.Search;

namespace Lucene.Queries.Intervals;

internal class ConjunctionMatchesIterator : IIntervalMatchesIterator
{
    internal readonly IntervalIterator iterator;
    internal readonly IReadOnlyCollection<IIntervalMatchesIterator> subs;
    internal bool cached = true;
    internal ConjunctionMatchesIterator(IntervalIterator iterator, IReadOnlyCollection<IIntervalMatchesIterator> subs)
    {
        this.iterator = iterator;
        this.subs = subs;
    }

    public virtual bool Next()
    {
        if (cached)
        {
            cached = false;
            return true;
        }

        return iterator.NextInterval() != IntervalIterator.NoMoreIntervals;
    }

    public virtual int StartPosition => iterator.Start;

    public virtual int EndPosition => iterator.End;

    public virtual int StartOffset
    {
        get
        {
            int start = int.MaxValue;
            foreach (IMatchesIterator s in subs)
            {
                int v = s.StartOffset;
                if (v == -1)
                {
                    return -1;
                }

                start = Math.Min(start, v);
            }

            return start;
        }
    }

    public virtual int EndOffset
    {
        get
        {
            int end = -1;
            foreach (IMatchesIterator s in subs)
            {
                int v = s.EndOffset;
                if (v == -1)
                {
                    return -1;
                }

                end = Math.Max(end, v);
            }

            return end;
        }
    }

    public virtual IMatchesIterator GetSubMatches()
    {
        IList<IMatchesIterator> subMatches = new List<IMatchesIterator>();
        foreach (IMatchesIterator mi in subs)
        {
            IMatchesIterator sub = mi.GetSubMatches();
            if (sub == null)
            {
                sub = new SingletonMatchesIterator(mi);
            }

            subMatches.Add(sub);
        }

        return MatchesUtils.Disjunction(subMatches);
    }

    public virtual Query Query
    {
        get
        {
            throw new NotSupportedException();
        }
    }

    public virtual int Gaps => iterator.Gaps;

    public virtual int Width => iterator.Width;

    internal class SingletonMatchesIterator : FilterMatchesIterator
    {
        internal bool exhausted = false;
        internal SingletonMatchesIterator(IMatchesIterator @in) : base(@in)
        {
        }

        public override bool Next()
        {
            if (exhausted)
            {
                return false;
            }

            return exhausted = true;
        }
    }
}
