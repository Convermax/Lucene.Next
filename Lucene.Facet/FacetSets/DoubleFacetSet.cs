using Lucene.Util;

namespace Lucene.Facet.FacetSets;

/// <summary>
/// A <see cref="FacetSet"/> which encodes double dimension values.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class DoubleFacetSet : FacetSet
{
    /// <summary>
    /// The raw dimension values of this facet set.
    /// </summary>
    public readonly double[] Values;

    /// <summary>
    /// Constructs a new instance of a facet set which stores <c>double</c> dimension values.
    /// </summary>
    public DoubleFacetSet(params double[] values) : base(ValidateValuesAndGetNumDims(values))
    {
        this.Values = values;
    }

    public override long[] GetComparableValues()
    {
        return Values.Select(x => NumericUtils.DoubleToSortableLong(x)).ToArray();
    }

    private static int ValidateValuesAndGetNumDims(params double[] values)
    {
        if (values == null || values.Length == 0)
        {
            throw new ArgumentException("values cannot be null or empty");
        }

        return values.Length;
    }
}
