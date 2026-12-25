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
    public int[] Freqs = IntsRef.EmptyInts;
    /// <summary>
    /// Length normalization factors
    /// </summary>
    public long[] Norms = LongsRef.EmptyLongs;
    /// <summary>
    /// Number of valid entries in the doc ID and float-valued feature arrays.
    /// </summary>
    public int Size;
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
        if (Freqs.Length < minSize)
        {
            Freqs = new int[ArrayUtil.Oversize(minSize, sizeof(int))];
            Norms = new long[Freqs.Length];
        }
    }

    /// <summary>
    /// Add the given pair of term frequency and norm at the end of this buffer, growing underlying
    /// arrays if necessary.
    /// </summary>
    public void Add(int freq, long norm)
    {
        if (Freqs.Length == Size)
        {
            Freqs = ArrayUtil.Grow(Freqs, Size + 1);
            Norms = ArrayUtil.GrowExact(Norms, Freqs.Length);
        }

        Freqs[Size] = freq;
        Norms[Size] = norm;
        Size++;
    }
}
