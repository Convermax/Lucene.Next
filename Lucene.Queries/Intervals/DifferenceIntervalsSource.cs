using Lucene.Index;
using Lucene.Search;

namespace Lucene.Queries.Intervals;

internal abstract class DifferenceIntervalsSource : IntervalsSource
{
    internal readonly IntervalsSource minuend;
    internal readonly IntervalsSource subtrahend;
    internal DifferenceIntervalsSource(IntervalsSource minuend, IntervalsSource subtrahend)
    {
        this.minuend = minuend;
        this.subtrahend = subtrahend;
    }

    protected abstract IntervalIterator Combine(IntervalIterator minuend, IntervalIterator subtrahend);
    public override IntervalIterator Intervals(string field, LeafReaderContext ctx)
    {
        IntervalIterator minIt = minuend.Intervals(field, ctx);
        if (minIt == null)
        {
            return null;
        }

        IntervalIterator subIt = subtrahend.Intervals(field, ctx);
        if (subIt == null)
        {
            return minIt;
        }

        return Combine(minIt, subIt);
    }

    public override IntervalMatchesIterator Matches(string field, LeafReaderContext ctx, int doc)
    {
        IntervalMatchesIterator minIt = minuend.Matches(field, ctx, doc);
        if (minIt == null)
        {
            return null;
        }

        IntervalMatchesIterator subIt = subtrahend.Matches(field, ctx, doc);
        if (subIt == null)
        {
            return minIt;
        }

        IntervalIterator difference = Combine(IntervalMatches.WrapMatches(minIt, doc), IntervalMatches.WrapMatches(subIt, doc));
        return IntervalMatches.AsMatches(difference, minIt, doc);
    }

    public override void Visit(string field, QueryVisitor visitor)
    {
        IntervalQuery q = new IntervalQuery(field, this);
        minuend.Visit(field, visitor.GetSubVisitor(BooleanClause.Occur.MUST, q));
        subtrahend.Visit(field, visitor.GetSubVisitor(BooleanClause.Occur.MUST_NOT, q));
    }

    public override int MinExtent()
    {
        return minuend.MinExtent();
    }

    public override int MaxExtent()
    {
        return minuend.MaxExtent();
    }
}
