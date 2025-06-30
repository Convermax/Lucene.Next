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
        return Intervals.Or(Disjunctions.PullUp(big, ((s) => new ContainedByIntervalsSource(small, s))));
    }

    private readonly IntervalsSource small;
    private readonly IntervalsSource big;
    private ContainedByIntervalsSource(IntervalsSource small, IntervalsSource big) : base(DummyArrays.AsList(small, big))
    {
        this.small = small;
        this.big = big;
    }

    protected override IntervalIterator Combine(IList<IntervalIterator> iterators)
    {
        if (!(iterators.Count == 2))
            Debug.Fail("iterators.Count==2");
        IntervalIterator a = iterators[0];
        IntervalIterator b = iterators[1];
        return new AnonymousFilteringIntervalIterator(a, b);
    }

    private sealed class AnonymousFilteringIntervalIterator : FilteringIntervalIterator
    {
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

    protected override IntervalMatchesIterator CreateMatchesIterator(IntervalIterator it, IList<IntervalMatchesIterator> subs)
    {
        if (!(subs.Count == 2))
            Debug.Fail("subs.Count==2");
        // the only sub source we care is the "small" source
        return new ConjunctionMatchesIterator(it, List.Of(subs[0]));
    }

    public override int MinExtent()
    {
        return small.MinExtent();
    }

    public override Collection<IntervalsSource> PullUpDisjunctions()
    {
        return Disjunctions.PullUp(big, ((s) => new ContainedByIntervalsSource(small, s)));
    }

    public override int GetHashCode()
    {
        return Objects.GetHashCode(subSources);
    }

    public override bool Equals(object other)
    {
        if (other is ContainedByIntervalsSource == false)
            return false;
        ContainedByIntervalsSource o = (ContainedByIntervalsSource)(other);
        return Objects.Equals(this.subSources, o.subSources);
    }

    public override string ToString()
    {
        return "CONTAINED_BY(" + small + "," + big + ")";
    }
}