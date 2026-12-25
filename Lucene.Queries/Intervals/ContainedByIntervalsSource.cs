namespace Lucene.Queries.Intervals;

internal class ContainedByIntervalsSource : ConjunctionIntervalsSource
{
    internal static IntervalsSource Build(IntervalsSource small, IntervalsSource big)
    {
        return Lucene.Queries.Intervals.Intervals.Or(Disjunctions.PullUpThrough(big, Disjunctions.UnlimitedGaps, (s) => new ContainedByIntervalsSource(small, s)));
    }

    private readonly IntervalsSource small;
    private readonly IntervalsSource big;
    private ContainedByIntervalsSource(IntervalsSource small, IntervalsSource big) : base(Arrays.AsList(small, big))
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
                return IntervalIterator.NoMoreIntervals;
            }

            while (a.NextInterval() != IntervalIterator.NoMoreIntervals)
            {
                while (b.End() < a.End())
                {
                    if (b.NextInterval() == IntervalIterator.NoMoreIntervals)
                    {
                        bpos = false;
                        return IntervalIterator.NoMoreIntervals;
                    }
                }

                if (b.Start() <= a.Start())
                {
                    return a.Start();
                }
            }

            bpos = false;
            return IntervalIterator.NoMoreIntervals;
        }
    }

    protected override IIntervalMatchesIterator CreateMatchesIterator(IntervalIterator it, IReadOnlyList<IIntervalMatchesIterator> subs)
    {
        if (Asserts.Enabled && !(subs.Count == 2))
            throw new InvalidOperationException("subs.Count==2");
        // the only sub source we care is the "small" source
        return new ConjunctionMatchesIterator(it, new List<IIntervalMatchesIterator> { subs[0] });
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
        ICollection<IntervalsSource> smalls = maxGaps == Disjunctions.UnlimitedGaps ? new List<IntervalsSource> { small } : small.PullUpDisjunctions(maxGaps);
        IList<IntervalsSource> pulledUp = new List<IntervalsSource>();
        foreach (IntervalsSource s in smalls)
        {
            pulledUp.AddAll(Disjunctions.PullUpThrough(big, Disjunctions.UnlimitedGaps, (b) => new ContainedByIntervalsSource(s, b)));
        }

        return pulledUp;
    }

    public override int GetHashCode()
    {
        return Objects.Hash(subSources.Select(v => v.GetHashCode()));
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
