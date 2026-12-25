using Lucene.Index;
using Lucene.Search;

namespace Lucene.Queries.Intervals;

internal class ExtendedIntervalsSource : IntervalsSource
{
    internal readonly IntervalsSource source;
    private readonly int before;
    private readonly int after;
    internal ExtendedIntervalsSource(IntervalsSource source, int before, int after)
    {
        this.source = source;
        this.before = before;
        this.after = after;
    }

    public override IntervalIterator GetIntervals(string field, LeafReaderContext ctx)
    {
        IntervalIterator @in = source.GetIntervals(field, ctx);
        if (@in == null)
        {
            return null;
        }

        return new ExtendedIntervalIterator(@in, before, after);
    }

    public override IIntervalMatchesIterator Matches(string field, LeafReaderContext ctx, int doc)
    {
        IIntervalMatchesIterator @in = source.Matches(field, ctx, doc);
        if (@in == null)
        {
            return null;
        }

        IIntervalMatchesIterator inNoOffsets = new AnonymousIntervalMatchesIterator(@in);
        IntervalIterator wrapped = new ExtendedIntervalIterator(IntervalMatches.WrapMatches(inNoOffsets, doc), before, after);
        return IntervalMatches.AsMatches(wrapped, inNoOffsets, doc);
    }

    private sealed class AnonymousIntervalMatchesIterator : IIntervalMatchesIterator
    {
        internal IIntervalMatchesIterator @delegate;
        public int Gaps => @delegate.Gaps;

        public int Width => @delegate.Width;

        public bool Next()
        {
            return @delegate.Next();
        }

        public int StartPosition => @delegate.StartPosition;

        public int EndPosition => @delegate.EndPosition;

        public int StartOffset
        {
            get
            {
                // We could return this:
                // before > 0 ? -1 : in.StartOffset;
                // but keep it consistent for start/end offset:
                return -1;
            }
        }

        public int EndOffset
        {
            get
            {
                // We could return this:
                // after > 0 ? -1 : in.StartOffset;
                // but keep it consistent for start/end offset:
                return -1;
            }
        }

        public IMatchesIterator GetSubMatches()
        {
            return @delegate.GetSubMatches();
        }

        public Query Query => @delegate.Query;

        public AnonymousIntervalMatchesIterator(IIntervalMatchesIterator @in)
        {
            @delegate = @in;
        }
    }

    public override void Visit(string field, QueryVisitor visitor)
    {
        source.Visit(field, visitor);
    }

    public override int MinExtent
    {
        get
        {
            int minExtent = before + source.MinExtent + after;
            if (minExtent < 0)
            {
                return int.MaxValue;
            }

            return minExtent;
        }
    }

    public override int MaxExtent
    {
        get
        {
            if (before > 0)
            {
                // the start is clamped to 0, so intervals near the start of a document can be shorter
                return int.MaxValue;
            }

            long maxExtent = (long)before + source.MaxExtent + after;
            return (int)Math.Max(0, Math.Min(maxExtent, int.MaxValue));
        }
    }

    public override ICollection<IntervalsSource> PullUpDisjunctions(int maxGaps)
    {
        ICollection<IntervalsSource> inner = source.PullUpDisjunctions(maxGaps);
        if (inner.Count == 0)
        {
            return Collections.SingletonList<IntervalsSource>(this);
        }

        return inner.Stream().Map((s) => (IntervalsSource)new ExtendedIntervalsSource(s, before, after)).Collect(Collectors.ToSet<IntervalsSource>());
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        ExtendedIntervalsSource that = (ExtendedIntervalsSource)o;
        return before == that.before && after == that.after && Objects.Equals(source, that.source);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(source?.GetHashCode() ?? 0, before.GetHashCode(), after.GetHashCode());
    }

    public override string ToString()
    {
        return "EXTEND(" + source + "," + before + "," + after + ")";
    }
}
