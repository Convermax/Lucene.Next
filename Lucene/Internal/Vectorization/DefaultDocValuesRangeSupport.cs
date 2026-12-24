using Lucene.Util;

namespace Lucene.Internal.Vectorization;

internal sealed class DefaultDocValuesRangeSupport : DocValuesRangeSupport
{
    internal static readonly DefaultDocValuesRangeSupport INSTANCE = new DefaultDocValuesRangeSupport();
    private DefaultDocValuesRangeSupport()
    {
    }

    public void RangeIntoBitSet(Lucene.Util.LongValues values, int fromDoc, int toDoc, long minValue, long maxValue, FixedBitSet bitSet, int offset)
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
