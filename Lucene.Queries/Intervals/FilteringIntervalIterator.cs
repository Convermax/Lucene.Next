namespace Lucene.Queries.Intervals;

internal abstract class FilteringIntervalIterator : ConjunctionIntervalIterator
{
    internal readonly IntervalIterator a;
    internal readonly IntervalIterator b;
    internal bool bpos;
    protected FilteringIntervalIterator(IntervalIterator a, IntervalIterator b) : base(Arrays.AsList(a, b))
    {
        this.a = a;
        this.b = b;
    }

    public override int Start
    {
        get
        {
            if (bpos == false)
            {
                return NoMoreIntervals;
            }

            return a.Start;
        }
    }

    public override int End
    {
        get
        {
            if (bpos == false)
            {
                return NoMoreIntervals;
            }

            return a.End;
        }
    }

    public override int Gaps => a.Gaps;

    protected override void Reset()
    {
        bpos = b.NextInterval() != NoMoreIntervals;
    }
}
