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
internal class NotContainedByIntervalsSource : DifferenceIntervalsSource
{
    internal static IntervalsSource Build(IntervalsSource minuend, IntervalsSource subtrahend)
    {
        // The minuend alternatives are separate sources, but an interval of one survives only if every
        // alternative of the subtrahend leaves it alone, so those are applied one after the other
        IList<IntervalsSource> exclusions = Disjunctions.PullUpThrough(subtrahend, Disjunctions.UNLIMITED_GAPS, (s) => s);
        return Lucene.Queries.Intervals.Intervals.Or(Disjunctions.PullUpThrough(minuend, Disjunctions.UNLIMITED_GAPS, (m) => Excluding(m, exclusions)));
    }

    private static IntervalsSource Excluding(IntervalsSource minuend, IList<IntervalsSource> exclusions)
    {
        IntervalsSource excluded = minuend;
        foreach (IntervalsSource exclusion in exclusions)
        {
            excluded = new NotContainedByIntervalsSource(excluded, exclusion);
        }

        return excluded;
    }

    private NotContainedByIntervalsSource(IntervalsSource minuend, IntervalsSource subtrahend) : base(minuend, subtrahend)
    {
    }

    protected override IntervalIterator Combine(IntervalIterator minuend, IntervalIterator subtrahend)
    {
        return new NotContainedByIterator(minuend, subtrahend);
    }

    public override ICollection<IntervalsSource> PullUpDisjunctions(int maxGaps)
    {
        if (maxGaps != Disjunctions.UNLIMITED_GAPS)
        {
            // the disjunctions were pulled up when this was built, so this only applies the limit
            return Disjunctions.PullUpThenLimitGaps(minuend, maxGaps, (m) => new NotContainedByIntervalsSource(m, subtrahend));
        }

        return Collections.Singleton<IntervalsSource>(this);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(minuend, subtrahend);
    }

    public override bool Equals(object other)
    {
        if (other is NotContainedByIntervalsSource o)
        {
            return Objects.Equals(this.minuend, o.minuend) && Objects.Equals(this.subtrahend, o.subtrahend);
        }

        return false;
    }

    public override string ToString()
    {
        return "NOT_CONTAINED_BY(" + minuend + "," + subtrahend + ")";
    }

    private class NotContainedByIterator : RelativeIterator
    {
        internal NotContainedByIterator(IntervalIterator a, IntervalIterator b) : base(a, b)
        {
        }

        public override int NextInterval()
        {
            if (bpos == false)
            {
                return a.NextInterval();
            }

            while (a.NextInterval() != NO_MORE_INTERVALS)
            {
                while (b.End() < a.End())
                {
                    if (b.NextInterval() == NO_MORE_INTERVALS)
                    {
                        return a.Start();
                    }
                }

                if (a.Start() < b.Start())
                {
                    return a.Start();
                }
            }

            return NO_MORE_INTERVALS;
        }
    }
}