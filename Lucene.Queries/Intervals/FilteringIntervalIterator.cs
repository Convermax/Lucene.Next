using J2N;

namespace Lucene.Queries.Intervals;

internal abstract class FilteringIntervalIterator : ConjunctionIntervalIterator
{
    internal readonly IntervalIterator a;
    internal readonly IntervalIterator b;
    internal bool bpos;
    protected FilteringIntervalIterator(IntervalIterator a, IntervalIterator b) : base(DummyArrays.AsList(a, b))
    {
        this.a = a;
        this.b = b;
    }

    public override int Start()
    {
        if (bpos == false)
        {
            return NO_MORE_INTERVALS;
        }

        return a.Start();
    }

    public override int End()
    {
        if (bpos == false)
        {
            return NO_MORE_INTERVALS;
        }

        return a.End();
    }

    public override int Gaps()
    {
        return a.Gaps();
    }

    protected override void Reset()
    {
        bpos = b.NextInterval() != NO_MORE_INTERVALS;
    }
}
