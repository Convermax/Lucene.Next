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
internal class ContainingIntervalsSource : ConjunctionIntervalsSource
{
    private readonly IntervalsSource big;
    private readonly IntervalsSource small;
    internal static IntervalsSource Build(IntervalsSource big, IntervalsSource small)
    {
        return Lucene.Queries.Intervals.Intervals.Or(Disjunctions.PullUpThrough(big, Disjunctions.UNLIMITED_GAPS, (s) => new ContainingIntervalsSource(s, small)));
    }

    private ContainingIntervalsSource(IntervalsSource big, IntervalsSource small) : base(DummyArrays.AsList(big, small))
    {
        this.big = big;
        this.small = small;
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
                while (b.Start() < a.Start() && b.End() < a.End())
                {
                    if (b.NextInterval() == IntervalIterator.NO_MORE_INTERVALS)
                    {
                        bpos = false;
                        return IntervalIterator.NO_MORE_INTERVALS;
                    }
                }

                if (a.Start() <= b.Start() && a.End() >= b.End())
                {
                    return a.Start();
                }
            }

            return IntervalIterator.NO_MORE_INTERVALS;
        }
    }

    public override int MinExtent()
    {
        return big.MinExtent();
    }

    public override int MaxExtent()
    {
        return big.MaxExtent();
    }

    public override ICollection<IntervalsSource> PullUpDisjunctions(int maxGaps)
    {
        return Disjunctions.PullUpThenLimitGaps(big, maxGaps, (s) => new ContainingIntervalsSource(s, small));
    }

    public override int GetHashCode()
    {
        return Objects.Hash(this.subSources.Select(v=>v.GetHashCode()));
    }

    public override bool Equals(object other)
    {
        if (other is ContainingIntervalsSource o)
        {
            return Objects.Equals(this.subSources, o.subSources);
        }

        return false;
    }

    public override string ToString()
    {
        return "CONTAINING(" + big + "," + small + ")";
    }
}