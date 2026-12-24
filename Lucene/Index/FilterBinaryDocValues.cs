using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// Delegates all methods to a wrapped <see cref="BinaryDocValues"/>.
/// </summary>
public abstract class FilterBinaryDocValues : BinaryDocValues
{
    /// <summary>
    /// Wrapped values
    /// </summary>
    protected readonly BinaryDocValues @in;
    /// <summary>
    /// Sole constructor
    /// </summary>
    protected FilterBinaryDocValues(BinaryDocValues @in)
    {
        Objects.RequireNonNull(@in);
        this.@in = @in;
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

    public override bool AdvanceExact(int target)
    {
        return @in.AdvanceExact(target);
    }

    public override long Cost()
    {
        return @in.Cost();
    }

    public override BytesRef BinaryValue()
    {
        return @in.BinaryValue();
    }
}
