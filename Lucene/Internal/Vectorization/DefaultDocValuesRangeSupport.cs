using Lucene.Util;

namespace Lucene.Internal.Vectorization;

/// <summary>
/// Scalar (non-SIMD) implementation of <see cref="IDocValuesRangeSupport"/>.
/// </summary>
internal sealed class DefaultDocValuesRangeSupport : IDocValuesRangeSupport
{
    internal static readonly DefaultDocValuesRangeSupport Instance = new DefaultDocValuesRangeSupport();
    private DefaultDocValuesRangeSupport()
    {
    }

    public void RangeIntoBitSet(LongValues values, int fromDoc, int toDoc, long minValue, long maxValue, FixedBitSet bitSet, int offset)
    {
        // Scalar fallback implementation
        for (int d = fromDoc; d < toDoc; d++)
        {
            long v = values[d];
            if (v >= minValue && v <= maxValue)
            {
                bitSet.Set(d - offset);
            }
        }
    }
}
