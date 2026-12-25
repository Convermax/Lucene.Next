using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Wrapper around parallel arrays storing doc IDs and their corresponding features, stored as Java
/// floats. These features may be anything, but are typically a term frequency or a score.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class DocAndFloatFeatureBuffer
{
    private static readonly float[] EMPTY_FLOATS = new float[0];
    /// <summary>
    /// Doc IDs
    /// </summary>
    public int[] docs = IntsRef.EMPTY_INTS;
    /// <summary>
    /// Float-valued features
    /// </summary>
    public float[] features = EMPTY_FLOATS;
    /// <summary>
    /// Number of valid entries in the doc ID and float-valued feature arrays.
    /// </summary>
    public int size;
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
        if (docs.Length < minSize)
        {
            docs = ArrayUtil.GrowNoCopy(docs, minSize);
            features = new float[docs.Length];
        }
    }

    /// <summary>
    /// Remove entries from this buffer if their bit is unset in the given <see cref="IBits"/>.
    /// </summary>
    public void Apply(IBits liveDocs)
    {
        int newSize = 0;
        for (int i = 0; i < size; ++i)
        {
            if (liveDocs[docs[i]])
            {
                docs[newSize] = docs[i];
                features[newSize] = features[i];
                newSize++;
            }
        }

        this.size = newSize;
    }
}
