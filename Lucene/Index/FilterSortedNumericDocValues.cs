namespace Lucene.Index;

/// <summary>
/// Delegates all methods to a wrapped <see cref="SortedNumericDocValues"/>.
/// </summary>
public abstract class FilterSortedNumericDocValues : SortedNumericDocValues
{
    /// <summary>
    /// Wrapped values
    /// </summary>
    protected readonly SortedNumericDocValues @in;
    /// <summary>
    /// Sole constructor
    /// </summary>
    public FilterSortedNumericDocValues(SortedNumericDocValues @in)
    {
        Objects.RequireNonNull(@in);
        this.@in = @in;
    }

    public override bool AdvanceExact(int target)
    {
        return @in.AdvanceExact(target);
    }

    public override long NextValue()
    {
        return @in.NextValue();
    }

    public override int DocValueCount()
    {
        return @in.DocValueCount();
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
}
