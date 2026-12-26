using System.Numerics;
using System.Runtime.Intrinsics;

namespace Lucene.Search.Comparators;

/// <summary>
/// What a <see cref="ILeafFieldComparator"/> can also be. Java compares one document after the other with the last of the best ones, and mostly it is
/// worse. This looks for the next better one among many.
/// </summary>
internal interface IBlockComparator
{
    /// <summary>
    /// Whether this can be asked for blocks: every document has a value, and nobody has overridden how two of them compare.
    /// </summary>
    bool HasBlocks { get; }

    /// <summary>
    /// The documents that the next questions are about, which are in order.
    /// </summary>
    void LoadBlock(int[] docs, int size);

    /// <summary>
    /// The place of the first one, from <c>i</c> on, that is better than the bottom, or how many documents there are.
    /// </summary>
    int NextCompetitive(int i, bool reverse);
}

internal static class BlockComparator
{
    /// <summary>
    /// The place of the first value, from <c>i</c> on, that is less than the bound, or greater if that is asked for.
    /// </summary>
    internal static int NextBeyond<T>(ReadOnlySpan<T> values, int i, T bound, bool greater)
        where T : unmanaged, IBinaryInteger<T>
    {
        if (Vector256.IsHardwareAccelerated)
        {
            Vector256<T> bounds = Vector256.Create(bound);
            for (; i <= values.Length - Vector256<T>.Count; i += Vector256<T>.Count)
            {
                Vector256<T> some = Vector256.Create(values.Slice(i));
                uint beyond = (greater ? Vector256.GreaterThan(some, bounds) : Vector256.LessThan(some, bounds)).ExtractMostSignificantBits();
                if (beyond != 0)
                {
                    return i + BitOperations.TrailingZeroCount(beyond);
                }
            }
        }

        while (i < values.Length && !(greater ? values[i] > bound : values[i] < bound))
        {
            i++;
        }

        return i;
    }
}
