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
internal class ContainedByIntervalsSource : ConjunctionIntervalsSource
{
    internal static IntervalsSource Build(IntervalsSource small, IntervalsSource big)
    {
        return Lucene.Queries.Intervals.Intervals.Or(Disjunctions.PullUpThrough(big, Disjunctions.UNLIMITED_GAPS, (s) => new ContainedByIntervalsSource(small, s)));
    }

    private readonly IntervalsSource small;
    private readonly IntervalsSource big;
    private ContainedByIntervalsSource(IntervalsSource small, IntervalsSource big) : base(DummyArrays.AsList(small, big))
    {
        this.small = small;
        this.big = big;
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
                while (b.End() < a.End())
                {
                    if (b.NextInterval() == IntervalIterator.NO_MORE_INTERVALS)
                    {
                        bpos = false;
                        return IntervalIterator.NO_MORE_INTERVALS;
                    }
                }

                if (b.Start() <= a.Start())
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
        // the only sub source we care is the "small" source
        return new ConjunctionMatchesIterator(it, new List<IntervalMatchesIterator> { (subs[0]) });
    }

    public override int MinExtent()
    {
        return small.MinExtent();
    }

    public override int MaxExtent()
    {
        return small.MaxExtent();
    }

    public override ICollection<IntervalsSource> PullUpDisjunctions(int maxGaps)
    {
        // the gaps are those of small, but it is big that needs all of its intervals
        ICollection<IntervalsSource> smalls = maxGaps == Disjunctions.UNLIMITED_GAPS ? new List<IntervalsSource> { small } : small.PullUpDisjunctions(maxGaps);
        IList<IntervalsSource> pulledUp = new List<IntervalsSource>();
        foreach (IntervalsSource s in smalls)
        {
            pulledUp.AddAll(Disjunctions.PullUpThrough(big, Disjunctions.UNLIMITED_GAPS, (b) => new ContainedByIntervalsSource(s, b)));
        }

        return pulledUp;
    }

    public override int GetHashCode()
    {
        return Objects.Hash(subSources.Select(v=>v.GetHashCode()));
    }

    public override bool Equals(object other)
    {
        if (other is ContainedByIntervalsSource o)
        {
            return Objects.Equals(this.subSources, o.subSources);
        }

        return false;
    }

    public override string ToString()
    {
        return "CONTAINED_BY(" + small + "," + big + ")";
    }
}