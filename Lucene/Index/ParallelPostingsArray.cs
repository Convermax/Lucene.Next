using Lucene.Util;

namespace Lucene.Index;

internal class ParallelPostingsArray
{
    internal static readonly int BYTES_PER_POSTING = 3 * sizeof(int);
    internal readonly int size;
    // maps term ID to the terms's text start in the bytesHash
    internal readonly int[] textStarts;
    // maps term ID to current stream address
    internal readonly int[] addressOffset;
    // maps term ID to stream start offset in the byte pool
    internal readonly int[] byteStarts;
    internal ParallelPostingsArray(int size)
    {
        this.size = size;
        textStarts = new int[size];
        addressOffset = new int[size];
        byteStarts = new int[size];
    }

    internal virtual int BytesPerPosting()
    {
        return BYTES_PER_POSTING;
    }

    internal virtual ParallelPostingsArray NewInstance(int size)
    {
        return new ParallelPostingsArray(size);
    }

    internal ParallelPostingsArray Grow()
    {
        int newSize = ArrayUtil.Oversize(size + 1, BytesPerPosting());
        ParallelPostingsArray newArray = NewInstance(newSize);
        CopyTo(newArray, size);
        return newArray;
    }

    internal virtual void CopyTo(ParallelPostingsArray toArray, int numToCopy)
    {
        Array.Copy(textStarts, 0, toArray.textStarts, 0, numToCopy);
        Array.Copy(addressOffset, 0, toArray.addressOffset, 0, numToCopy);
        Array.Copy(byteStarts, 0, toArray.byteStarts, 0, numToCopy);
    }
}
