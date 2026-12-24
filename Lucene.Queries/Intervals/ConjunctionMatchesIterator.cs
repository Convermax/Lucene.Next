using Lucene.Search;

namespace Lucene.Queries.Intervals;

internal class ConjunctionMatchesIterator : IntervalMatchesIterator
{
    internal readonly IntervalIterator iterator;
    internal readonly IReadOnlyCollection<IntervalMatchesIterator> subs;
    internal bool cached = true;
    internal ConjunctionMatchesIterator(IntervalIterator iterator, IReadOnlyCollection<IntervalMatchesIterator> subs)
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

        return iterator.NextInterval() != IntervalIterator.NO_MORE_INTERVALS;
    }

    public virtual int StartPosition()
    {
        return iterator.Start();
    }

    public virtual int EndPosition()
    {
        return iterator.End();
    }

    public virtual int StartOffset()
    {
        int start = int.MaxValue;
        foreach (MatchesIterator s in subs)
        {
            int v = s.StartOffset();
            if (v == -1)
            {
                return -1;
            }

            start = Math.Min(start, v);
        }

        return start;
    }

    public virtual int EndOffset()
    {
        int end = -1;
        foreach (MatchesIterator s in subs)
        {
            int v = s.EndOffset();
            if (v == -1)
            {
                return -1;
            }

            end = Math.Max(end, v);
        }

        return end;
    }

    public virtual MatchesIterator GetSubMatches()
    {
        IList<MatchesIterator> subMatches = new List<MatchesIterator>();
        foreach (MatchesIterator mi in subs)
        {
            MatchesIterator sub = mi.GetSubMatches();
            if (sub == null)
            {
                sub = new SingletonMatchesIterator(mi);
            }

            subMatches.Add(sub);
        }

        return MatchesUtils.Disjunction(subMatches);
    }

    public virtual Query GetQuery()
    {
        throw new NotSupportedException();
    }

    public virtual int Gaps()
    {
        return iterator.Gaps();
    }

    public virtual int Width()
    {
        return iterator.Width();
    }

    internal class SingletonMatchesIterator : FilterMatchesIterator
    {
        internal bool exhausted = false;
        internal SingletonMatchesIterator(MatchesIterator @in) : base(@in)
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
