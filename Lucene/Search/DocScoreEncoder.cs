using Lucene.Util;

namespace Lucene.Search;

internal class DocScoreEncoder
{
    internal static readonly long LEAST_COMPETITIVE_CODE = Encode(int.MaxValue, float.NegativeInfinity);
    internal static long Encode(int docId, float score)
    {
        return (((long)(NumericUtils.FloatToSortableInt(score))) << 32) | (int.MaxValue - docId);
    }

    internal static float ToScore(long value)
    {
        return NumericUtils.SortableIntToFloat((int)((value >>> 32)));
    }

    internal static int DocId(long value)
    {
        return int.MaxValue - ((int)(value));
    }
}
