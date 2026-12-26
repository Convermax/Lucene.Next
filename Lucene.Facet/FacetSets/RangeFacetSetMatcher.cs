namespace Lucene.Facet.FacetSets;

/// <summary>
/// A <see cref="FacetSetMatcher"/> which considers a set as a match if all dimensions fall within the
/// given corresponding range.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class RangeFacetSetMatcher : FacetSetMatcher
{
    private readonly long[] lowerRanges;
    private readonly long[] upperRanges;

    /// <summary>
    /// Constructs an instance to match facet sets with dimensions that fall within the given ranges.
    /// </summary>
    public RangeFacetSetMatcher(string label, params DimRange[] dimRanges) : base(label, GetDims(dimRanges))
    {
        this.lowerRanges = Arrays.Stream(dimRanges).MapToLong(x => x.Min).ToArray();
        this.upperRanges = Arrays.Stream(dimRanges).MapToLong(x => x.Max).ToArray();
    }

    public override bool Matches(long[] dimValues)
    {
        if (Asserts.Enabled && !(dimValues.Length == Dims))
            throw new InvalidOperationException("Encoded dimensions (dims=" + dimValues.Length + ") is incompatible with range dimensions (dims=" + Dims + ")");

        for (int i = 0; i < dimValues.Length; i++)
        {
            if (dimValues[i] < lowerRanges[i])
            {
                // Doc's value is too low in this dimension
                return false;
            }

            if (dimValues[i] > upperRanges[i])
            {
                // Doc's value is too high in this dimension
                return false;
            }
        }

        return true;
    }

    private static int GetDims(params DimRange[] dimRanges)
    {
        if (dimRanges == null || dimRanges.Length == 0)
        {
            throw new ArgumentException("dimRanges cannot be null or empty");
        }

        return dimRanges.Length;
    }
}
