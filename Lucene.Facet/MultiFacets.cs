namespace Lucene.Facet;

/// <summary>
/// Maps specified dims to provided Facets impls; else, uses the default Facets impl.
/// </summary>
public class MultiFacets : Facets
{
    private readonly Dictionary<string, Facets> dimToFacets;
    private readonly Facets defaultFacets;

    /// <summary>
    /// Create this, with no default <see cref="Facets"/>.
    /// </summary>
    public MultiFacets(Dictionary<string, Facets> dimToFacets) : this(dimToFacets, null)
    {
    }

    /// <summary>
    /// Create this, with the specified default <see cref="Facets"/> for fields not included in <c>dimToFacets</c>.
    /// </summary>
    public MultiFacets(Dictionary<string, Facets> dimToFacets, Facets defaultFacets)
    {
        this.dimToFacets = dimToFacets;
        this.defaultFacets = defaultFacets;
    }

    public override FacetResult GetAllChildren(string dim, params string[] path)
    {
        Facets facets = dimToFacets.GetValueOrDefault(dim);
        if (facets == null)
        {
            if (defaultFacets == null)
            {
                throw new ArgumentException("invalid dim \"" + dim + "\"");
            }

            facets = defaultFacets;
        }

        return facets.GetAllChildren(dim, path);
    }

    public override FacetResult GetTopChildren(int topN, string dim, params string[] path)
    {
        ValidateTopN(topN);
        Facets facets = dimToFacets.GetValueOrDefault(dim);
        if (facets == null)
        {
            if (defaultFacets == null)
            {
                throw new ArgumentException("invalid dim \"" + dim + "\"");
            }

            facets = defaultFacets;
        }

        return facets.GetTopChildren(topN, dim, path);
    }

    public override Number GetSpecificValue(string dim, params string[] path)
    {
        Facets facets = dimToFacets.GetValueOrDefault(dim);
        if (facets == null)
        {
            if (defaultFacets == null)
            {
                throw new ArgumentException("invalid dim \"" + dim + "\"");
            }

            facets = defaultFacets;
        }

        return facets.GetSpecificValue(dim, path);
    }

    public override IList<FacetResult> GetAllDims(int topN)
    {
        ValidateTopN(topN);
        IList<FacetResult> results = new List<FacetResult>();

        // First add the specific dim's facets:
        foreach (KeyValuePair<string, Facets> ent in dimToFacets.GetEntrySet())
        {
            results.Add(ent.Value.GetTopChildren(topN, ent.Key));
        }

        if (defaultFacets != null)
        {
            // Then add all default facets as long as we didn't
            // already add that dim:
            foreach (FacetResult result in defaultFacets.GetAllDims(topN))
            {
                if (dimToFacets.ContainsKey(result.Dim) == false)
                {
                    results.Add(result);
                }
            }
        }

        return results;
    }
}
