namespace Lucene.Util;

/// <summary>
/// Immutable twin of FixedBitSet.
/// </summary>
internal sealed class FixedBits : IBits
{
    internal readonly FixedBitSet bitSet;
    internal FixedBits(long[] bits, int length)
    {
        this.bitSet = new FixedBitSet(bits, length);
    }

    public bool Get(int index)
    {
        return bitSet[index];
    }

    public void ApplyMask(FixedBitSet dest, int offset)
    {
        bitSet.ApplyMask(dest, offset);
    }

    public int Length()
    {
        return bitSet.Length();
    }
}
