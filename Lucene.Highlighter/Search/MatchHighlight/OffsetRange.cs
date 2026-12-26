namespace Lucene.Search.MatchHighlight;

/// <summary>
/// A non-empty range of offset positions.
/// </summary>
public class OffsetRange : ICloneable
{
    /// <summary>
    /// Start index, inclusive.
    /// </summary>
    public readonly int From;

    /// <summary>
    /// End index, exclusive.
    /// </summary>
    public readonly int To;

    /// <param name="from">Start index, inclusive.</param>
    /// <param name="to">End index, exclusive.</param>
    public OffsetRange(int from, int to)
    {
        if (Asserts.Enabled && !(from <= to))
            throw new InvalidOperationException("A non-empty offset range is required: " + from + "-" + to);
        this.From = from;
        this.To = to;
    }

    public virtual int Length => To - From;

    public override string ToString()
    {
        return "[from=" + From + ", to=" + To + "]";
    }

    public override bool Equals(object other)
    {
        if (other == this)
            return true;
        if (other is OffsetRange that)
        {
            return From == that.From && To == that.To;
        }
        else
        {
            return false;
        }
    }

    public override int GetHashCode()
    {
        return Objects.Hash(From, To);
    }

    /// <summary>
    /// Returns a sub-range of this range (a copy). Subclasses should override and return an
    /// appropriate type covariant so that payloads are not lost.
    /// </summary>
    public virtual OffsetRange Slice(int from, int to)
    {
        if (Asserts.Enabled && !(from >= this.From))
            throw new InvalidOperationException("from>=this.From");
        if (Asserts.Enabled && !(to <= this.To))
            throw new InvalidOperationException("to<=this.To");
        return new OffsetRange(from, to);
    }

    /// <returns><c>true</c> if this range contains or is equal to <c>other</c>.</returns>
    public virtual bool Contains(OffsetRange other)
    {
        return From <= other.From && To >= other.To;
    }

    public virtual OffsetRange Clone()
    {
        return new OffsetRange(From, To);
    }

    object ICloneable.Clone() => Clone();
}
