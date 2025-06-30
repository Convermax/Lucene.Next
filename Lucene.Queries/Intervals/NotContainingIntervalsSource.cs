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
internal class NotContainingIntervalsSource : DifferenceIntervalsSource
{
    internal static IntervalsSource Build(IntervalsSource minuend, IntervalsSource subtrahend)
    {
        return Intervals.Or(Disjunctions.PullUp(minuend, ((s) => new NotContainingIntervalsSource(s, subtrahend))));
    }

    private NotContainingIntervalsSource(IntervalsSource minuend, IntervalsSource subtrahend) : base(minuend, subtrahend)
    {
    }

    protected override IntervalIterator Combine(IntervalIterator minuend, IntervalIterator subtrahend)
    {
        return new NotContainingIterator(minuend, subtrahend);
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
        if (other is NotContainingIntervalsSource == false)
            return false;
        NotContainingIntervalsSource o = (NotContainingIntervalsSource)(other);
        return Objects.Equals(this.minuend, o.minuend) && Objects.Equals(this.subtrahend, o.subtrahend);
    }

    public override string ToString()
    {
        return "NOT_CONTAINING(" + minuend + "," + subtrahend + ")";
    }

    private class NotContainingIterator : RelativeIterator
    {
        private NotContainingIterator(IntervalIterator minuend, IntervalIterator subtrahend) : base(minuend, subtrahend)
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
                while (b.Start() < a.Start() && b.End() < a.End())
                {
                    if (b.NextInterval() == NO_MORE_INTERVALS)
                    {
                        bpos = false;
                        return a.Start();
                    }
                }

                if (b.Start() > a.End())
                {
                    return a.Start();
                }
            }

            return NO_MORE_INTERVALS;
        }
    }
}