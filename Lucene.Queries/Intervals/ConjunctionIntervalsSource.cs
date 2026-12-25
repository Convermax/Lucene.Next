using Lucene.Index;
using Lucene.Search;

namespace Lucene.Queries.Intervals;

internal abstract class ConjunctionIntervalsSource : IntervalsSource
{
    internal readonly IList<IntervalsSource> subSources;
    protected ConjunctionIntervalsSource(IList<IntervalsSource> subSources)
    {
        if (Asserts.Enabled && !(subSources.Count > 1))
            throw new InvalidOperationException("subSources.Count>1");
        this.subSources = subSources;
    }

    public override void Visit(string field, QueryVisitor visitor)
    {
        Query parent = new IntervalQuery(field, this);
        QueryVisitor v = visitor.GetSubVisitor(Occur.Must, parent);
        foreach (IntervalsSource source in subSources)
        {
            source.Visit(field, v);
        }
    }

    public override IntervalIterator GetIntervals(string field, LeafReaderContext ctx)
    {
        List<IntervalIterator> subIntervals = new List<IntervalIterator>();
        foreach (IntervalsSource source in subSources)
        {
            IntervalIterator it = source.GetIntervals(field, ctx);
            if (it == null)
            {
                return null;
            }

            subIntervals.Add(it);
        }

        return Combine(subIntervals);
    }

    protected abstract IntervalIterator Combine(IReadOnlyList<IntervalIterator> iterators);
    /// <summary>
    /// Create matches iterator from an advanced and validated interval iterator and a list of matches
    /// iterator of all the sub-sources
    /// </summary>
    protected virtual IIntervalMatchesIterator CreateMatchesIterator(IntervalIterator it, IReadOnlyList<IIntervalMatchesIterator> subs)
    {
        return new ConjunctionMatchesIterator(it, subs);
    }

    public override IIntervalMatchesIterator Matches(string field, LeafReaderContext ctx, int doc)
    {
        List<IIntervalMatchesIterator> subs = new List<IIntervalMatchesIterator>();
        foreach (IntervalsSource source in subSources)
        {
            IIntervalMatchesIterator mi = source.Matches(field, ctx, doc);
            if (mi == null)
            {
                return null;
            }

            subs.Add(mi);
        }

        IntervalIterator it = Combine(subs.Stream().Map((m) => IntervalMatches.WrapMatches(m, doc)).ToList());
        if (it.Advance(doc) != doc)
        {
            return null;
        }

        if (it.NextInterval() == IntervalIterator.NoMoreIntervals)
        {
            return null;
        }

        return CreateMatchesIterator(it, subs);
    }
}
