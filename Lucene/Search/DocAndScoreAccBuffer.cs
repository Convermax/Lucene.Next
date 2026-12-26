using System.Runtime.Intrinsics;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Wrapper around parallel arrays storing doc IDs and their corresponding score accumulators.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class DocAndScoreAccBuffer
{
    private static readonly double[] EmptyDoubles = new double[0];
    /// <summary>
    /// Doc IDs
    /// </summary>
    public int[] Docs = IntsRef.EmptyInts;
    /// <summary>
    /// Scores
    /// </summary>
    public double[] Scores = EmptyDoubles;
    /// <summary>
    /// Number of valid entries in the doc ID and score arrays.
    /// </summary>
    public int Size;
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
        if (Docs.Length < minSize)
        {
            Docs = ArrayUtil.GrowNoCopy(Docs, minSize);
            Scores = new double[Docs.Length];
        }
    }

    /// <summary>
    /// Grow both arrays to ensure that they can store at least the given number of entries. Existing
    /// content is preserved.
    /// </summary>
    public void Grow(int minSize)
    {
        if (Docs.Length < minSize)
        {
            Docs = ArrayUtil.Grow(Docs, minSize);
            Scores = ArrayUtil.GrowExact(Scores, Docs.Length);
        }
    }

    /// <summary>
    /// Copy content from the given <see cref="DocAndFloatFeatureBuffer"/>, expanding float scores to
    /// doubles.
    /// </summary>
    public void CopyFrom(DocAndFloatFeatureBuffer buffer)
    {
        GrowNoCopy(buffer.Size);
        Array.Copy(buffer.Docs, 0, Docs, 0, buffer.Size);
        int upTo = 0;
        if (Vector256.IsHardwareAccelerated)
        {
            for (; upTo <= buffer.Size - Vector256<float>.Count; upTo += Vector256<float>.Count)
            {
                (Vector256<double> lower, Vector256<double> upper) = Vector256.Widen(Vector256.Create(buffer.Features, upTo));
                lower.CopyTo(Scores, upTo);
                upper.CopyTo(Scores, upTo + Vector256<double>.Count);
            }
        }

        for (int i = upTo; i < buffer.Size; ++i)
        {
            Scores[i] = buffer.Features[i];
        }

        this.Size = buffer.Size;
    }
}
