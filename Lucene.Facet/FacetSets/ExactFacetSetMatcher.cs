namespace Lucene.Facet.FacetSets;

/// <summary>
/// A <see cref="FacetSetMatcher"/> which considers a set as a match only if all dimension values are equal
/// to the given one.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class ExactFacetSetMatcher : FacetSetMatcher
{
    private readonly long[] values;

    /// <summary>
    /// Constructs an instance to match the given facet set.
    /// </summary>
    public ExactFacetSetMatcher(string label, FacetSet facetSet) : base(label, facetSet.Dims)
    {
        this.values = facetSet.GetComparableValues();
    }

    public override bool Matches(long[] dimValues)
    {
        if (Asserts.Enabled && !(dimValues.Length == Dims))
            throw new InvalidOperationException("Encoded dimensions (dims=" + dimValues.Length + ") is incompatible with FacetSet dimensions (dims=" + Dims + ")");

        return Arrays.Equals(dimValues, values);
    }
}
