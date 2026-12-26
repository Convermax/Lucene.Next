using Lucene.Documents;
using Lucene.Search;
using static Lucene.Documents.DoubleRange;

namespace Lucene.Facet.RangeOnRange;

/// <summary>
/// Represents counts for double range on range faceting. To be more specific, this means that given
/// a range (or list of ranges), this class will count all the documents in the index (or that match
/// a fast match query) that contain ranges that "match" the provided ranges. These ranges are
/// specified by the field parameter and expected to be of type <see cref="Lucene.Documents.DoubleRangeDocValuesField"/>. Matching is defined by the queryType
/// param, you can see the type of matching supported by looking at <see cref="Lucene.Documents.RangeFieldQuery.QueryType"/>. In addition, this class supports
/// multidimensional ranges. A multidimensional range will be counted as a match if every dimension
/// matches the corresponding indexed range's dimension.
/// </summary>
public class DoubleRangeOnRangeFacetCounts : RangeOnRangeFacetCounts
{
    /// <summary>
    /// Constructor without the fast match query, see other constructor description for more details.
    /// </summary>
    public DoubleRangeOnRangeFacetCounts(string field, FacetsCollector hits, RangeFieldQuery.QueryType queryType, params DoubleRange[] ranges) : base(field, hits, queryType, null, sizeof(double), GetEncodedRanges(ranges), Range.GetLabelsFromRanges(ranges))
    {
    }

    /// <summary>
    /// Represents counts for double range on range faceting. See class javadoc for more details.
    /// </summary>
    /// <param name="field">specifies a <see cref="Lucene.Documents.DoubleRangeDocValuesField"/> that will
    ///     define the indexed ranges</param>
    /// <param name="hits">hits we want to count against</param>
    /// <param name="queryType">type of intersection we want to count (IE: range intersection, range contains,
    ///     etc.)</param>
    /// <param name="fastMatchQuery">query to quickly discard hits using some heuristic</param>
    /// <param name="ranges">ranges we want the counts of</param>
    /// <exception cref="IOException">low level exception</exception>
    public DoubleRangeOnRangeFacetCounts(string field, FacetsCollector hits, RangeFieldQuery.QueryType queryType, Query fastMatchQuery, params DoubleRange[] ranges) : base(field, hits, queryType, fastMatchQuery, sizeof(double), GetEncodedRanges(ranges), Range.GetLabelsFromRanges(ranges))
    {
    }

    private static byte[][] GetEncodedRanges(params DoubleRange[] ranges)
    {
        byte[][] result = new byte[ranges.Length][];

        for (int row = 0; row < result.Length; row++)
        {
            result[row] = new byte[2 * sizeof(double) * ranges[0].Dims];
        }

        for (int i = 0; i < ranges.Length; i++)
        {
            VerifyAndEncode(ranges[i].Min, ranges[i].Max, result[i]);
        }

        return result;
    }
}
