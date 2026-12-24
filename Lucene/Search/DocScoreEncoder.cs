using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// An encoder do encode (doc, score) pair as a long whose sort order is same as <c>(o1, o2) -&gt; Float.compare(o1.score, o2.score)).thenComparing(Comparator.comparingInt((ScoreDoc o) -&gt; o.doc).reversed())</c>
/// </summary>
internal class DocScoreEncoder
{
    internal static readonly long LEAST_COMPETITIVE_CODE = Encode(int.MaxValue, float.NegativeInfinity);
    internal static long Encode(int docId, float score)
    {
        return (((long)NumericUtils.FloatToSortableInt(score)) << 32) | (int.MaxValue - docId);
    }

    internal static float ToScore(long value)
    {
        return NumericUtils.SortableIntToFloat((int)(value >>> 32));
    }

    internal static int DocId(long value)
    {
        return int.MaxValue - ((int)value);
    }
}
