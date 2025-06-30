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
        return Intervals.Or(Disjunctions.PullUp(subtrahend, ((s) => new NotContainedByIntervalsSource(minuend, s))));
    }

    private NotContainedByIntervalsSource(IntervalsSource minuend, IntervalsSource subtrahend) : base(minuend, subtrahend)
    {
    }

    protected override IntervalIterator Combine(IntervalIterator minuend, IntervalIterator subtrahend)
    {
        return new NotContainedByIterator(minuend, subtrahend);
    }

    public override Collection<IntervalsSource> PullUpDisjunctions()
    {
        return Collections.SingletonList(this);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(minuend, subtrahend);
    }

    public override bool Equals(object other)
    {
        if (other is NotContainedByIntervalsSource == false)
            return false;
        NotContainedByIntervalsSource o = (NotContainedByIntervalsSource)(other);
        return Objects.Equals(this.minuend, o.minuend) && Objects.Equals(this.subtrahend, o.subtrahend);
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