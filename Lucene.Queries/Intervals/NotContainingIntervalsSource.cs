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
        return Lucene.Queries.Intervals.Intervals.Or(Disjunctions.PullUpThrough(minuend, Disjunctions.UNLIMITED_GAPS, (s) => new NotContainingIntervalsSource(s, subtrahend)));
    }

    private NotContainingIntervalsSource(IntervalsSource minuend, IntervalsSource subtrahend) : base(minuend, subtrahend)
    {
    }

    protected override IntervalIterator Combine(IntervalIterator minuend, IntervalIterator subtrahend)
    {
        return new NotContainingIterator(minuend, subtrahend);
    }

    public override ICollection<IntervalsSource> PullUpDisjunctions(int maxGaps)
    {
        if (maxGaps != Disjunctions.UNLIMITED_GAPS)
        {
            // the disjunctions were pulled up when this was built, so this only applies the limit
            return Disjunctions.PullUpThenLimitGaps(minuend, maxGaps, (m) => new NotContainingIntervalsSource(m, subtrahend));
        }

        return Collections.Singleton<IntervalsSource>(this);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(minuend, subtrahend);
    }

    public override bool Equals(object other)
    {
        if (other is NotContainingIntervalsSource o)
        {
            return Objects.Equals(this.minuend, o.minuend) && Objects.Equals(this.subtrahend, o.subtrahend);
        }

        return false;
    }

    public override string ToString()
    {
        return "NOT_CONTAINING(" + minuend + "," + subtrahend + ")";
    }

    private class NotContainingIterator : RelativeIterator
    {
        public NotContainingIterator(IntervalIterator minuend, IntervalIterator subtrahend) : base(minuend, subtrahend)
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