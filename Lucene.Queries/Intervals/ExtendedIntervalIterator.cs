namespace Lucene.Queries.Intervals;

/// <summary>
/// <para>
/// Wraps an IntervalIterator and extends the bounds of its intervals
/// </para>
/// <para>
/// Useful for specifying gaps in an ordered iterator; if you want to match `a b [2 spaces] c`,
/// you can search for phrase(a, extended(b, 0, 2), c)
/// </para>
/// <para>
/// An interval with prefix bounds extended by n will skip over matches that appear in positions
/// lower than n
/// </para>
/// </summary>
internal class ExtendedIntervalIterator : IntervalIterator
{
    private readonly IntervalIterator @in;
    private readonly int before;
    private readonly int after;
    private bool positioned;
    /// <summary>
    /// Create a new ExtendedIntervalIterator
    /// </summary>
    /// <param name = "in">the iterator to wrap</param>
    /// <param name = "before">the number of positions to extend before the delegated interval</param>
    /// <param name = "after">the number of positions to extend beyond the delegated interval</param>
    internal ExtendedIntervalIterator(IntervalIterator @in, int before, int after)
    {
        this.@in = @in;
        this.before = before;
        this.after = after;
    }

    public override int Start
    {
        get
        {
            if (positioned == false)
            {
                return -1;
            }

            int start = @in.Start;
            if (start == NoMoreIntervals)
            {
                return NoMoreIntervals;
            }

            return Math.Max(0, start - before);
        }
    }

    public override int End
    {
        get
        {
            if (positioned == false)
            {
                return -1;
            }

            int end = @in.End;
            if (end == NoMoreIntervals)
            {
                return NoMoreIntervals;
            }

            end += after;
            if (end < 0 || end == NoMoreIntervals)
            {
                // overflow
                end = NoMoreIntervals - 1;
            }

            return end;
        }
    }

    public override int Gaps => @in.Gaps;

    public override int NextInterval()
    {
        positioned = true;
        @in.NextInterval();
        return Start;
    }

    public override float MatchCost => @in.MatchCost;

    public override int DocID => @in.DocID;

    public override int NextDoc()
    {
        positioned = false;
        return @in.NextDoc();
    }

    public override int Advance(int target)
    {
        positioned = false;
        return @in.Advance(target);
    }

    public override long Cost => @in.Cost;
}
