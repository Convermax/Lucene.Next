using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Facet;

/// <summary>
/// <para>
/// Compute facet counts from a previously indexed <see cref="SortedSetDocValues"/> or <see cref="Lucene.Index.SortedDocValues"/> field. This approach will execute facet counting against
/// the string values found in the specified field, with no assumptions on their format. Unlike
/// <see cref="Lucene.Facet.SortedSet.SortedSetDocValuesFacetCounts"/>, no assumption is made
/// about a "dimension" path component being indexed. Because of this, the field itself is
/// effectively treated as the "dimension", and counts for all unique string values are produced.
/// This approach is meant to complement <see cref="LongValueFacetCounts"/> in that they both provide facet
/// counting on a doc value field with no assumptions of content.
/// </para>
/// <para>
/// This implementation is useful if you want to dynamically count against any string doc value
/// field without relying on <see cref="FacetField"/> and <see cref="FacetsConfig"/>. The disadvantage is that a
/// separate field is required for each "dimension". If you want to pack multiple dimensions into the
/// same doc values field, you probably want one of <see cref="Lucene.Facet.Taxonomy.FastTaxonomyFacetCounts"/> or <see cref="Lucene.Facet.SortedSet.SortedSetDocValuesFacetCounts"/>.
/// </para>
/// <para>
/// Note that there is an added cost on every <see cref="IndexReader"/> open to create a new <see cref="StringDocValuesReaderState"/>. Also note that this class should be instantiated and used from a
/// single thread, because it holds a thread-private instance of <see cref="SortedSetDocValues"/>.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
// TODO: Add a concurrent version much like ConcurrentSortedSetDocValuesFacetCounts?
public class StringValueFacetCounts : Facets
{
    private readonly IndexReader reader;
    private readonly string field;
    private readonly OrdinalMap ordinalMap;
    private readonly SortedSetDocValues docValues;

    private int[] denseCounts;
    private readonly IntIntHashMap sparseCounts;
    private bool initialized;

    private readonly int cardinality;
    private int totalDocCount;

    /// <summary>
    /// Returns all facet counts for the field, same result as searching on <see cref="MatchAllDocsQuery"/>
    /// but faster.
    /// </summary>
    public StringValueFacetCounts(StringDocValuesReaderState state) : this(state, null)
    {
    }

    /// <summary>
    /// Counts facets across the provided hits.
    /// </summary>
    public StringValueFacetCounts(StringDocValuesReaderState state, FacetsCollector facetsCollector)
    {
        reader = state.reader;
        field = state.field;
        ordinalMap = state.ordinalMap;
        docValues = GetDocValues();

        long valueCount = docValues.ValueCount;
        if (valueCount > int.MaxValue)
        {
            throw new ArgumentException("can only handle valueCount < Integer.MAX_VALUE; got " + valueCount);
        }

        cardinality = (int)valueCount;

        if (facetsCollector != null)
        {
            if (cardinality < 1024)
            { // count densely for low cardinality
                sparseCounts = null;
                denseCounts = null;
                initialized = false;
                Count(facetsCollector);
            }
            else
            {
                int totalHits = 0;
                int totalDocs = 0;
                foreach (FacetsCollector.MatchingDocs matchingDocs in facetsCollector.GetMatchingDocs())
                {
                    totalHits += matchingDocs.TotalHits;
                    totalDocs += matchingDocs.Context.Reader.MaxDoc;
                }

                // No counting needed if there are no hits:
                if (totalHits == 0)
                {
                    sparseCounts = null;
                    denseCounts = null;
                    initialized = true;
                }
                else
                {
                    // If our result set is < 10% of the index, we collect sparsely (use hash map). This
                    // heuristic is borrowed from IntTaxonomyFacetCounts:
                    if (totalHits < totalDocs / 10)
                    {
                        sparseCounts = new IntIntHashMap();
                        denseCounts = null;
                        initialized = true;
                    }
                    else
                    {
                        sparseCounts = null;
                        denseCounts = new int[cardinality];
                        initialized = true;
                    }

                    Count(facetsCollector);
                }
            }
        }
        else
        {
            // Since we're counting all ordinals, count densely:
            sparseCounts = null;
            denseCounts = new int[cardinality];
            initialized = true;

            CountAll();
        }
    }

    public override FacetResult GetAllChildren(string dim, params string[] path)
    {
        ValidateDimAndPathForGetChildren(dim, path);

        IList<LabelAndValue> labelValues = new List<LabelAndValue>();

        if (sparseCounts != null)
        {
            foreach (IntIntHashMap.IntIntCursor sparseCount in sparseCounts)
            {
                int count = sparseCount.value;
                BytesRef term = docValues.LookupOrd(sparseCount.key);
                labelValues.Add(new LabelAndValue(term.Utf8ToString(), count));
            }
        }
        else if (denseCounts != null)
        {
            for (int i = 0; i < denseCounts.Length; i++)
            {
                int count = denseCounts[i];
                if (count != 0)
                {
                    BytesRef term = docValues.LookupOrd(i);
                    labelValues.Add(new LabelAndValue(term.Utf8ToString(), count));
                }
            }
        }

        return new FacetResult(field, new string[0], totalDocCount, labelValues.ToArray(), labelValues.Count);
    }

    public override FacetResult GetTopChildren(int topN, string dim, params string[] path)
    {
        ValidateTopN(topN);
        ValidateDimAndPathForGetChildren(dim, path);

        topN = Math.Min(topN, cardinality);
        TopOrdAndIntQueue q = null;
        TopOrdAndIntQueue.OrdAndInt reuse = null;
        int childCount = 0; // total number of labels with non-zero count

        if (sparseCounts != null)
        {
            foreach (IntIntHashMap.IntIntCursor sparseCount in sparseCounts)
            {
                childCount++; // every count in sparseValues should be non-zero
                int ord = sparseCount.key;
                int count = sparseCount.value;
                if (q == null)
                {
                    // Lazy init for sparse case:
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
        else if (denseCounts != null)
        {
            for (int i = 0; i < denseCounts.Length; i++)
            {
                int count = denseCounts[i];
                if (count != 0)
                {
                    childCount++;
                    if (q == null)
                    {
                        // Lazy init for sparse case:
                        q = new TopOrdAndIntQueue(topN);
                    }

                    if (reuse == null)
                    {
                        reuse = (TopOrdAndIntQueue.OrdAndInt)q.NewOrdAndValue();
                    }

                    reuse.Ord = i;
                    reuse.Value = count;
                    reuse = (TopOrdAndIntQueue.OrdAndInt)q.InsertWithOverflow(reuse);
                }
            }
        }

        int resultCount = q == null ? 0 : q.Count;
        LabelAndValue[] labelValues = new LabelAndValue[resultCount];
        for (int i = labelValues.Length - 1; i >= 0; i--)
        {
            TopOrdAndIntQueue.OrdAndInt ordAndValue = (TopOrdAndIntQueue.OrdAndInt)q.Pop();
            BytesRef term = docValues.LookupOrd(ordAndValue.Ord);
            labelValues[i] = new LabelAndValue(term.Utf8ToString(), ordAndValue.Value);
        }

        return new FacetResult(field, new string[0], totalDocCount, labelValues, childCount);
    }

    public override Number GetSpecificValue(string dim, params string[] path)
    {
        if (dim.Equals(field) == false)
        {
            throw new ArgumentException("invalid dim \"" + dim + "\"; should be \"" + field + "\"");
        }

        if (path.Length != 1)
        {
            throw new ArgumentException("path must be length=1");
        }

        int ord = (int)docValues.LookupTerm(new BytesRef(path[0]));
        if (ord < 0)
        {
            return -1;
        }

        if (sparseCounts != null)
        {
            return sparseCounts.Get(ord);
        }

        if (denseCounts != null)
        {
            return denseCounts[ord];
        }

        return 0;
    }

    public override IList<FacetResult> GetAllDims(int topN)
    {
        ValidateTopN(topN);
        return Collections.SingletonList(GetTopChildren(topN, field));
    }

    private SortedSetDocValues GetDocValues()
    {
        IList<LeafReaderContext> leaves = reader.Leaves;
        int leafCount = leaves.Count;

        if (leafCount == 0)
        {
            return DocValues.EmptySortedSet();
        }

        if (leafCount == 1)
        {
            return DocValues.GetSortedSet(leaves[0].Reader, field);
        }

        // A good bit of this logic is forked from MultiDocValues so we can re-use an ordinal map
        SortedSetDocValues[] docValues = new SortedSetDocValues[leafCount];
        int[] starts = new int[leafCount + 1];
        long cost = 0;
        for (int i = 0; i < leafCount; i++)
        {
            LeafReaderContext context = leaves[i];
            SortedSetDocValues dv = DocValues.GetSortedSet(context.Reader, field);
            docValues[i] = dv;
            starts[i] = context.DocBase;
            cost += dv.Cost;
        }

        starts[leafCount] = reader.MaxDoc;

        return new MultiDocValues.MultiSortedSetDocValues(docValues, starts, ordinalMap, cost);
    }

    private void Count(FacetsCollector facetsCollector)
    {
        IList<FacetsCollector.MatchingDocs> matchingDocs = facetsCollector.GetMatchingDocs();

        if (matchingDocs.IsEmpty())
        {
            return;
        }

        if (matchingDocs.Count == 1)
        {
            FacetsCollector.MatchingDocs hits = matchingDocs[0];
            if (hits.TotalHits == 0)
            {
                return;
            }

            // Validate state before doing anything else:
            ValidateState(hits.Context);

            // Assuming the state is valid, ordinalMap should be null since we have one segment:
            if (Asserts.Enabled && !(ordinalMap == null))
                throw new InvalidOperationException("ordinalMap==null");

            CountOneSegment(docValues, hits.Context.Ord, hits, null);
        }
        else
        {
            // Validate state before doing anything else. We only check the first segment since they
            // should all ladder up to the same top-level reader:
            ValidateState(matchingDocs[0].Context);

            foreach (FacetsCollector.MatchingDocs hits in matchingDocs)
            {
                // Assuming the state is valid, ordinalMap should be non-null and docValues should be
                // a MultiSortedSetDocValues since we have more than one segment:
                if (Asserts.Enabled && !(ordinalMap != null))
                    throw new InvalidOperationException("ordinalMap!=null");
                if (Asserts.Enabled && !(docValues is MultiDocValues.MultiSortedSetDocValues))
                    throw new InvalidOperationException("docValuesisMultiDocValues.MultiSortedSetDocValues");

                if (hits.TotalHits == 0)
                {
                    continue;
                }

                MultiDocValues.MultiSortedSetDocValues multiValues = (MultiDocValues.MultiSortedSetDocValues)docValues;

                CountOneSegment(multiValues.Values[hits.Context.Ord], hits.Context.Ord, hits, null);
            }
        }
    }

    private void CountAll()
    {
        IList<LeafReaderContext> leaves = reader.Leaves;
        int numLeaves = leaves.Count;
        if (numLeaves == 0)
        {
            return;
        }

        if (numLeaves == 1)
        {
            // Since we have a single segment, ordinalMap should be null:
            if (Asserts.Enabled && !(ordinalMap == null))
                throw new InvalidOperationException("ordinalMap==null");

            LeafReaderContext context = leaves[0];
            IBits liveDocs = context.Reader.LiveDocs;
            if (liveDocs == null)
            {
                CountOneSegmentNHLD(docValues, context.Ord);
            }
            else
            {
                CountOneSegment(docValues, context.Ord, null, liveDocs);
            }
        }
        else
        {
            // Since we have more than one segment, we should have a non-null ordinalMap and docValues
            // should be a MultiSortedSetDocValues instance:
            if (Asserts.Enabled && !(ordinalMap != null))
                throw new InvalidOperationException("ordinalMap!=null");
            if (Asserts.Enabled && !(docValues is MultiDocValues.MultiSortedSetDocValues))
                throw new InvalidOperationException("docValuesisMultiDocValues.MultiSortedSetDocValues");

            MultiDocValues.MultiSortedSetDocValues multiValues = (MultiDocValues.MultiSortedSetDocValues)docValues;

            for (int i = 0; i < numLeaves; i++)
            {
                LeafReaderContext context = leaves[i];
                IBits liveDocs = context.Reader.LiveDocs;
                if (liveDocs == null)
                {
                    CountOneSegmentNHLD(multiValues.Values[i], context.Ord);
                }
                else
                {
                    CountOneSegment(multiValues.Values[i], context.Ord, null, liveDocs);
                }
            }
        }
    }

    private void CountOneSegment(SortedSetDocValues multiValues, int segmentOrd, FacetsCollector.MatchingDocs hits, IBits liveDocs)
    {
        if (initialized == false)
        {
            if (Asserts.Enabled && !(denseCounts == null && sparseCounts == null))
                throw new InvalidOperationException("denseCounts==null&&sparseCounts==null");
            // If the counters weren't initialized, we can assume the cardinality is low enough that
            // dense counting will be preferable:
            denseCounts = new int[cardinality];
            initialized = true;
        }

        // It's slightly more efficient to work against SortedDocValues if the field is actually
        // single-valued (see: LUCENE-5309)
        SortedDocValues singleValues = DocValues.UnwrapSingleton(multiValues);
        DocIdSetIterator valuesIt = singleValues != null ? singleValues : multiValues;

        // Intersect hits with doc values unless we're "counting all," in which case we'll iterate
        // all doc values for this segment:
        DocIdSetIterator it;
        if (hits == null)
        {
            if (Asserts.Enabled && !(liveDocs != null))
                throw new InvalidOperationException("liveDocs!=null");
            it = FacetUtils.LiveDocsDISI(valuesIt, liveDocs);
        }
        else
        {
            it = ConjunctionUtils.IntersectIterators(Arrays.AsList(hits.Bits.GetIterator(), valuesIt));
        }

        // TODO: yet another option is to count all segs
        // first, only in seg-ord space, and then do a
        // merge-sort-PQ in the end to only "resolve to
        // global" those seg ords that can compete, if we know
        // we just want top K?  ie, this is the same algo
        // that'd be used for merging facets across shards
        // (distributed faceting).  but this has much higher
        // temp ram req'ts (sum of number of ords across all
        // segs)
        if (ordinalMap == null)
        {
            // If there's no ordinal map we don't need to map segment ordinals to globals, so counting
            // is very straight-forward:
            if (singleValues != null)
            {
                for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = it.NextDoc())
                {
                    Increment(singleValues.OrdValue);
                    totalDocCount++;
                }
            }
            else
            {
                for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = it.NextDoc())
                {
                    bool countedDocInTotal = false;
                    for (int i = 0; i < multiValues.DocValueCount; i++)
                    {
                        int term = (int)multiValues.NextOrd();
                        Increment(term);
                        if (countedDocInTotal == false)
                        {
                            totalDocCount++;
                            countedDocInTotal = true;
                        }
                    }
                }
            }
        }
        else
        {
            // We need to map segment ordinals to globals. We have two different approaches to this
            // depending on how many hits we have to count relative to how many unique doc val ordinals
            // there are in this segment:
            Lucene.Util.LongValues ordMap = ordinalMap.GetGlobalOrds(segmentOrd);
            int segmentCardinality = (int)multiValues.ValueCount;

            if (hits != null && hits.TotalHits < segmentCardinality / 10)
            {
                // Remap every ord to global ord as we iterate:
                if (singleValues != null)
                {
                    for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = it.NextDoc())
                    {
                        Increment((int)ordMap.Get(singleValues.OrdValue));
                        totalDocCount++;
                    }
                }
                else
                {
                    for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = it.NextDoc())
                    {
                        bool countedDocInTotal = false;
                        for (int i = 0; i < multiValues.DocValueCount; i++)
                        {
                            int term = (int)multiValues.NextOrd();
                            Increment((int)ordMap.Get(term));
                            if (countedDocInTotal == false)
                            {
                                totalDocCount++;
                                countedDocInTotal = true;
                            }
                        }
                    }
                }
            }
            else
            {
                // First count in seg-ord space.
                // At this point, we're either counting all ordinals or our heuristic suggests that
                // we expect to visit a large percentage of the unique ordinals (lots of hits relative
                // to the segment cardinality), so we count the segment densely:
                int[] segCounts = new int[segmentCardinality];
                if (singleValues != null)
                {
                    for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = it.NextDoc())
                    {
                        segCounts[singleValues.OrdValue]++;
                        totalDocCount++;
                    }
                }
                else
                {
                    for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = it.NextDoc())
                    {
                        bool countedDocInTotal = false;
                        for (int i = 0; i < multiValues.DocValueCount; i++)
                        {
                            int term = (int)multiValues.NextOrd();
                            segCounts[term]++;
                            if (countedDocInTotal == false)
                            {
                                totalDocCount++;
                                countedDocInTotal = true;
                            }
                        }
                    }
                }

                // Then, migrate to global ords:
                for (int ord = 0; ord < segmentCardinality; ord++)
                {
                    int count = segCounts[ord];
                    if (count != 0)
                    {
                        Increment((int)ordMap.Get(ord), count);
                    }
                }
            }
        }
    }

    // Variant of countOneSegment, that has No Hits or Live Docs
    private void CountOneSegmentNHLD(SortedSetDocValues multiValues, int segmentOrd)
    {
        // It's slightly more efficient to work against SortedDocValues if the field is actually
        // single-valued (see: LUCENE-5309)
        SortedDocValues singleValues = DocValues.UnwrapSingleton(multiValues);

        if (ordinalMap == null)
        {
            // If there's no ordinal map we don't need to map segment ordinals to globals, so counting
            // is very straight-forward:
            if (singleValues != null)
            {
                for (int doc = singleValues.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = singleValues.NextDoc())
                {
                    Increment(singleValues.OrdValue);
                    totalDocCount++;
                }
            }
            else
            {
                for (int doc = multiValues.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = multiValues.NextDoc())
                {
                    bool countedDocInTotal = false;
                    for (int i = 0; i < multiValues.DocValueCount; i++)
                    {
                        int term = (int)multiValues.NextOrd();
                        Increment(term);
                        if (countedDocInTotal == false)
                        {
                            totalDocCount++;
                            countedDocInTotal = true;
                        }
                    }
                }
            }
        }
        else
        {
            // We need to map segment ordinals to globals. We have two different approaches to this
            // depending on how many hits we have to count relative to how many unique doc val ordinals
            // there are in this segment:
            Lucene.Util.LongValues ordMap = ordinalMap.GetGlobalOrds(segmentOrd);
            int segmentCardinality = (int)multiValues.ValueCount;

            // First count in seg-ord space.
            // At this point, we're either counting all ordinals or our heuristic suggests that
            // we expect to visit a large percentage of the unique ordinals (lots of hits relative
            // to the segment cardinality), so we count the segment densely:
            int[] segCounts = new int[segmentCardinality];
            if (singleValues != null)
            {
                for (int doc = singleValues.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = singleValues.NextDoc())
                {
                    segCounts[singleValues.OrdValue]++;
                    totalDocCount++;
                }
            }
            else
            {
                for (int doc = multiValues.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = multiValues.NextDoc())
                {
                    bool countedDocInTotal = false;
                    for (int i = 0; i < multiValues.DocValueCount; i++)
                    {
                        int term = (int)multiValues.NextOrd();
                        segCounts[term]++;
                        if (countedDocInTotal == false)
                        {
                            totalDocCount++;
                            countedDocInTotal = true;
                        }
                    }
                }
            }

            // Then, migrate to global ords:
            for (int ord = 0; ord < segmentCardinality; ord++)
            {
                int count = segCounts[ord];
                if (count != 0)
                {
                    Increment((int)ordMap.Get(ord), count);
                }
            }
        }
    }

    private void Increment(int ordinal)
    {
        Increment(ordinal, 1);
    }

    private void Increment(int ordinal, int amount)
    {
        if (sparseCounts != null)
        {
            sparseCounts.AddTo(ordinal, amount);
        }
        else
        {
            denseCounts[ordinal] += amount;
        }
    }

    private void ValidateState(LeafReaderContext context)
    {
        // LUCENE-5090: make sure the provided reader context "matches"
        // the top-level reader passed to the
        // SortedSetDocValuesReaderState, else cryptic
        // AIOOBE can happen:
        if (ReaderUtil.GetTopLevelContext(context).Reader != reader)
        {
            throw new InvalidOperationException("the SortedSetDocValuesReaderState provided to this class does not match the reader being searched; you must create a new SortedSetDocValuesReaderState every time you open a new IndexReader");
        }
    }

    private void ValidateDimAndPathForGetChildren(string dim, params string[] path)
    {
        if (dim.Equals(field) == false)
        {
            throw new ArgumentException("invalid dim \"" + dim + "\"; should be \"" + field + "\"");
        }

        if (path.Length != 0)
        {
            throw new ArgumentException("path.length should be 0");
        }
    }
}
