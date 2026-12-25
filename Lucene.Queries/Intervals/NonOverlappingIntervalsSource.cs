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
        if (maxGaps != Disjunctions.UnlimitedGaps)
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
        internal NonOverlappingIterator(IntervalIterator minuend, IntervalIterator subtrahend) : base(minuend, subtrahend)
        {
        }

        public override int NextInterval()
        {
            if (bpos == false)
            {
                return a.NextInterval();
            }

            while (a.NextInterval() != NoMoreIntervals)
            {
                while (b.End() < a.Start())
                {
                    if (b.NextInterval() == NoMoreIntervals)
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

            return NoMoreIntervals;
        }
    }
}
