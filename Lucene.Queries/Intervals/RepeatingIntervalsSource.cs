using System.Text;
using Lucene.Index;
using Lucene.Search;

namespace Lucene.Queries.Intervals;

/// <summary>
/// <para>
/// Generates an iterator that spans repeating instances of a sub-iterator, avoiding minimization.
/// This is useful for repeated terms within an unordered interval, for example, ensuring that
/// multiple iterators do not match on a single term.
/// </para>
/// <para>
/// The generated iterators have a specialized <see cref="IntervalIterator.Width()"/> implementation
/// that sums up the widths of the individual sub-iterators, rather than just returning the full span
/// of the iterator.
/// </para>
/// </summary>
internal class RepeatingIntervalsSource : IntervalsSource
{
    internal static IntervalsSource Build(IntervalsSource @in, int childCount)
    {
        if (childCount == 1)
        {
            return @in;
        }

        if (Asserts.Enabled && !(childCount > 0))
            throw new InvalidOperationException("childCount>0");
        return new RepeatingIntervalsSource(@in, childCount);
    }

    internal readonly IntervalsSource @in;
    internal readonly int childCount;
    internal string name;
    private RepeatingIntervalsSource(IntervalsSource @in, int childCount)
    {
        this.@in = @in;
        this.childCount = childCount;
    }

    public virtual void SetName(string name)
    {
        this.name = name;
    }

    public override IntervalIterator Intervals(string field, LeafReaderContext ctx)
    {
        IntervalIterator it = @in.Intervals(field, ctx);
        if (it == null)
        {
            return null;
        }

        return new DuplicateIntervalIterator(it, childCount);
    }

    public override IIntervalMatchesIterator Matches(string field, LeafReaderContext ctx, int doc)
    {
        IList<IIntervalMatchesIterator> subs = new List<IIntervalMatchesIterator>();
        for (int i = 0; i < childCount; i++)
        {
            IIntervalMatchesIterator mi = @in.Matches(field, ctx, doc);
            if (mi == null)
            {
                return null;
            }

            subs.Add(mi);
        }

        return DuplicateMatchesIterator.Build(subs);
    }

    public override void Visit(string field, QueryVisitor visitor)
    {
        @in.Visit(field, visitor);
    }

    public override int MinExtent()
    {
        return @in.MinExtent();
    }

    public override int MaxExtent()
    {
        return int.MaxValue;
    }

    public override ICollection<IntervalsSource> PullUpDisjunctions(int maxGaps)
    {
        return Collections.Singleton<IntervalsSource>(this);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(@in?.GetHashCode() ?? 0, childCount);
    }

    public override bool Equals(object other)
    {
        if (other is RepeatingIntervalsSource o)
        {
            return Objects.Equals(this.@in, o.@in) && this.childCount == o.childCount;
        }

        return false;
    }

    public override string ToString()
    {
        string s = @in.ToString();
        StringBuilder @out = new StringBuilder(s);
        for (int i = 1; i < childCount; i++)
        {
            @out.Append(",").Append(s);
        }

        if (name != null)
        {
            return name + "(" + @out.ToString() + ")";
        }

        return @out.ToString();
    }

    private class DuplicateIntervalIterator : IntervalIterator
    {
        private readonly IntervalIterator @in;
        internal readonly int[] cache;
        internal readonly int cacheLength;
        internal int cacheBase;
        internal bool started = false;
        internal bool exhausted = false;
        internal DuplicateIntervalIterator(IntervalIterator primary, int copies)
        {
            this.@in = primary;
            this.cacheLength = copies;
            this.cache = new int[this.cacheLength * 2];
        }

        public override int Start()
        {
            return exhausted ? NO_MORE_INTERVALS : cache[(cacheBase % cacheLength) * 2];
        }

        public override int End()
        {
            return exhausted ? NO_MORE_INTERVALS : cache[(((cacheBase + cacheLength - 1) % cacheLength) * 2) + 1];
        }

        public override int Width()
        {
            int width = 0;
            for (int i = 0; i < cacheLength; i++)
            {
                int pos = (cacheBase + i) % cacheLength;
                width += cache[pos * 2] - cache[pos * 2 + 1] + 1;
            }

            return width;
        }

        public override int Gaps()
        {
            return base.Width() - Width();
        }

        public override int NextInterval()
        {
            if (exhausted)
            {
                return NO_MORE_INTERVALS;
            }

            if (started == false)
            {
                for (int i = 0; i < cacheLength; i++)
                {
                    if (CacheNextInterval(i) == NO_MORE_INTERVALS)
                    {
                        return NO_MORE_INTERVALS;
                    }
                }

                cacheBase = 0;
                started = true;
                return Start();
            }
            else
            {
                int insert = (cacheBase + cacheLength) % cacheLength;
                cacheBase = (cacheBase + 1) % cacheLength;
                return CacheNextInterval(insert);
            }
        }

        private int CacheNextInterval(int linePos)
        {
            if (@in.NextInterval() == NO_MORE_INTERVALS)
            {
                exhausted = true;
                return NO_MORE_INTERVALS;
            }

            cache[linePos * 2] = @in.Start();
            cache[linePos * 2 + 1] = @in.End();
            return Start();
        }

        public override float MatchCost()
        {
            return @in.MatchCost();
        }

        public override int DocID()
        {
            return @in.DocID();
        }

        public override int NextDoc()
        {
            started = exhausted = false;
            Arrays.Fill(cache, -1);
            return @in.NextDoc();
        }

        public override int Advance(int target)
        {
            started = exhausted = false;
            Arrays.Fill(cache, -1);
            return @in.Advance(target);
        }

        public override long Cost()
        {
            return @in.Cost();
        }
    }

    private class DuplicateMatchesIterator : IIntervalMatchesIterator
    {
        internal IList<IIntervalMatchesIterator> subs;
        internal bool cached = false;
        internal static IIntervalMatchesIterator Build(IList<IIntervalMatchesIterator> subs)
        {
            int count = subs.Count;
            while (count > 0)
            {
                for (int i = 0; i < count; i++)
                {
                    if (subs[count - 1].Next() == false)
                    {
                        return null;
                    }
                }

                count--;
            }

            return new DuplicateMatchesIterator(subs);
        }

        private DuplicateMatchesIterator(IList<IIntervalMatchesIterator> subs)
        {
            this.subs = subs;
        }

        public virtual bool Next()
        {
            if (cached == false)
            {
                return cached = true;
            }

            if (subs[subs.Count - 1].Next() == false)
            {
                return false;
            }

            for (int i = 0; i < subs.Count - 1; i++)
            {
                subs[i].Next();
            }

            return true;
        }

        public virtual int StartPosition()
        {
            return subs[0].StartPosition();
        }

        public virtual int EndPosition()
        {
            return subs[subs.Count - 1].EndPosition();
        }

        public virtual int StartOffset()
        {
            return subs[0].StartOffset();
        }

        public virtual int EndOffset()
        {
            return subs[subs.Count - 1].EndOffset();
        }

        public virtual IMatchesIterator GetSubMatches()
        {
            IList<IMatchesIterator> subMatches = new List<IMatchesIterator>();
            foreach (IMatchesIterator mi in subs)
            {
                IMatchesIterator sub = mi.GetSubMatches();
                if (sub == null)
                {
                    sub = new ConjunctionMatchesIterator.SingletonMatchesIterator(mi);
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
            int width = EndPosition() - StartPosition() + 1;
            foreach (IMatchesIterator mi in subs)
            {
                width = width - (mi.EndPosition() - mi.StartPosition() + 1);
            }

            return width;
        }

        public virtual int Width()
        {
            int width = 0;
            foreach (IMatchesIterator mi in subs)
            {
                width += (mi.EndPosition() - mi.StartPosition() + 1);
            }

            return width;
        }
    }
}
