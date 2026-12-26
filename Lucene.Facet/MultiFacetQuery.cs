using Lucene.Search;
using Lucene.Util;

namespace Lucene.Facet;

/// <summary>
/// <para>
/// A multi-terms <see cref="Query"/> over a <see cref="FacetField"/>.
/// </para>
/// <para>
/// <b>NOTE:</b>This helper class is an alternative to <see cref="DrillDownQuery"/> especially in cases
/// where you don't intend to use <see cref="DrillSideways"/>
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="Lucene.Search.TermInSetQuery"/>
public class MultiFacetQuery : TermInSetQuery
{
    /// <summary>
    /// Creates a new <c>MultiFacetQuery</c> filtering the query on the given dimension.
    /// </summary>
    public MultiFacetQuery(FacetsConfig facetsConfig, string dimension, params string[][] paths) : base(facetsConfig.GetDimConfig(dimension).IndexFieldName, ToTerms(dimension, paths))
    {
    }

    /// <summary>
    /// <para>
    /// Creates a new <c>MultiFacetQuery</c> filtering the query on the given dimension.
    /// </para>
    /// <para>
    /// <b>NOTE:</b>Uses FacetsConfig.DEFAULT_DIM_CONFIG.
    /// </para>
    /// </summary>
    public MultiFacetQuery(string dimension, params string[][] paths) : base(FacetsConfig.DefaultDimConfig.IndexFieldName, ToTerms(dimension, paths))
    {
    }

    internal static ICollection<BytesRef> ToTerms(string dimension, params string[][] paths)
    {
        ICollection<BytesRef> terms = new List<BytesRef>(paths.Length);
        foreach (string[] path in paths)
        {
            terms.Add(new BytesRef(FacetsConfig.PathToString(dimension, path)));
        }

        return terms;
    }
}
