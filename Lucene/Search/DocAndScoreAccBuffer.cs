using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Wrapper around parallel arrays storing doc IDs and their corresponding score accumulators.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class DocAndScoreAccBuffer
{
    private static readonly double[] EMPTY_DOUBLES = new double[0];
    /// <summary>
    /// Doc IDs
    /// </summary>
    public int[] docs = IntsRef.EMPTY_INTS;
    /// <summary>
    /// Scores
    /// </summary>
    public double[] scores = EMPTY_DOUBLES;
    /// <summary>
    /// Number of valid entries in the doc ID and score arrays.
    /// </summary>
    public int size;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public DocAndScoreAccBuffer()
    {
    }

    /// <summary>
    /// Grow both arrays to ensure that they can store at least the given number of entries. Existing
    /// content may be discarded.
    /// </summary>
    public void GrowNoCopy(int minSize)
    {
        if (docs.Length < minSize)
        {
            docs = ArrayUtil.GrowNoCopy(docs, minSize);
            scores = new double[docs.Length];
        }
    }

    /// <summary>
    /// Grow both arrays to ensure that they can store at least the given number of entries. Existing
    /// content is preserved.
    /// </summary>
    public void Grow(int minSize)
    {
        if (docs.Length < minSize)
        {
            docs = ArrayUtil.Grow(docs, minSize);
            scores = ArrayUtil.GrowExact(scores, docs.Length);
        }
    }

    /// <summary>
    /// Copy content from the given <see cref="DocAndFloatFeatureBuffer"/>, expanding float scores to
    /// doubles.
    /// </summary>
    public void CopyFrom(DocAndFloatFeatureBuffer buffer)
    {
        GrowNoCopy(buffer.size);
        Array.Copy(buffer.docs, 0, docs, 0, buffer.size);
        for (int i = 0; i < buffer.size; ++i)
        {
            scores[i] = buffer.features[i];
        }

        this.size = buffer.size;
    }
}
