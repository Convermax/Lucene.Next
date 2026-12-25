using Lucene.Index;
using Lucene.Search;

namespace Lucene.Queries.Intervals;

/// <summary>
/// A source returning no matches
/// </summary>
internal class NoMatchIntervalsSource : IntervalsSource
{
    internal readonly string reason;
    internal NoMatchIntervalsSource(string reason)
    {
        this.reason = reason;
    }

    public override IntervalIterator Intervals(string field, LeafReaderContext ctx)
    {
        return null;
    }

    public override IIntervalMatchesIterator Matches(string field, LeafReaderContext ctx, int doc)
    {
        return null;
    }

    public override void Visit(string field, QueryVisitor visitor)
    {
    }

    public override int MinExtent()
    {
        return 0;
    }

    public override int MaxExtent()
    {
        return int.MaxValue;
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
        NoMatchIntervalsSource that = (NoMatchIntervalsSource)o;
        return Objects.Equals(reason, that.reason);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(reason);
    }

    public override string ToString()
    {
        return "NOMATCH(" + reason + ")";
    }
}
