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
internal class OverlappingIntervalsSource : ConjunctionIntervalsSource
{
    private readonly IntervalsSource source;
    private readonly IntervalsSource reference;
    internal static IntervalsSource Build(IntervalsSource source, IntervalsSource reference)
    {
        return Lucene.Queries.Intervals.Intervals.Or(Disjunctions.PullUp(DummyArrays.AsList(source, reference), true, (ss) => new OverlappingIntervalsSource(ss[0], ss[1])));
    }

    private OverlappingIntervalsSource(IntervalsSource source, IntervalsSource reference) : base(DummyArrays.AsList(source, reference))
    {
        this.source = source;
        this.reference = reference;
    }

    protected override IntervalIterator Combine(IReadOnlyList<IntervalIterator> iterators)
    {
        if (Asserts.Enabled && !(iterators.Count == 2))
            throw new InvalidOperationException("iterators.Count==2");
        IntervalIterator a = iterators[0];
        IntervalIterator b = iterators[1];
        return new AnonymousFilteringIntervalIterator(a, b);
    }

    private sealed class AnonymousFilteringIntervalIterator : FilteringIntervalIterator
    {
        public AnonymousFilteringIntervalIterator(IntervalIterator a, IntervalIterator b) : base(a, b)
        {
        }

        public override int NextInterval()
        {
            if (bpos == false)
            {
                return IntervalIterator.NO_MORE_INTERVALS;
            }

            while (a.NextInterval() != IntervalIterator.NO_MORE_INTERVALS)
            {
                while (b.End() < a.Start())
                {
                    if (b.NextInterval() == IntervalIterator.NO_MORE_INTERVALS)
                    {
                        bpos = false;
                        return IntervalIterator.NO_MORE_INTERVALS;
                    }
                }

                if (b.Start() <= a.End())
                {
                    return a.Start();
                }
            }

            bpos = false;
            return IntervalIterator.NO_MORE_INTERVALS;
        }
    }

    protected override IntervalMatchesIterator CreateMatchesIterator(IntervalIterator it, IReadOnlyList<IntervalMatchesIterator> subs)
    {
        if (Asserts.Enabled && !(subs.Count == 2))
            throw new InvalidOperationException("subs.Count==2");
        // the only sub source we care is the "real" source
        return new ConjunctionMatchesIterator(it, new List<IntervalMatchesIterator> { (subs[0]) });
    }

    public override int MinExtent()
    {
        return source.MinExtent();
    }

    public override int MaxExtent()
    {
        return source.MaxExtent();
    }

    public override ICollection<IntervalsSource> PullUpDisjunctions(int maxGaps)
    {
        IList<IntervalsSource> pulledUp = Disjunctions.PullUp(DummyArrays.AsList(source, reference), true, (ss) => new OverlappingIntervalsSource(ss[0], ss[1]));
        if (maxGaps != Disjunctions.UNLIMITED_GAPS)
        {
            // the expanded sources have nothing left to expand, so this only applies the limit
            IList<IntervalsSource> limited = new List<IntervalsSource>();
            foreach (IntervalsSource overlapping in pulledUp)
            {
                OverlappingIntervalsSource o = (OverlappingIntervalsSource)overlapping;
                foreach (IntervalsSource limitedSource in Disjunctions.LimitGaps(new List<IntervalsSource> { o.source }, maxGaps))
                {
                    limited.Add(new OverlappingIntervalsSource(limitedSource, o.reference));
                }
            }

            return limited;
        }

        return pulledUp;
    }

    public override int GetHashCode()
    {
        return Objects.Hash(this.subSources.Select(v=>v.GetHashCode()));
    }

    public override bool Equals(object other)
    {
        if (other is OverlappingIntervalsSource o)
        {
            return Objects.Equals(this.subSources, o.subSources);
        }

        return false;
    }

    public override string ToString()
    {
        return "OVERLAPPING(" + source + "," + reference + ")";
    }
}