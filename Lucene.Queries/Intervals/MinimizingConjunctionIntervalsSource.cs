using Lucene.Index;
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

namespace Lucene.Queries.Intervals;
internal abstract class MinimizingConjunctionIntervalsSource : IntervalsSource
{
    protected readonly IList<IntervalsSource> subSources;
    // matches with more gaps than this are not accepted, and so cannot hide ones with fewer
    protected readonly int maxGaps;
    protected MinimizingConjunctionIntervalsSource(IList<IntervalsSource> subSources, int maxGaps)
    {
        if (Asserts.Enabled && !(subSources.Count > 1))
            throw new InvalidOperationException("subSources.Count>1");
        this.subSources = subSources;
        this.maxGaps = maxGaps;
    }

    private MatchCallback LimitGaps(MatchCallback callback)
    {
        if (maxGaps == int.MaxValue)
        {
            return callback;
        }

        return (gaps) => gaps <= maxGaps && callback(gaps);
    }

    protected abstract IntervalIterator Combine(IReadOnlyList<IntervalIterator> iterators, MatchCallback onMatch);
    public override IntervalIterator Intervals(string field, LeafReaderContext ctx)
    {
        List<IntervalIterator> subIntervals = new List<IntervalIterator>();
        foreach (IntervalsSource source in subSources)
        {
            IntervalIterator it = source.Intervals(field, ctx);
            if (it == null)
            {
                return null;
            }

            subIntervals.Add(it);
        }

        return Combine(subIntervals, LimitGaps(NO_OP));
    }

    public override IntervalMatchesIterator Matches(string field, LeafReaderContext ctx, int doc)
    {
        List<CachingMatchesIterator> subs = new List<CachingMatchesIterator>();
        foreach (IntervalsSource source in subSources)
        {
            IntervalMatchesIterator mi = source.Matches(field, ctx, doc);
            if (mi == null)
            {
                return null;
            }

            subs.Add(new CachingMatchesIterator(mi));
        }

        IntervalIterator it = Combine(subs.Stream().Map(((m) => IntervalMatches.WrapMatches(m, doc))).ToList(), LimitGaps(CacheIterators(subs)));
        if (it.Advance(doc) != doc)
        {
            return null;
        }

        if (it.NextInterval() == IntervalIterator.NO_MORE_INTERVALS)
        {
            return null;
        }

        return new ConjunctionMatchesIterator(it, subs);
    }

    public override void Visit(string field, QueryVisitor visitor)
    {
        Query parent = new IntervalQuery(field, this);
        QueryVisitor v = visitor.GetSubVisitor(BooleanClause.Occur.MUST, parent);
        foreach (IntervalsSource source in subSources)
        {
            source.Visit(field, v);
        }
    }

    /// <summary>
    /// Called when the parent iterator has found a candidate match
    /// </summary>
    /// <param name = "gaps">the number of gaps in the candidate</param>
    /// <returns>whether to accept the candidate. An iterator that minimizes returns the narrowest
    ///     candidate that is accepted, so one that is not cannot hide a wider one that is</returns>
    public delegate bool MatchCallback(int gaps);
    internal static readonly MatchCallback NO_OP = ((_) => true);

    internal static MatchCallback CacheIterators(IEnumerable<CachingMatchesIterator> its)
    {
        return ((_) =>
        {
            foreach (CachingMatchesIterator it in its)
            {
                it.Cache();
            }

            return true;
        });
    }
}