using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Search;

namespace Lucene.Facet;

/// <summary>
/// <para>
/// A <see cref="Query"/> for drill-down over facet categories. You should call <see cref="Add(string, string[])"/> for every group of categories you want to drill-down over.
/// </para>
/// <para>
/// <b>NOTE:</b> if you choose to create your own <see cref="Query"/> by calling <see cref="Term"/>, it is
/// recommended to wrap it in a <see cref="BoostQuery"/> with a boost of <c>0.0f</c>, so that it does not
/// affect the scores of the documents.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class DrillDownQuery : Query
{
    /// <summary>
    /// Creates a drill-down term.
    /// </summary>
    public static Term Term(string field, string dim, params string[] path)
    {
        return new Term(field, FacetsConfig.PathToString(dim, path));
    }

    private readonly FacetsConfig config;
    private readonly Query baseQuery;
    private readonly IList<BooleanQuery.Builder> dimQueries = new List<BooleanQuery.Builder>();
    private readonly Dictionary<string, int> drillDownDims = new LinkedHashMap<string, int>();
    private readonly IList<Query> builtDimQueries = new List<Query>();
    private readonly IntHashSet dirtyDimQueryIndex = new IntHashSet();

    /// <summary>
    /// Used by clone() and DrillSideways
    /// </summary>
    internal DrillDownQuery(FacetsConfig config, Query baseQuery, IList<BooleanQuery.Builder> dimQueries, Dictionary<string, int> drillDownDims)
    {
        this.baseQuery = baseQuery;
        this.dimQueries.AddAll(dimQueries);
        this.drillDownDims.PutAll(drillDownDims);
        this.config = config;
        for (int i = 0; i < this.dimQueries.Count; i++)
        {
            this.builtDimQueries.Add(null);
            this.dirtyDimQueryIndex.Add(i);
        }
    }

    /// <summary>
    /// Used by DrillSideways
    /// </summary>
    internal DrillDownQuery(FacetsConfig config, Query filter, DrillDownQuery other)
    {
        this.baseQuery = new BooleanQuery.Builder().Add(other.baseQuery == null ? MatchAllDocsQuery.Instance : other.baseQuery, Occur.Must).Add(filter, Occur.Filter).Build();
        this.dimQueries.AddAll(other.dimQueries);
        this.drillDownDims.PutAll(other.drillDownDims);
        this.config = config;
        for (int i = 0; i < this.dimQueries.Count; i++)
        {
            this.builtDimQueries.Add(null);
            this.dirtyDimQueryIndex.Add(i);
        }
    }

    /// <summary>
    /// Creates a new <c>DrillDownQuery</c> without a base query, to perform a pure browsing query
    /// (equivalent to using <see cref="MatchAllDocsQuery"/> as base).
    /// </summary>
    public DrillDownQuery(FacetsConfig config) : this(config, null)
    {
    }

    /// <summary>
    /// Creates a new <c>DrillDownQuery</c> over the given base query. Can be <c>null</c>, in which
    /// case the result <see cref="Query"/> from <see cref="Query.Rewrite(IndexSearcher)"/> will be a pure browsing
    /// query, filtering on the added categories only.
    /// </summary>
    public DrillDownQuery(FacetsConfig config, Query baseQuery)
    {
        this.baseQuery = baseQuery;
        this.config = config;
    }

    /// <summary>
    /// Adds one dimension of drill downs; if you pass the same dimension more than once it is OR'd
    /// with the previous constraints on that dimension, and all dimensions are AND'd against each
    /// other and the base query.
    /// </summary>
    public void Add(string dim, params string[] path)
    {
        string indexedField = config.GetDimConfig(dim).IndexFieldName;
        Add(dim, new TermQuery(Term(indexedField, dim, path)));
    }

    /// <summary>
    /// Expert: add a custom drill-down subQuery. Use this when you have a separate way to drill-down
    /// on the dimension than the indexed facet ordinals.
    /// </summary>
    public void Add(string dim, Query subQuery)
    {
        if (Asserts.Enabled && !(dimQueries.Count == builtDimQueries.Count))
            throw new InvalidOperationException("dimQueries.Count==builtDimQueries.Count");
        if (Asserts.Enabled && !(drillDownDims.Count == dimQueries.Count))
            throw new InvalidOperationException("drillDownDims.Count==dimQueries.Count");
        if (drillDownDims.ContainsKey(dim) == false)
        {
            drillDownDims.Put(dim, drillDownDims.Count);
            BooleanQuery.Builder builder = new BooleanQuery.Builder();
            dimQueries.Add(builder);
            builtDimQueries.Add(null);
        }

        int index = drillDownDims[dim];
        dimQueries[index].Add(subQuery, Occur.Should);
        dirtyDimQueryIndex.Add(index);
    }

    public DrillDownQuery Clone()
    {
        return new DrillDownQuery(config, baseQuery, dimQueries, drillDownDims);
    }

    public override int GetHashCode()
    {
        int dimHash = 1;
        foreach (BooleanQuery.Builder dimQuery in dimQueries)
        {
            dimHash = 31 * dimHash + Objects.GetHashCode(dimQuery);
        }

        return ClassHash + Objects.Hash(baseQuery, dimHash);
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && EqualsTo((DrillDownQuery)other);
    }

    private bool EqualsTo(DrillDownQuery other)
    {
        return Objects.Equals(baseQuery, other.baseQuery) && dimQueries.SequenceEqual(other.dimQueries);
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        BooleanQuery rewritten = GetBooleanQuery();
        if (rewritten.Clauses.IsEmpty())
        {
            return MatchAllDocsQuery.Instance;
        }

        return rewritten;
    }

    public override string ToString(string field)
    {
        return GetBooleanQuery().ToString(field);
    }

    public override void Visit(QueryVisitor visitor)
    {
        visitor.VisitLeaf(this);
    }

    private BooleanQuery GetBooleanQuery()
    {
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        if (baseQuery != null)
        {
            bq.Add(baseQuery, Occur.Must);
        }

        foreach (Query query in DrillDownQueries)
        {
            bq.Add(query, Occur.Filter);
        }

        return bq.Build();
    }

    /// <summary>
    /// Returns the internal baseQuery of the DrillDownQuery
    /// </summary>
    /// <returns>The baseQuery used on initialization of DrillDownQuery</returns>
    public Query BaseQuery => baseQuery;

    /// <summary>
    /// Returns the dimension queries added either via <see cref="Add(string, Query)"/> or <see cref="Add(string, string[])"/>
    /// </summary>
    /// <returns>The array of dimQueries</returns>
    public Query[] DrillDownQueries
    {
        get
        {
            foreach (IntCursor dirtyDimIndex in dirtyDimQueryIndex)
            {
                builtDimQueries[dirtyDimIndex.value] = this.dimQueries[dirtyDimIndex.value].Build();
            }

            dirtyDimQueryIndex.Clear();
            return builtDimQueries.ToArray();
        }
    }

    internal Dictionary<string, int> Dims => drillDownDims;
}
