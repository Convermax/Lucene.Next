namespace Lucene.Queries.Intervals;

/// <summary>
/// Wraps an <see cref="IntervalIterator"/> and passes through those intervals that match the <c>Accept()</c> function
/// </summary>
public abstract class IntervalFilter : IntervalIterator
{
    protected readonly IntervalIterator @in;
    /// <summary>
    /// Create a new filter
    /// </summary>
    public IntervalFilter(IntervalIterator @in)
    {
        this.@in = Objects.RequireNonNull(@in);
    }

    public override int DocID()
    {
        return @in.DocID();
    }

    public override int NextDoc()
    {
        return @in.NextDoc();
    }

    public override int Advance(int target)
    {
        return @in.Advance(target);
    }

    public override long Cost()
    {
        return @in.Cost();
    }

    public override int Start()
    {
        return @in.Start();
    }

    public override int End()
    {
        return @in.End();
    }

    public override int Gaps()
    {
        return @in.Gaps();
    }

    public override float MatchCost()
    {
        return @in.MatchCost();
    }

    /// <returns><c>true</c> if the wrapped iterator's interval should be passed on</returns>
    protected abstract bool Accept();
    public override int NextInterval()
    {
        int next;
        do
        {
            next = @in.NextInterval();
        }
        while (next != IntervalIterator.NO_MORE_INTERVALS && Accept() == false);
        return next;
    }
}
