using Lucene.Index;
using Lucene.Search;

namespace Lucene.Queries.Intervals;

/// <summary>
/// Tracks a reference intervals source, and produces a pseudo-interval that appears either one
/// position before or one position after each interval from the reference
/// </summary>
internal class OffsetIntervalsSource : IntervalsSource
{
    private readonly IntervalsSource @in;
    private readonly bool before;
    internal OffsetIntervalsSource(IntervalsSource @in, bool before)
    {
        this.@in = @in;
        this.before = before;
    }

    public override IntervalIterator Intervals(string field, LeafReaderContext ctx)
    {
        IntervalIterator it = @in.Intervals(field, ctx);
        if (it == null)
        {
            return null;
        }

        return Offset(it);
    }

    private IntervalIterator Offset(IntervalIterator it)
    {
        if (before)
        {
            return new AnonymousOffsetIntervalIterator(it);
        }
        else
        {
            return new AnonymousOffsetIntervalIterator1(it);
        }
    }

    private sealed class AnonymousOffsetIntervalIterator : OffsetIntervalIterator
    {
        public AnonymousOffsetIntervalIterator(IntervalIterator @in) : base(@in)
        {
        }

        public override int Start()
        {
            int pos = @in.Start();
            if (pos == -1)
            {
                return -1;
            }

            if (pos == NO_MORE_INTERVALS)
            {
                return NO_MORE_INTERVALS;
            }

            return Math.Max(0, pos - 1);
        }
    }

    private sealed class AnonymousOffsetIntervalIterator1 : OffsetIntervalIterator
    {
        public AnonymousOffsetIntervalIterator1(IntervalIterator @in) : base(@in)
        {
        }

        public override int Start()
        {
            int pos = @in.End() + 1;
            if (pos == 0)
            {
                return -1;
            }

            if (pos < 0)
            {
                // overflow
                return int.MaxValue;
            }

            if (pos == int.MaxValue)
            {
                return int.MaxValue - 1;
            }

            return pos;
        }
    }

    private abstract class OffsetIntervalIterator : IntervalIterator
    {
        internal readonly IntervalIterator @in;
        internal OffsetIntervalIterator(IntervalIterator @in)
        {
            this.@in = @in;
        }

        public override int End()
        {
            return Start();
        }

        public override int Gaps()
        {
            return 0;
        }

        public override int NextInterval()
        {
            @in.NextInterval();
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
            return @in.NextDoc();
        }

        public override int Advance(int target)
        {
            return @in.Advance(target);
        }

        public override long Cost()
        {
            return @in.Cost();
        }
    }

    public override IntervalMatchesIterator Matches(string field, LeafReaderContext ctx, int doc)
    {
        IntervalMatchesIterator mi = @in.Matches(field, ctx, doc);
        if (mi == null)
        {
            return null;
        }

        return IntervalMatches.AsMatches(Offset(IntervalMatches.WrapMatches(mi, doc)), mi, doc);
    }

    public override void Visit(string field, QueryVisitor visitor)
    {
        @in.Visit(field, visitor.GetSubVisitor(BooleanClause.Occur.MUST, new IntervalQuery(field, this)));
    }

    public override int MinExtent()
    {
        return 1;
    }

    public override int MaxExtent()
    {
        return 1;
    }

    public override ICollection<IntervalsSource> PullUpDisjunctions(int maxGaps)
    {
        return Collections.Singleton<IntervalsSource>(this);
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        OffsetIntervalsSource that = (OffsetIntervalsSource)o;
        return before == that.before && Objects.Equals(@in, that.@in);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(@in?.GetHashCode() ?? 0, before.GetHashCode());
    }

    public override string ToString()
    {
        if (before)
        {
            return ("PRECEDING(" + @in + ")");
        }

        return ("FOLLOWING(" + @in + ")");
    }
}
