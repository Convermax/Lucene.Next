using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// Wrapper around parallel arrays storing term frequencies and length normalization factors.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class FreqAndNormBuffer
{
    /// <summary>
    /// Term frequencies
    /// </summary>
    public int[] freqs = IntsRef.EMPTY_INTS;
    /// <summary>
    /// Length normalization factors
    /// </summary>
    public long[] norms = LongsRef.EMPTY_LONGS;
    /// <summary>
    /// Number of valid entries in the doc ID and float-valued feature arrays.
    /// </summary>
    public int size;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public FreqAndNormBuffer()
    {
    }

    /// <summary>
    /// Grow both arrays to ensure that they can store at least the given number of entries.
    /// </summary>
    public void GrowNoCopy(int minSize)
    {
        if (freqs.Length < minSize)
        {
            freqs = new int[ArrayUtil.Oversize(minSize, sizeof(int))];
            norms = new long[freqs.Length];
        }
    }

    /// <summary>
    /// Add the given pair of term frequency and norm at the end of this buffer, growing underlying
    /// arrays if necessary.
    /// </summary>
    public void Add(int freq, long norm)
    {
        if (freqs.Length == size)
        {
            freqs = ArrayUtil.Grow(freqs, size + 1);
            norms = ArrayUtil.GrowExact(norms, freqs.Length);
        }

        freqs[size] = freq;
        norms[size] = norm;
        size++;
    }
}
