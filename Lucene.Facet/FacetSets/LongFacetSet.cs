namespace Lucene.Facet.FacetSets;

/// <summary>
/// A <see cref="FacetSet"/> which encodes long dimension values.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class LongFacetSet : FacetSet
{
    /// <summary>
    /// The raw dimension values of this facet set.
    /// </summary>
    public readonly long[] Values;

    /// <summary>
    /// Constructs a new instance of a facet set which stores <c>long</c> dimension values.
    /// </summary>
    public LongFacetSet(params long[] values) : base(ValidateValuesAndGetNumDims(values))
    {
        this.Values = values;
    }

    public override long[] GetComparableValues()
    {
        return Values;
    }

    private static int ValidateValuesAndGetNumDims(params long[] values)
    {
        if (values == null || values.Length == 0)
        {
            throw new ArgumentException("values cannot be null or empty");
        }

        return values.Length;
    }
}
