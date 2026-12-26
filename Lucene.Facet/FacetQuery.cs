using Lucene.Index;
using Lucene.Search;

namespace Lucene.Facet;

/// <summary>
/// <para>
/// A term <see cref="Query"/> over a <see cref="FacetField"/>.
/// </para>
/// <para>
/// <b>NOTE:</b>This helper class is an alternative to <see cref="DrillDownQuery"/> especially in cases
/// where you don't intend to use <see cref="DrillSideways"/>
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class FacetQuery : TermQuery
{
    /// <summary>
    /// Creates a new <c>FacetQuery</c> filtering the query on the given dimension.
    /// </summary>
    public FacetQuery(FacetsConfig facetsConfig, string dimension, params string[] path) : base(ToTerm(facetsConfig.GetDimConfig(dimension), dimension, path))
    {
    }

    /// <summary>
    /// <para>
    /// Creates a new <c>FacetQuery</c> filtering the query on the given dimension.
    /// </para>
    /// <para>
    /// <b>NOTE:</b>Uses FacetsConfig.DEFAULT_DIM_CONFIG.
    /// </para>
    /// </summary>
    public FacetQuery(string dimension, params string[] path) : base(ToTerm(FacetsConfig.DefaultDimConfig, dimension, path))
    {
    }

    internal static Term ToTerm(FacetsConfig.DimConfig dimConfig, string dimension, params string[] path)
    {
        return new Term(dimConfig.IndexFieldName, FacetsConfig.PathToString(dimension, path));
    }
}
