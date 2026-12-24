using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// <para>
/// Exposes multi-valued view over a single-valued instance.
/// </para>
/// <para>
/// This can be used if you want to have one multi-valued implementation that works for single or
/// multi-valued types.
/// </para>
/// </summary>
internal sealed class SingletonSortedNumericDocValues : SortedNumericDocValues
{
    private readonly NumericDocValues @in;
    public SingletonSortedNumericDocValues(NumericDocValues @in)
    {
        if (@in.DocID() != -1)
        {
            throw new InvalidOperationException("iterator has already been used: docID=" + @in.DocID());
        }

        this.@in = @in;
    }

    /// <summary>
    /// Return the wrapped <see cref="NumericDocValues"/>
    /// </summary>
    public NumericDocValues GetNumericDocValues()
    {
        if (@in.DocID() != -1)
        {
            throw new InvalidOperationException("iterator has already been used: docID=" + @in.DocID());
        }

        return @in;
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

    public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
    {
        @in.IntoBitSet(upTo, bitSet, offset);
    }

    public override int DocIDRunEnd()
    {
        return @in.DocIDRunEnd();
    }

    public override void RangeIntoBitSet(int fromDoc, int toDoc, long minValue, long maxValue, FixedBitSet bitSet, int offset)
    {
        @in.RangeIntoBitSet(fromDoc, toDoc, minValue, maxValue, bitSet, offset);
    }

    public override long Cost()
    {
        return @in.Cost();
    }

    public override long NextValue()
    {
        return @in.LongValue();
    }

    public override int DocValueCount()
    {
        return 1;
    }
}
