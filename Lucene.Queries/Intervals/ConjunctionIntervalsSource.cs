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
        QueryVisitor v = visitor.GetSubVisitor(BooleanClause.Occur.MUST, parent);
        foreach (IntervalsSource source in subSources)
        {
            source.Visit(field, v);
        }
    }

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

        return Combine(subIntervals);
    }

    protected abstract IntervalIterator Combine(IReadOnlyList<IntervalIterator> iterators);
    /// <summary>
    /// Create matches iterator from an advanced and validated interval iterator and a list of matches
    /// iterator of all the sub-sources
    /// </summary>
    protected virtual IntervalMatchesIterator CreateMatchesIterator(IntervalIterator it, IReadOnlyList<IntervalMatchesIterator> subs)
    {
        return new ConjunctionMatchesIterator(it, subs);
    }

    public override IntervalMatchesIterator Matches(string field, LeafReaderContext ctx, int doc)
    {
        List<IntervalMatchesIterator> subs = new List<IntervalMatchesIterator>();
        foreach (IntervalsSource source in subSources)
        {
            IntervalMatchesIterator mi = source.Matches(field, ctx, doc);
            if (mi == null)
            {
                return null;
            }

            subs.Add(mi);
        }

        IntervalIterator it = Combine(subs.Stream().Map(((m) => IntervalMatches.WrapMatches(m, doc))).ToList());
        if (it.Advance(doc) != doc)
        {
            return null;
        }

        if (it.NextInterval() == IntervalIterator.NO_MORE_INTERVALS)
        {
            return null;
        }

        return CreateMatchesIterator(it, subs);
    }
}