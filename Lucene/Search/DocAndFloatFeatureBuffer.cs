using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Wrapper around parallel arrays storing doc IDs and their corresponding features, stored as Java
/// floats. These features may be anything, but are typically a term frequency or a score.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class DocAndFloatFeatureBuffer
{
    private static readonly float[] EmptyFloats = new float[0];
    /// <summary>
    /// Doc IDs
    /// </summary>
    public int[] Docs = IntsRef.EmptyInts;
    /// <summary>
    /// Float-valued features
    /// </summary>
    public float[] Features = EmptyFloats;
    /// <summary>
    /// Number of valid entries in the doc ID and float-valued feature arrays.
    /// </summary>
    public int Size;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public DocAndFloatFeatureBuffer()
    {
    }

    /// <summary>
    /// Grow both arrays to ensure that they can store at least the given number of entries.
    /// </summary>
    public void GrowNoCopy(int minSize)
    {
        if (Docs.Length < minSize)
        {
            Docs = ArrayUtil.GrowNoCopy(Docs, minSize);
            Features = new float[Docs.Length];
        }
    }

    /// <summary>
    /// Remove entries from this buffer if their bit is unset in the given <see cref="IBits"/>.
    /// </summary>
    public void Apply(IBits liveDocs)
    {
        if (liveDocs is FilteredBlockBulkScorer.WindowBits window)
        {
            Apply(window.Bits.Bits, window.Offset);
            return;
        }

        int newSize = 0;
        for (int i = 0; i < Size; ++i)
        {
            if (liveDocs[Docs[i]])
            {
                Docs[newSize] = Docs[i];
                Features[newSize] = Features[i];
                newSize++;
            }
        }

        this.Size = newSize;
    }

    // No branch: which documents a filter lets through is what the processor cannot foresee
    private void Apply(long[] bits, int offset)
    {
        ReadOnlySpan<int> docs = Docs.AsSpan(0, Size);
        int newSize = 0;
        for (int i = 0; i < docs.Length; ++i)
        {
            int doc = docs[i], bit = doc - offset;
            Docs[newSize] = doc;
            Features[newSize] = Features[i];
            newSize += (int)(bits[bit >> 6] >>> bit) & 1;
        }

        Size = newSize;
    }
}
