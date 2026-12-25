namespace Lucene.Util;

/// <summary>
/// Specialized <see cref="BytesRef"/> comparator that <see cref="StringSorter"/> has optimizations for.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public abstract class BytesRefComparator : IComparer<BytesRef>
{
    /// <summary>
    /// Comparing ByteRefs in natural order.
    /// </summary>
    public static readonly BytesRefComparator Natural = new AnonymousBytesRefComparator(int.MaxValue);
    private sealed class AnonymousBytesRefComparator : BytesRefComparator
    {
        public AnonymousBytesRefComparator(int comparedBytesCount) : base(comparedBytesCount)
        {
        }

        internal override int ByteAt(BytesRef @ref, int i)
        {
            if (@ref.Length <= i)
            {
                return -1;
            }

            return @ref.Bytes[@ref.Offset + i] & 0xFF;
        }

        public override int Compare(BytesRef o1, BytesRef o2, int k)
        {
            return Arrays.CompareUnsigned(o1.Bytes, o1.Offset + k, o1.Offset + o1.Length, o2.Bytes, o2.Offset + k, o2.Offset + o2.Length);
        }
    }

    internal readonly int comparedBytesCount;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    /// <param name = "comparedBytesCount">the maximum number of bytes to compare.</param>
    protected BytesRefComparator(int comparedBytesCount)
    {
        this.comparedBytesCount = comparedBytesCount;
    }

    /// <summary>
    /// Return the unsigned byte to use for comparison at index <c>i</c>, or <c>-1</c> if all bytes
    /// that are useful for comparisons are exhausted. This may only be called with a value of <c>i</c> between <c>0</c> included and <c>comparedBytesCount</c> excluded.
    /// </summary>
    internal abstract int ByteAt(BytesRef @ref, int i);
    public int Compare(BytesRef o1, BytesRef o2)
    {
        return Compare(o1, o2, 0);
    }

    /// <summary>
    /// Compare two bytes refs that first k bytes are already guaranteed to be equal.
    /// </summary>
    public virtual int Compare(BytesRef o1, BytesRef o2, int k)
    {
        for (int i = k; i < comparedBytesCount; ++i)
        {
            int b1 = ByteAt(o1, i);
            int b2 = ByteAt(o2, i);
            if (b1 != b2)
            {
                return b1 - b2;
            }
            else if (b1 == -1)
            {
                break;
            }
        }

        return 0;
    }
}
