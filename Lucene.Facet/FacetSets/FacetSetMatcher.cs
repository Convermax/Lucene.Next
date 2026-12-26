namespace Lucene.Facet.FacetSets;

/// <summary>
/// Matches the encoded <see cref="FacetSet"/> that was indexed in <see cref="FacetSetsField"/>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class FacetSetMatcher
{
    /// <summary>
    /// The label to associate to this matcher's aggregated value.
    /// </summary>
    public readonly string Label;

    /// <summary>
    /// The number of dimensions that are matched by this matcher.
    /// </summary>
    public readonly int Dims;

    /// <summary>
    /// Constructs a new matcher.
    /// </summary>
    /// <param name="label">the label to associate to this matcher's aggregated value</param>
    /// <param name="dims">the number of dimensions that are matched by this matcher</param>
    protected FacetSetMatcher(string label, int dims)
    {
        if (label == null)
        {
            throw new ArgumentException("label cannot be null");
        }

        if (dims <= 0)
        {
            throw new ArgumentException("dims must be greater than 0: " + dims);
        }

        this.Label = label;
        this.Dims = dims;
    }

    /// <summary>
    /// Returns true if the facet set encoded in the given <c>long[]</c> is matched by this matcher.
    /// </summary>
    /// <param name="dimValues">the encoded dimension values of a single facet set in this field</param>
    public abstract bool Matches(long[] dimValues);
}
