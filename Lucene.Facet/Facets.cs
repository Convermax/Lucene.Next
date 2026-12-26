namespace Lucene.Facet;

/// <summary>
/// Common base class for all facets implementations.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class Facets
{
    /// <summary>
    /// Default constructor.
    /// </summary>
    public Facets()
    {
    }

    /// <summary>
    /// Returns all child labels with non-zero counts under the specified path. Users should make no
    /// assumptions about ordering of the children. Returns null if the specified path doesn't exist or
    /// if this dimension was never seen.
    /// </summary>
    public abstract FacetResult GetAllChildren(string dim, params string[] path);

    /// <summary>
    /// Returns the topN child labels under the specified path. Returns null if the specified path
    /// doesn't exist or if this dimension was never seen.
    /// </summary>
    public abstract FacetResult GetTopChildren(int topN, string dim, params string[] path);

    /// <summary>
    /// Return the count or value for a specific path. Returns -1 if this path doesn't exist, else the
    /// count.
    /// </summary>
    public abstract Number GetSpecificValue(string dim, params string[] path);

    /// <summary>
    /// Returns topN labels for any dimension that had hits, sorted by the number of hits that
    /// dimension matched; this is used for "sparse" faceting, where many different dimensions were
    /// indexed, for example depending on the type of document.
    /// </summary>
    public abstract IList<FacetResult> GetAllDims(int topN);

    /// <summary>
    /// <para>
    /// Returns labels for topN dimensions and their topNChildren sorted by the number of
    /// hits/aggregated values that dimension matched. Results should be the same as calling getAllDims
    /// and then only using the first topNDims. Note that dims should be configured as requiring dim
    /// counts if using this functionality to ensure accurate counts are available (see: <see cref="FacetsConfig.SetRequireDimCount(string, bool)"/>).
    /// </para>
    /// <para>
    /// Sub-classes may want to override this implementation with a more efficient one if they are
    /// able.
    /// </para>
    /// </summary>
    public virtual IList<FacetResult> GetTopDims(int topNDims, int topNChildren)
    {
        IList<FacetResult> allResults = GetAllDims(topNChildren);
        return allResults.SubList(0, Math.Min(topNDims, allResults.Count));
    }

    /// <summary>
    /// This helper method checks if topN is valid for getTopChildren and getAllDims. Throws
    /// IllegalArgumentException if topN is invalid.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    protected static void ValidateTopN(int topN)
    {
        if (topN <= 0)
        {
            throw new ArgumentException("topN must be > 0 (got: " + topN + ")");
        }
    }
}
