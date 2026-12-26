using Lucene.Index;
using Lucene.Util;
using DimConfig = Lucene.Facet.FacetsConfig.DimConfig;
using DimTree = Lucene.Facet.SortedSet.SortedSetDocValuesReaderState.DimTree;
using OrdRange = Lucene.Facet.SortedSet.SortedSetDocValuesReaderState.OrdRange;

namespace Lucene.Facet.SortedSet;

/// <summary>
/// Base class for SSDV faceting implementations.
/// </summary>
public abstract class AbstractSortedSetDocValueFacetCounts : Facets
{
    internal readonly SortedSetDocValuesReaderState state;
    internal readonly FacetsConfig stateConfig;
    internal readonly SortedSetDocValues dv;
    internal readonly string field;

    internal AbstractSortedSetDocValueFacetCounts(SortedSetDocValuesReaderState state)
    {
        this.state = state;
        this.field = state.Field;
        this.stateConfig = state.FacetsConfig;
        this.dv = state.GetDocValues();
    }

    public override FacetResult GetTopChildren(int topN, string dim, params string[] path)
    {
        ValidateTopN(topN);
        if (HasCounts() == false)
        {
            return null;
        }

        TopChildrenForPath topChildrenForPath = GetTopChildrenForPath(topN, dim, path);
        return CreateFacetResult(topChildrenForPath, dim, path);
    }

    public override FacetResult GetAllChildren(string dim, params string[] path)
    {
        FacetsConfig.DimConfig dimConfig = stateConfig.GetDimConfig(dim);
        ChildIterationCursor iterationCursor = PrepareChildIteration(dim, dimConfig, path);
        if (iterationCursor == null)
        {
            return null;
        }

        if (HasCounts() == false)
        {
            return null;
        }

        // Compute the actual results:
        int pathCount = 0;
        IList<LabelAndValue> labelValues = new List<LabelAndValue>();
        while (iterationCursor.ChildIterator.HasNext())
        {
            int ord = iterationCursor.ChildIterator.Next();
            int count = GetCount(ord);
            if (count > 0)
            {
                pathCount += count;
                BytesRef term = dv.LookupOrd(ord);
                string[] parts = FacetsConfig.StringToPath(term.Utf8ToString());
                labelValues.Add(new LabelAndValue(parts[parts.Length - 1], count));
            }
        }

        pathCount = AdjustPathCountIfNecessary(dimConfig, iterationCursor.PathOrd, pathCount);

        return new FacetResult(dim, path, pathCount, labelValues.ToArray(), labelValues.Count);
    }

    public override Number GetSpecificValue(string dim, params string[] path)
    {
        if (stateConfig.GetDimConfig(dim).Hierarchical == false && path.Length != 1)
        {
            throw new ArgumentException(dim + " is not configured as hierarchical, path must be length=1");
        }

        int ord = (int)dv.LookupTerm(new BytesRef(FacetsConfig.PathToString(dim, path)));
        if (ord < 0)
        {
            return -1;
        }

        return HasCounts() == false ? 0 : GetCount(ord);
    }

    public override IList<FacetResult> GetAllDims(int topN)
    {
        ValidateTopN(topN);

        if (HasCounts() == false)
        {
            return Collections.EmptyList<FacetResult>();
        }

        IList<FacetResult> results = new List<FacetResult>();
        foreach (string dim in state.Dims)
        {
            TopChildrenForPath topChildrenForPath = GetTopChildrenForPath(topN, dim);
            FacetResult facetResult = CreateFacetResult(topChildrenForPath, dim);
            if (facetResult != null)
            {
                results.Add(facetResult);
            }
        }

        // Sort by highest count:
        results.Sort(Comparer<FacetResult>.Create((a, b) =>
        {
            if (a.Value.IntValue > b.Value.IntValue)
            {
                return -1;
            }
            else if (b.Value.IntValue > a.Value.IntValue)
            {
                return 1;
            }
            else
            {
                return string.CompareOrdinal(a.Dim, b.Dim);
            }
        }));
        return results;
    }

    public override IList<FacetResult> GetTopDims(int topNDims, int topNChildren)
    {
        ValidateTopN(topNDims);
        ValidateTopN(topNChildren);

        if (HasCounts() == false)
        {
            return Collections.EmptyList<FacetResult>();
        }

        // Creates priority queue to store top dimensions and sort by their aggregated values/hits and
        // string values.
        PriorityQueue<DimValue> pq = PriorityQueue<DimValue>.UsingComparator(topNDims, Comparer<DimValue>.Create((a, b) =>
        {
            int cmp = a.value.CompareTo(b.value);
            return cmp != 0 ? cmp : string.CompareOrdinal(b.dim, a.dim);
        }));

        // Keep track of intermediate results, if we compute them, so we can reuse them later:
        Dictionary<string, TopChildrenForPath> intermediateResults = null;

        foreach (string dim in state.Dims)
        {
            DimConfig dimConfig = stateConfig.GetDimConfig(dim);
            int dimCount;
            if (dimConfig.Hierarchical)
            {
                // For hierarchical dims, we directly index each level of the ancestry path (i.e., we
                // "rollup" at indexing time), meaning we can directly access accurate dim counts without
                // needing to rollup the descendant paths:
                int dimOrd = state.GetDimTree(dim).DimStartOrd;
                dimCount = GetCount(dimOrd);
            }
            else
            {
                OrdRange ordRange = state.GetOrdRange(dim);
                int dimOrd = ordRange.Start;
                if (dimConfig.MultiValued)
                {
                    if (dimConfig.RequireDimCount)
                    {
                        // If a dim is configured as multi-valued and requires dim count, we index dim counts
                        // directly, so we can access accurate counts  without needing to rollup children:
                        dimCount = GetCount(dimOrd);
                    }
                    else
                    {
                        // If a dim is configured as multi-valued but _not_ requiring dim count, we have no
                        // way to get accurate counts. We use -1 to indicate this:
                        dimCount = -1;
                    }
                }
                else
                {
                    // If a dim is single-valued, we must aggregate child counts to get accurate dim counts.
                    // We don't index the dim counts directly:
                    // TODO: If getTopDims becomes a common use-case, we could consider always indexing dim
                    // counts to optimize this path.
                    PrimitiveIterator.OfInt childIt = ordRange.GetEnumerator();
                    TopChildrenForPath topChildrenForPath = ComputeTopChildren(childIt, topNChildren, dimConfig, dimOrd);
                    if (intermediateResults == null)
                    {
                        intermediateResults = new Dictionary<string, TopChildrenForPath>();
                    }

                    intermediateResults.Put(dim, topChildrenForPath);
                    dimCount = topChildrenForPath.PathCount;
                }
            }

            if (dimCount != 0)
            {
                if (pq.Count < topNDims)
                {
                    pq.Add(new DimValue(dim, dimCount));
                }
                else
                {
                    if (dimCount > pq.Top.value || (dimCount == pq.Top.value && string.CompareOrdinal(dim, pq.Top.dim) < 0))
                    {
                        DimValue bottomDim = pq.Top;
                        bottomDim.dim = dim;
                        bottomDim.value = dimCount;
                        pq.UpdateTop();
                    }
                }
            }
        }

        int resultSize = pq.Count;
        FacetResult[] results = new FacetResult[resultSize];

        while (pq.Count > 0)
        {
            DimValue dimValue = pq.Pop();
            if (Asserts.Enabled && !(dimValue != null))
                throw new InvalidOperationException("dimValue!=null");
            TopChildrenForPath topChildrenForPath = null;
            if (intermediateResults != null)
            {
                topChildrenForPath = intermediateResults.GetValueOrDefault(dimValue.dim);
            }

            if (topChildrenForPath == null)
            {
                topChildrenForPath = GetTopChildrenForPath(topNChildren, dimValue.dim);
            }

            FacetResult facetResult = CreateFacetResult(topChildrenForPath, dimValue.dim);
            // should not be null since only dims with non-zero values were considered earlier
            if (Asserts.Enabled && !(facetResult != null))
                throw new InvalidOperationException("facetResult!=null");
            resultSize--;
            results[resultSize] = facetResult;
        }

        return Arrays.AsList(results);
    }

    /// <summary>
    /// Were any counts actually computed? (They may not be if there are no hits, etc.)
    /// </summary>
    internal abstract bool HasCounts();

    /// <summary>
    /// Retrieve the count for a specified ordinal.
    /// </summary>
    internal abstract int GetCount(int ord);

    /// <summary>
    /// Determine the path ord and resolve an iterator to its immediate children. The logic for this
    /// depends on whether-or-not the dimension is configured as hierarchical.
    /// </summary>
    private ChildIterationCursor PrepareChildIteration(string dim, DimConfig dimConfig, params string[] path)
    {
        int pathOrd;
        PrimitiveIterator.OfInt childIterator;
        if (dimConfig.Hierarchical)
        {
            DimTree dimTree = state.GetDimTree(dim);
            if (path.Length > 0)
            {
                pathOrd = (int)dv.LookupTerm(new BytesRef(FacetsConfig.PathToString(dim, path)));
            }
            else
            {
                // If there's no path, this is a little more efficient to just look up the dim:
                pathOrd = dimTree.DimStartOrd;
            }

            if (pathOrd < 0)
            {
                // path was never indexed
                return null;
            }

            childIterator = dimTree.GetEnumerator(pathOrd);
        }
        else
        {
            if (path.Length > 0)
            {
                throw new ArgumentException("Field is not configured as hierarchical, path should be 0 length");
            }

            OrdRange ordRange = state.GetOrdRange(dim);
            if (ordRange == null)
            {
                // means dimension was never indexed
                return null;
            }

            pathOrd = ordRange.Start;
            childIterator = ordRange.GetEnumerator();
            if (dimConfig.MultiValued && dimConfig.RequireDimCount)
            {
                // If the dim is multi-valued and requires dim counts, we know we've explicitly indexed
                // the dimension and we need to skip past it so the iterator is positioned on the first
                // child:
                childIterator.Next();
            }
        }

        return new ChildIterationCursor(pathOrd, childIterator);
    }

    /// <summary>
    /// Determine the top-n children for a specified dimension + path. Results are in an intermediate
    /// form.
    /// </summary>
    private TopChildrenForPath GetTopChildrenForPath(int topN, string dim, params string[] path)
    {
        FacetsConfig.DimConfig dimConfig = stateConfig.GetDimConfig(dim);
        ChildIterationCursor iterationCursor = PrepareChildIteration(dim, dimConfig, path);
        if (iterationCursor == null)
        {
            return null;
        }

        // Compute the actual results:
        return ComputeTopChildren(iterationCursor.ChildIterator, topN, dimConfig, iterationCursor.PathOrd);
    }

    /// <summary>
    /// Compute the top-n children for the given path and iterator of all immediate children of the
    /// path. This returns an intermediate result that does the minimal required work, avoiding the
    /// cost of looking up string labels, etc.
    /// </summary>
    private TopChildrenForPath ComputeTopChildren(PrimitiveIterator.OfInt childOrds, int topN, DimConfig dimConfig, int pathOrd)
    {
        TopOrdAndIntQueue q = null;
        int pathCount = 0;
        int childCount = 0;

        TopOrdAndIntQueue.OrdAndInt reuse = null;
        while (childOrds.HasNext())
        {
            int ord = childOrds.NextInt();
            int count = GetCount(ord);
            if (count > 0)
            {
                pathCount += count;
                childCount++;
                if (q == null)
                {
                    // Lazy init, so we don't create this for the
                    // sparse case unnecessarily
                    q = new TopOrdAndIntQueue(topN);
                }

                if (reuse == null)
                {
                    reuse = (TopOrdAndIntQueue.OrdAndInt)q.NewOrdAndValue();
                }

                reuse.Ord = ord;
                reuse.Value = count;
                reuse = (TopOrdAndIntQueue.OrdAndInt)q.InsertWithOverflow(reuse);
            }
        }

        pathCount = AdjustPathCountIfNecessary(dimConfig, pathOrd, pathCount);

        return new TopChildrenForPath(pathCount, childCount, q);
    }

    private int AdjustPathCountIfNecessary(DimConfig dimConfig, int pathOrd, int computedCount)
    {
        if (dimConfig.Hierarchical)
        {
            // hierarchical dims index all path counts directly:
            return GetCount(pathOrd);
        }
        else
        {
            if (dimConfig.MultiValued)
            {
                if (dimConfig.RequireDimCount)
                {
                    // multi-value dims configured to "require dim counts" also index path counts directly:
                    return GetCount(pathOrd);
                }
                else
                {
                    // we're unable to produce accurate counts for multi-value dims that are _not_ configured
                    // to "require dim counts":
                    return -1;
                }
            }
            else
            {
                // aggregated counts are correct for single-valued, non-hierarchical dims:
                return computedCount;
            }
        }
    }

    /// <summary>
    /// Create a FacetResult for the provided dim + path and intermediate results. Does the extra work
    /// of resolving ordinals -&gt; labels, etc. Will return null if there are no children.
    /// </summary>
    private FacetResult CreateFacetResult(TopChildrenForPath topChildrenForPath, string dim, params string[] path)
    {
        // If the intermediate result is null or there are no children, we return null:
        if (topChildrenForPath == null || topChildrenForPath.ChildCount == 0)
        {
            return null;
        }

        TopOrdAndIntQueue q = topChildrenForPath.Q;
        if (Asserts.Enabled && !(q != null))
            throw new InvalidOperationException("q!=null");

        LabelAndValue[] labelValues = new LabelAndValue[q.Count];
        for (int i = labelValues.Length - 1; i >= 0; i--)
        {
            TopOrdAndIntQueue.OrdAndInt ordAndValue = (TopOrdAndIntQueue.OrdAndInt)q.Pop();
            if (Asserts.Enabled && !(ordAndValue != null))
                throw new InvalidOperationException("ordAndValue!=null");
            BytesRef term = dv.LookupOrd(ordAndValue.Ord);
            string[] parts = FacetsConfig.StringToPath(term.Utf8ToString());
            labelValues[i] = new LabelAndValue(parts[parts.Length - 1], ordAndValue.Value);
        }

        return new FacetResult(dim, path, topChildrenForPath.PathCount, labelValues, topChildrenForPath.ChildCount);
    }

    /// <summary>
    /// Intermediate result to store top children for a given path before resolving labels, etc.
    /// </summary>
    internal record TopChildrenForPath(int PathCount, int ChildCount, TopOrdAndIntQueue Q)
    {
    }

    internal sealed class DimValue
    {
        internal string dim;
        internal int value;

        internal DimValue(string dim, int value)
        {
            this.dim = dim;
            this.value = value;
        }
    }

    internal record ChildIterationCursor(int PathOrd, PrimitiveIterator.OfInt ChildIterator)
    {
    }
}
