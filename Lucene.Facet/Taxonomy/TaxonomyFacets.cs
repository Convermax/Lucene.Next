using Lucene.Internal.Hppc;
using Lucene.Util;
using DimConfig = Lucene.Facet.FacetsConfig.DimConfig;

namespace Lucene.Facet.Taxonomy;

/// <summary>
/// Base class for all taxonomy-based facets impls.
/// </summary>
public abstract class TaxonomyFacets : Facets
{
    /// <summary>
    /// Intermediate result to store top children for a given path before resolving labels, etc.
    /// </summary>
    internal record TopChildrenForPath(Number PathValue, int ChildCount, TopOrdAndNumberQueue ChildQueue)
    {
    }

    private class DimValue
    {
        internal string dim;
        internal int dimOrd;
        internal Number value;

        internal DimValue(string dim, int dimOrd, Number value)
        {
            this.dim = dim;
            this.dimOrd = dimOrd;
            this.value = value;
        }
    }

    /// <summary>
    /// Index field name provided to the constructor.
    /// </summary>
    internal readonly string indexFieldName;

    /// <summary>
    /// <c>TaxonomyReader</c> provided to the constructor.
    /// </summary>
    internal readonly TaxonomyReader taxoReader;

    /// <summary>
    /// <c>FacetsConfig</c> provided to the constructor.
    /// </summary>
    internal readonly FacetsConfig config;

    /// <summary>
    /// <c>FacetsCollector</c> provided to the constructor.
    /// </summary>
    internal readonly FacetsCollector fc;

    /// <summary>
    /// Maps parent ordinal to its child, or -1 if the parent is childless.
    /// </summary>
    private ParallelTaxonomyArrays.IntArray children;

    /// <summary>
    /// Maps an ordinal to its sibling, or -1 if there is no sibling.
    /// </summary>
    private ParallelTaxonomyArrays.IntArray siblings;

    /// <summary>
    /// Maps an ordinal to its parent, or -1 if there is no parent (root node).
    /// </summary>
    internal readonly ParallelTaxonomyArrays.IntArray parents;

    /// <summary>
    /// Dense ordinal counts.
    /// </summary>
    internal int[] counts;

    /// <summary>
    /// Sparse ordinal counts.
    /// </summary>
    internal IntIntHashMap sparseCounts;

    /// <summary>
    /// Have value counters been initialized.
    /// </summary>
    internal bool initialized;

    protected IComparer<Number> valueComparator;

    /// <summary>
    /// Sole constructor.
    /// </summary>
    internal TaxonomyFacets(string indexFieldName, TaxonomyReader taxoReader, FacetsConfig config, FacetsCollector fc)
    {
        this.indexFieldName = indexFieldName;
        this.taxoReader = taxoReader;
        this.config = config;
        this.fc = fc;
        parents = taxoReader.ParallelTaxonomyArrays.Parents();
        valueComparator = Comparer<Number>.Create((x, y) => x.IntValue.CompareTo(y.IntValue));
    }

    /// <summary>
    /// Return true if a sparse hash table should be used for counting, instead of a dense int[].
    /// </summary>
    private bool UseHashTable(FacetsCollector fc, TaxonomyReader taxoReader)
    {
        if (taxoReader.Size < 1024)
        {
            // small number of unique values: use an array
            return false;
        }

        if (fc == null)
        {
            // counting all docs: use an array
            return false;
        }

        int maxDoc = 0;
        int sumTotalHits = 0;
        foreach (FacetsCollector.MatchingDocs docs in fc.GetMatchingDocs())
        {
            sumTotalHits += docs.TotalHits;
            maxDoc += docs.Context.Reader.MaxDoc;
        }

        // if our result set is < 10% of the index, we collect sparsely (use hash map):
        return sumTotalHits < maxDoc / 10;
    }

    protected virtual void InitializeValueCounters()
    {
        if (initialized)
        {
            return;
        }

        initialized = true;
        if (Asserts.Enabled && !(sparseCounts == null && counts == null))
            throw new InvalidOperationException("sparseCounts==null&&counts==null");
        if (UseHashTable(fc, taxoReader))
        {
            sparseCounts = new IntIntHashMap();
        }
        else
        {
            counts = new int[taxoReader.Size];
        }
    }

    /// <summary>
    /// Set the count for this ordinal to <c>newValue</c>.
    /// </summary>
    protected virtual void SetCount(int ordinal, int newValue)
    {
        if (sparseCounts != null)
        {
            sparseCounts.Put(ordinal, newValue);
        }
        else
        {
            counts[ordinal] = newValue;
        }
    }

    /// <summary>
    /// Get the count for this ordinal.
    /// </summary>
    protected virtual int GetCount(int ordinal)
    {
        if (sparseCounts != null)
        {
            return sparseCounts.Get(ordinal);
        }
        else
        {
            return counts[ordinal];
        }
    }

    /// <summary>
    /// Get the aggregation value for this ordinal.
    /// </summary>
    protected virtual Number GetAggregationValue(int ordinal)
    {
        // By default, this is just the count.
        return GetCount(ordinal);
    }

    /// <summary>
    /// Apply an aggregation to the two values and return the result.
    /// </summary>
    protected virtual Number Aggregate(Number existingVal, Number newVal)
    {
        // By default, we are computing counts, so the values are interpreted as integers and summed.
        return (int)existingVal + (int)newVal;
    }

    /// <summary>
    /// Were any values actually aggregated during counting?
    /// </summary>
    internal virtual bool HasValues()
    {
        return initialized;
    }

    /// <summary>
    /// Returns int[] mapping each ordinal to its first child; this is a large array and is computed
    /// (and then saved) the first time this method is invoked.
    /// </summary>
    internal virtual ParallelTaxonomyArrays.IntArray Children
    {
        get
        {
            if (children == null)
            {
                children = taxoReader.ParallelTaxonomyArrays.Children();
            }

            return children;
        }
    }

    /// <summary>
    /// Returns int[] mapping each ordinal to its next sibling; this is a large array and is computed
    /// (and then saved) the first time this method is invoked.
    /// </summary>
    internal virtual ParallelTaxonomyArrays.IntArray Siblings
    {
        get
        {
            if (siblings == null)
            {
                siblings = taxoReader.ParallelTaxonomyArrays.Siblings();
            }

            return siblings;
        }
    }

    /// <summary>
    /// Returns true if the (costly, and lazily initialized) children int[] was initialized.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual bool ChildrenLoaded()
    {
        return children != null;
    }

    /// <summary>
    /// Returns true if the (costly, and lazily initialized) sibling int[] was initialized.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual bool SiblingsLoaded()
    {
        return siblings != null;
    }

    /// <summary>
    /// Verifies and returns <see cref="DimConfig"/> for the given dimension name.
    /// </summary>
    /// <returns><see cref="DimConfig"/> for the given dim, or <see cref="FacetsConfig.DefaultDimConfig"/> if it
    ///     was never manually configured.</returns>
    /// <exception cref="ArgumentException">if the provided dimension was manually configured, but its
    ///     <see cref="DimConfig.IndexFieldName"/> does not match <see cref="indexFieldName"/>.</exception>
    internal virtual DimConfig VerifyDim(string dim)
    {
        FacetsConfig.DimConfig dimConfig = config.GetDimConfig(dim);
        if (config.IsDimConfigured(dim) == true && dimConfig.IndexFieldName.Equals(indexFieldName) == false)
        {
            throw new ArgumentException(string.Format(Locale.Root, "dimension \"{0}\" cannot be found in field \"{1}\", since it was configured " + "to be indexed into field \"{2}\"", dim, indexFieldName, dimConfig.IndexFieldName));
        }

        return dimConfig;
    }

    /// <summary>
    /// Roll-up the aggregation values from <c>childOrdinal</c> to <c>ordinal</c>. Overrides should
    /// probably call this to update the counts. Overriding allows us to work with primitive types for
    /// the aggregation values, keeping aggregation efficient.
    /// </summary>
    protected virtual void UpdateValueFromRollup(int ordinal, int childOrdinal)
    {
        SetCount(ordinal, GetCount(ordinal) + Rollup(childOrdinal));
    }

    /// <summary>
    /// Return a <see cref="TopOrdAndNumberQueue"/> of the appropriate type, i.e. a <see cref="TopOrdAndIntQueue"/>
    /// or a <see cref="Lucene.Facet.TopOrdAndFloatQueue"/>.
    /// </summary>
    protected virtual TopOrdAndNumberQueue MakeTopOrdAndNumberQueue(int topN)
    {
        return new TopOrdAndIntQueue(Math.Min(taxoReader.Size, topN));
    }

    // TODO: We don't need this if we're okay with having an integer -1 in the results even for float
    // aggregations.
    /// <summary>
    /// Return the value for a missing aggregation, i.e. <c>-1</c> or <c>-1f</c>.
    /// </summary>
    protected virtual Number MissingAggregationValue()
    {
        return -1;
    }

    /// <summary>
    /// Rolls up any single-valued hierarchical dimensions.
    /// </summary>
    internal virtual void Rollup()
    {
        if (initialized == false)
        {
            return;
        }

        // Rollup any necessary dims:
        ParallelTaxonomyArrays.IntArray children = null;
        foreach (KeyValuePair<string, FacetsConfig.DimConfig> ent in config.DimConfigs.GetEntrySet())
        {
            string dim = ent.Key;
            FacetsConfig.DimConfig ft = ent.Value;
            if (ft.Hierarchical && ft.MultiValued == false)
            {
                int dimRootOrd = taxoReader.GetOrdinal(new FacetLabel(dim));
                // It can be -1 if this field was declared in the
                // config but never indexed:
                if (dimRootOrd > 0)
                {
                    if (children == null)
                    {
                        // lazy init
                        children = Children;
                    }

                    UpdateValueFromRollup(dimRootOrd, children.Get(dimRootOrd));
                }
            }
        }
    }

    private int Rollup(int ord)
    {
        ParallelTaxonomyArrays.IntArray children = Children;
        ParallelTaxonomyArrays.IntArray siblings = Siblings;
        int aggregatedValue = 0;
        while (ord != TaxonomyReader.InvalidOrdinal)
        {
            int currentValue = GetCount(ord);
            int newValue = currentValue + Rollup(children.Get(ord));
            SetCount(ord, newValue);
            aggregatedValue += GetCount(ord);
            ord = siblings.Get(ord);
        }

        return aggregatedValue;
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

        TopOrdAndNumberQueue q = topChildrenForPath.ChildQueue;
        if (Asserts.Enabled && !(q != null))
            throw new InvalidOperationException("q!=null");

        LabelAndValue[] labelValues = new LabelAndValue[q.Count];
        int[] ordinals = new int[labelValues.Length];
        int[] counts = new int[labelValues.Length];
        Number[] values = new Number[labelValues.Length];

        for (int i = labelValues.Length - 1; i >= 0; i--)
        {
            TopOrdAndNumberQueue.OrdAndValue ordAndValue = q.Pop();
            if (Asserts.Enabled && !(ordAndValue != null))
                throw new InvalidOperationException("ordAndValue!=null");
            ordinals[i] = ordAndValue.Ord;
            values[i] = ordAndValue.GetValue();
            counts[i] = GetCount(ordinals[i]);
        }

        FacetLabel[] bulkPath = taxoReader.GetBulkPath(ordinals);
        // The path component we're interested in is the one immediately after the provided path. We
        // add 1 here to also account for the dim:
        int childComponentIdx = path.Length + 1;
        for (int i = 0; i < labelValues.Length; i++)
        {
            labelValues[i] = new LabelAndValue(bulkPath[i].Components[childComponentIdx], values[i], counts[i]);
        }

        return new FacetResult(dim, path, topChildrenForPath.PathValue, labelValues, topChildrenForPath.ChildCount);
    }

    public override FacetResult GetAllChildren(string dim, params string[] path)
    {
        DimConfig dimConfig = VerifyDim(dim);
        FacetLabel cp = new FacetLabel(dim, path);
        int dimOrd = taxoReader.GetOrdinal(cp);
        if (dimOrd == -1)
        {
            return null;
        }

        if (initialized == false)
        {
            return null;
        }

        Number aggregatedValue = 0;
        int aggregatedCount = 0;

        IntArrayList ordinals = new IntArrayList();
        IList<Number> ordValues = new List<Number>();

        if (sparseCounts != null)
        {
            foreach (IntIntHashMap.IntIntCursor ordAndCount in sparseCounts)
            {
                int ord = ordAndCount.key;
                int count = ordAndCount.value;
                Number value = GetAggregationValue(ord);
                if (parents.Get(ord) == dimOrd && count > 0)
                {
                    aggregatedCount += count;
                    aggregatedValue = Aggregate(aggregatedValue, value);
                    ordinals.Add(ord);
                    ordValues.Add(value);
                }
            }
        }
        else
        {
            ParallelTaxonomyArrays.IntArray children = Children;
            ParallelTaxonomyArrays.IntArray siblings = Siblings;
            int ord = children.Get(dimOrd);
            while (ord != TaxonomyReader.InvalidOrdinal)
            {
                int count = counts[ord];
                Number value = GetAggregationValue(ord);
                if (count > 0)
                {
                    aggregatedCount += count;
                    aggregatedValue = Aggregate(aggregatedValue, value);
                    ordinals.Add(ord);
                    ordValues.Add(value);
                }

                ord = siblings.Get(ord);
            }
        }

        if (aggregatedCount == 0)
        {
            return null;
        }

        if (dimConfig.MultiValued)
        {
            if (dimConfig.RequireDimCount)
            {
                aggregatedValue = GetAggregationValue(dimOrd);
            }
            else
            {
                // Our aggregated value is not correct, in general:
                aggregatedValue = MissingAggregationValue();
            }
        }
        else
        {
            // Our aggregateddim value is accurate, so we keep it
        }

        // TODO: It would be nice if TaxonomyReader let us pass in a buffer + size so we didn't have to
        // do an array copy here:
        FacetLabel[] bulkPath = taxoReader.GetBulkPath(ordinals.ToArray());

        LabelAndValue[] labelValues = new LabelAndValue[ordValues.Count];
        for (int i = 0; i < ordValues.Count; i++)
        {
            labelValues[i] = new LabelAndValue(bulkPath[i].Components[cp.Length], ordValues[i], GetCount(ordinals.Get(i)));
        }

        return new FacetResult(dim, path, aggregatedValue, labelValues, ordinals.Count);
    }

    protected virtual void SetIncomingValue(TopOrdAndNumberQueue.OrdAndValue incomingOrdAndValue, int ord)
    {
        ((TopOrdAndIntQueue.OrdAndInt)incomingOrdAndValue).Value = GetCount(ord);
    }

    protected virtual TopOrdAndNumberQueue.OrdAndValue InsertIntoQueue(TopOrdAndNumberQueue q, TopOrdAndNumberQueue.OrdAndValue incomingOrdAndValue, int ord)
    {
        if (incomingOrdAndValue == null)
        {
            incomingOrdAndValue = q.NewOrdAndValue();
        }

        incomingOrdAndValue.Ord = ord;
        SetIncomingValue(incomingOrdAndValue, ord);

        incomingOrdAndValue = q.InsertWithOverflow(incomingOrdAndValue);
        return incomingOrdAndValue;
    }

    protected internal abstract class AggregatedValue
    {
        /// <summary>
        /// Aggregate the value corresponding to the given ordinal into this value.
        /// </summary>
        public abstract void Aggregate(int ord);

        /// <summary>
        /// Retrieve the encapsulated value.
        /// </summary>
        public abstract Number Get();
    }

    private class AggregatedCount : AggregatedValue
    {
        private readonly TaxonomyFacets pclass;
        private int count;

        internal AggregatedCount(TaxonomyFacets pclass, int count)
        {
            this.pclass = pclass;
            this.count = count;
        }

        public override void Aggregate(int ord)
        {
            count += pclass.GetCount(ord);
        }

        public override Number Get()
        {
            return count;
        }
    }

    protected virtual AggregatedValue NewAggregatedValue()
    {
        return new AggregatedCount(this, 0);
    }

    /// <summary>
    /// Determine the top-n children for a specified dimension + path. Results are in an intermediate
    /// form.
    /// </summary>
    internal virtual TopChildrenForPath GetTopChildrenForPath(DimConfig dimConfig, int pathOrd, int topN)
    {
        TopOrdAndNumberQueue q = MakeTopOrdAndNumberQueue(topN);

        AggregatedValue aggregatedValue = NewAggregatedValue();
        int childCount = 0;

        TopOrdAndNumberQueue.OrdAndValue incomingOrdAndValue = null;

        // TODO: would be faster if we had a "get the following children" API?  then we
        // can make a single pass over the hashmap
        if (sparseCounts != null)
        {
            foreach (IntIntHashMap.IntIntCursor c in sparseCounts)
            {
                int ord = c.key;
                int count = c.value;
                if (parents.Get(ord) == pathOrd && count > 0)
                {
                    aggregatedValue.Aggregate(ord);
                    childCount++;

                    incomingOrdAndValue = InsertIntoQueue(q, incomingOrdAndValue, ord);
                }
            }
        }
        else
        {
            ParallelTaxonomyArrays.IntArray children = Children;
            ParallelTaxonomyArrays.IntArray siblings = Siblings;
            int ord = children.Get(pathOrd);
            while (ord != TaxonomyReader.InvalidOrdinal)
            {
                int count = counts[ord];
                if (count > 0)
                {
                    aggregatedValue.Aggregate(ord);
                    childCount++;

                    incomingOrdAndValue = InsertIntoQueue(q, incomingOrdAndValue, ord);
                }

                ord = siblings.Get(ord);
            }
        }

        Number aggregatedValueNumber = aggregatedValue.Get();
        if (dimConfig.MultiValued)
        {
            if (dimConfig.RequireDimCount)
            {
                aggregatedValueNumber = GetAggregationValue(pathOrd);
            }
            else
            {
                // Our aggregated value is not correct, in general:
                aggregatedValueNumber = MissingAggregationValue();
            }
        }

        return new TopChildrenForPath(aggregatedValueNumber, childCount, q);
    }

    public override FacetResult GetTopChildren(int topN, string dim, params string[] path)
    {
        ValidateTopN(topN);
        DimConfig dimConfig = VerifyDim(dim);
        FacetLabel cp = new FacetLabel(dim, path);
        int dimOrd = taxoReader.GetOrdinal(cp);
        if (dimOrd == -1)
        {
            return null;
        }

        if (initialized == false)
        {
            return null;
        }

        TopChildrenForPath topChildrenForPath = GetTopChildrenForPath(dimConfig, dimOrd, topN);
        return CreateFacetResult(topChildrenForPath, dim, path);
    }

    public override Number GetSpecificValue(string dim, params string[] path)
    {
        DimConfig dimConfig = VerifyDim(dim);
        if (path.Length == 0)
        {
            if (dimConfig.Hierarchical && dimConfig.MultiValued == false)
            {
                // ok: rolled up at search time
            }
            else if (dimConfig.RequireDimCount && dimConfig.MultiValued)
            {
                // ok: we indexed all ords at index time
            }
            else
            {
                throw new ArgumentException("cannot return dimension-level value alone; use getTopChildren instead");
            }
        }

        int ord = taxoReader.GetOrdinal(new FacetLabel(dim, path));
        if (ord < 0)
        {
            return -1;
        }

        return initialized ? GetAggregationValue(ord) : 0;
    }

    public override IList<FacetResult> GetAllDims(int topN)
    {
        ValidateTopN(topN);

        if (HasValues() == false)
        {
            return Collections.EmptyList<FacetResult>();
        }

        ParallelTaxonomyArrays.IntArray children = Children;
        ParallelTaxonomyArrays.IntArray siblings = Siblings;
        int ord = children.Get(TaxonomyReader.RootOrdinal);
        IList<FacetResult> results = new List<FacetResult>();
        while (ord != TaxonomyReader.InvalidOrdinal)
        {
            string dim = taxoReader.GetPath(ord).Components[0];
            FacetsConfig.DimConfig dimConfig = config.GetDimConfig(dim);
            if (dimConfig.IndexFieldName.Equals(indexFieldName))
            {
                FacetResult result = GetTopChildren(topN, dim);
                if (result != null)
                {
                    results.Add(result);
                }
            }

            ord = siblings.Get(ord);
        }

        // Sort by highest value, tie break by dim:
        results.Sort(Comparer<FacetResult>.Create((a, b) =>
        {
            if (a.Value.DoubleValue > b.Value.DoubleValue)
            {
                return -1;
            }
            else if (b.Value.DoubleValue > a.Value.DoubleValue)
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
        if (topNDims <= 0 || topNChildren <= 0)
        {
            throw new ArgumentException("topN must be > 0");
        }

        if (initialized == false)
        {
            return Collections.EmptyList<FacetResult>();
        }

        // get children and siblings ordinal array from TaxonomyFacets
        ParallelTaxonomyArrays.IntArray children = Children;
        ParallelTaxonomyArrays.IntArray siblings = Siblings;

        // Create priority queue to store top dimensions and sort by their aggregated values/hits and
        // string values.
        PriorityQueue<DimValue> pq = PriorityQueue<DimValue>.UsingComparator(topNDims, Comparer<DimValue>.Create((a, b) =>
        {
            int cmp = valueComparator.Compare(a.value, b.value);
            return cmp != 0 ? cmp : string.CompareOrdinal(b.dim, a.dim);
        }));

        // Keep track of intermediate results, if we compute them, so we can reuse them later:
        Dictionary<string, TopChildrenForPath> intermediateResults = null;

        // iterate over children and siblings ordinals for all dims
        int ord = children.Get(TaxonomyReader.RootOrdinal);
        while (ord != TaxonomyReader.InvalidOrdinal)
        {
            string dim = taxoReader.GetPath(ord).Components[0];
            FacetsConfig.DimConfig dimConfig = config.GetDimConfig(dim);
            if (dimConfig.IndexFieldName.Equals(indexFieldName))
            {
                FacetLabel cp = new FacetLabel(dim);
                int dimOrd = taxoReader.GetOrdinal(cp);
                if (dimOrd != -1)
                {
                    Number dimValue;
                    if (dimConfig.MultiValued)
                    {
                        if (dimConfig.RequireDimCount)
                        {
                            // If the dim is configured as multi-valued and requires dim counts, we can access
                            // an accurate count for the dim computed at indexing time:
                            dimValue = GetAggregationValue(dimOrd);
                        }
                        else
                        {
                            // If the dim is configured as multi-valued but not requiring dim counts, we cannot
                            // compute an accurate dim count, and use -1 as a place-holder:
                            dimValue = -1;
                        }
                    }
                    else
                    {
                        // Single-valued dims require aggregating descendant paths to get accurate dim counts
                        // since we don't directly access ancestry paths:
                        // TODO: We could consider indexing dim counts directly if getTopDims is a common
                        // use-case.
                        TopChildrenForPath topChildrenForPath = GetTopChildrenForPath(dimConfig, dimOrd, topNChildren);
                        if (intermediateResults == null)
                        {
                            intermediateResults = new Dictionary<string, TopChildrenForPath>();
                        }

                        intermediateResults.Put(dim, topChildrenForPath);
                        dimValue = topChildrenForPath.PathValue;
                    }

                    if (valueComparator.Compare(dimValue, 0) != 0)
                    {
                        if (pq.Count < topNDims)
                        {
                            pq.Add(new DimValue(dim, dimOrd, dimValue));
                        }
                        else
                        {
                            if (valueComparator.Compare(dimValue, pq.Top.value) > 0 || (valueComparator.Compare(dimValue, pq.Top.value) == 0 && string.CompareOrdinal(dim, pq.Top.dim) < 0))
                            {
                                DimValue bottomDim = pq.Top;
                                bottomDim.dim = dim;
                                bottomDim.value = dimValue;
                                pq.UpdateTop();
                            }
                        }
                    }
                }
            }

            ord = siblings.Get(ord);
        }

        FacetResult[] results = new FacetResult[pq.Count];

        while (pq.Count > 0)
        {
            DimValue dimValue = pq.Pop();
            if (Asserts.Enabled && !(dimValue != null))
                throw new InvalidOperationException("dimValue!=null");
            string dim = dimValue.dim;
            TopChildrenForPath topChildrenForPath = null;
            if (intermediateResults != null)
            {
                topChildrenForPath = intermediateResults.GetValueOrDefault(dim);
            }

            if (topChildrenForPath == null)
            {
                FacetsConfig.DimConfig dimConfig = config.GetDimConfig(dim);
                topChildrenForPath = GetTopChildrenForPath(dimConfig, dimValue.dimOrd, topNChildren);
            }

            FacetResult facetResult = CreateFacetResult(topChildrenForPath, dim);
            if (Asserts.Enabled && !(facetResult != null))
                throw new InvalidOperationException("facetResult!=null");
            results[pq.Count] = facetResult;
        }

        return Arrays.AsList(results);
    }
}
