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
internal class NonOverlappingIntervalsSource : DifferenceIntervalsSource
{
    internal NonOverlappingIntervalsSource(IntervalsSource minuend, IntervalsSource subtrahend) : base(minuend, subtrahend)
    {
    }

    protected override IntervalIterator Combine(IntervalIterator minuend, IntervalIterator subtrahend)
    {
        return new NonOverlappingIterator(minuend, subtrahend);
    }

    public override ICollection<IntervalsSource> PullUpDisjunctions(int maxGaps)
    {
        if (maxGaps != Disjunctions.UNLIMITED_GAPS)
        {
            // a narrower minuend overlaps less, so hiding a wider one loses nothing
            return Disjunctions.PullUpThrough(minuend, maxGaps, (m) => new NonOverlappingIntervalsSource(m, subtrahend));
        }

        return Collections.Singleton<IntervalsSource>(this);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(minuend, subtrahend);
    }

    public override bool Equals(object other)
    {
        if (other is NonOverlappingIntervalsSource o)
        {
            return Objects.Equals(this.minuend, o.minuend) && Objects.Equals(this.subtrahend, o.subtrahend);
        }

        return false;
    }

    public override string ToString()
    {
        return "NON_OVERLAPPING(" + minuend + "," + subtrahend + ")";
    }

    private class NonOverlappingIterator : RelativeIterator
    {
        public NonOverlappingIterator(IntervalIterator minuend, IntervalIterator subtrahend) : base(minuend, subtrahend)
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
                while (b.End() < a.Start())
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