using Lucene.Index;
using Lucene.Search;
using Lucene.Util;
using MatchingDocs = Lucene.Facet.FacetsCollector.MatchingDocs;

namespace Lucene.Facet.SortedSet;

/// <summary>
/// <para>
/// Compute facets counts from previously indexed <see cref="SortedSetDocValuesFacetField"/>, without
/// require a separate taxonomy index. Faceting is a bit slower (~25%), and there is added cost on
/// every <see cref="IndexReader"/> open to create a new <see cref="SortedSetDocValuesReaderState"/>.
/// </para>
/// <para>
/// <b>NOTE</b>: this class should be instantiated and then used from a single thread, because it
/// holds a thread-private instance of <see cref="SortedSetDocValues"/>.
/// </para>
/// <para>
/// <b>NOTE</b>: tie-break is by unicode sort order
/// </para>
/// <para>
/// <b>NOTE</b>: if you have multi-valued dims that require dim counts (see <see cref="FacetsConfig"/>,
/// make sure to provide your <c>FacetsConfig</c> instance when instantiating <see cref="SortedSetDocValuesReaderState"/>, or else dim counts can be inaccurate
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class SortedSetDocValuesFacetCounts : AbstractSortedSetDocValueFacetCounts
{
    internal int[] counts;

    /// <summary>
    /// Returns all facet counts, same result as searching on <see cref="MatchAllDocsQuery"/> but faster.
    /// </summary>
    public SortedSetDocValuesFacetCounts(SortedSetDocValuesReaderState state) : this(state, null)
    {
    }

    /// <summary>
    /// Counts all facet dimensions across the provided hits.
    /// </summary>
    public SortedSetDocValuesFacetCounts(SortedSetDocValuesReaderState state, FacetsCollector hits) : base(state)
    {
        if (hits == null)
        {
            // browse only
            CountAll();
        }
        else
        {
            Count(hits.GetMatchingDocs());
        }
    }

    private void InitializeCounts()
    {
        if (counts == null)
        {
            counts = new int[state.Size];
        }
    }

    internal override bool HasCounts()
    {
        return counts != null;
    }

    internal override int GetCount(int ord)
    {
        return counts[ord];
    }

    // Variant of countOneSegment, that has No Hits or Live Docs
    private void CountOneSegmentNHLD(OrdinalMap ordinalMap, LeafReader reader, int segOrd)
    {
        SortedSetDocValues multiValues = DocValues.GetSortedSet(reader, field);
        if (multiValues == null)
        {
            // nothing to count
            return;
        }

        // Initialize counts:
        InitializeCounts();

        // It's slightly more efficient to work against SortedDocValues if the field is actually
        // single-valued (see: LUCENE-5309)
        SortedDocValues singleValues = DocValues.UnwrapSingleton(multiValues);

        // TODO: yet another option is to count all segs
        // first, only in seg-ord space, and then do a
        // merge-sort-PQ in the end to only "resolve to
        // global" those seg ords that can compete, if we know
        // we just want top K?  ie, this is the same algo
        // that'd be used for merging facets across shards
        // (distributed faceting).  but this has much higher
        // temp ram req'ts (sum of number of ords across all
        // segs)
        if (ordinalMap != null)
        {
            Lucene.Util.LongValues ordMap = ordinalMap.GetGlobalOrds(segOrd);
            int numSegOrds = (int)multiValues.ValueCount;

            // First count in seg-ord space:
            int[] segCounts = new int[numSegOrds];
            if (new DocBlocks(DocIdSetIterator.All(reader.MaxDoc), reader.MaxDoc).TryCount(singleValues, multiValues, segCounts))
            {
                // all of them at once
            }
            else if (singleValues != null)
            {
                for (int doc = singleValues.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = singleValues.NextDoc())
                {
                    segCounts[singleValues.OrdValue]++;
                }
            }
            else
            {
                for (int doc = multiValues.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = multiValues.NextDoc())
                {
                    for (int i = 0; i < multiValues.DocValueCount; i++)
                    {
                        int term = (int)multiValues.NextOrd();
                        segCounts[term]++;
                    }
                }
            }

            // Then, migrate to global ords:
            for (int ord = 0; ord < numSegOrds; ord++)
            {
                int count = segCounts[ord];
                if (count != 0)
                {
                    // ordinalMap.getGlobalOrd(segOrd, ord));
                    counts[(int)ordMap.Get(ord)] += count;
                }
            }
        }
        else
        {
            // No ord mapping (e.g., single segment index):
            // just aggregate directly into counts:
            if (new DocBlocks(DocIdSetIterator.All(reader.MaxDoc), reader.MaxDoc).TryCount(singleValues, multiValues, counts))
            {
                // all of them at once
            }
            else if (singleValues != null)
            {
                for (int doc = singleValues.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = singleValues.NextDoc())
                {
                    counts[singleValues.OrdValue]++;
                }
            }
            else
            {
                for (int doc = multiValues.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = multiValues.NextDoc())
                {
                    for (int i = 0; i < multiValues.DocValueCount; i++)
                    {
                        int term = (int)multiValues.NextOrd();
                        counts[term]++;
                    }
                }
            }
        }
    }

    private void CountOneSegment(OrdinalMap ordinalMap, LeafReader reader, int segOrd, MatchingDocs hits, IBits liveDocs)
    {
        if (hits != null && hits.TotalHits == 0)
        {
            return;
        }

        SortedSetDocValues multiValues = DocValues.GetSortedSet(reader, field);
        if (multiValues == null)
        {
            // nothing to count
            return;
        }

        // Initialize counts:
        InitializeCounts();

        // It's slightly more efficient to work against SortedDocValues if the field is actually
        // single-valued (see: LUCENE-5309)
        SortedDocValues singleValues = DocValues.UnwrapSingleton(multiValues);
        DocIdSetIterator valuesIt = singleValues != null ? singleValues : multiValues;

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
        if (ordinalMap != null)
        {
            Lucene.Util.LongValues ordMap = ordinalMap.GetGlobalOrds(segOrd);

            int numSegOrds = (int)multiValues.ValueCount;

            if (hits != null && hits.TotalHits < numSegOrds / 10)
            {
                // Remap every ord to global ord as we iterate:
                if (singleValues != null)
                {
                    for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = it.NextDoc())
                    {
                        counts[(int)ordMap.Get(singleValues.OrdValue)]++;
                    }
                }
                else
                {
                    for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = it.NextDoc())
                    {
                        for (int i = 0; i < multiValues.DocValueCount; i++)
                        {
                            int term = (int)multiValues.NextOrd();
                            counts[(int)ordMap.Get(term)]++;
                        }
                    }
                }
            }
            else
            {
                // First count in seg-ord space:
                int[] segCounts = new int[numSegOrds];
                if (hits != null && new DocBlocks(hits.Bits.GetIterator(), reader.MaxDoc).TryCount(singleValues, multiValues, segCounts))
                {
                    // all of them at once
                }
                else if (singleValues != null)
                {
                    for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = it.NextDoc())
                    {
                        segCounts[singleValues.OrdValue]++;
                    }
                }
                else
                {
                    for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = it.NextDoc())
                    {
                        for (int i = 0; i < multiValues.DocValueCount; i++)
                        {
                            int term = (int)multiValues.NextOrd();
                            segCounts[term]++;
                        }
                    }
                }

                // Then, migrate to global ords:
                for (int ord = 0; ord < numSegOrds; ord++)
                {
                    int count = segCounts[ord];
                    if (count != 0)
                    {
                        // ordinalMap.getGlobalOrd(segOrd, ord));
                        counts[(int)ordMap.Get(ord)] += count;
                    }
                }
            }
        }
        else
        {
            // No ord mapping (e.g., single segment index):
            // just aggregate directly into counts:
            if (hits != null && new DocBlocks(hits.Bits.GetIterator(), reader.MaxDoc).TryCount(singleValues, multiValues, counts))
            {
                // all of them at once
            }
            else if (singleValues != null)
            {
                for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = it.NextDoc())
                {
                    counts[singleValues.OrdValue]++;
                }
            }
            else
            {
                for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = it.NextDoc())
                {
                    for (int i = 0; i < multiValues.DocValueCount; i++)
                    {
                        int term = (int)multiValues.NextOrd();
                        counts[term]++;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Does all the "real work" of tallying up the counts.
    /// </summary>
    private void Count(IList<MatchingDocs> matchingDocs)
    {
        OrdinalMap ordinalMap;

        // TODO: is this right?  really, we need a way to
        // verify that this ordinalMap "matches" the leaves in
        // matchingDocs...
        if (dv is MultiDocValues.MultiSortedSetDocValues multiDv && matchingDocs.Count > 1)
        {
            ordinalMap = multiDv.Mapping;
        }
        else
        {
            ordinalMap = null;
        }

        IndexReader reader = state.Reader;

        foreach (MatchingDocs hits in matchingDocs)
        {
            // LUCENE-5090: make sure the provided reader context "matches"
            // the top-level reader passed to the
            // SortedSetDocValuesReaderState, else cryptic
            // AIOOBE can happen:
            if (ReaderUtil.GetTopLevelContext(hits.Context).Reader != reader)
            {
                throw new InvalidOperationException("the SortedSetDocValuesReaderState provided to this class does not match the reader being searched; you must create a new SortedSetDocValuesReaderState every time you open a new IndexReader");
            }

            CountOneSegment(ordinalMap, hits.Context.Reader, hits.Context.Ord, hits, null);
        }
    }

    /// <summary>
    /// Does all the "real work" of tallying up the counts.
    /// </summary>
    private void CountAll()
    {
        OrdinalMap ordinalMap;

        // TODO: is this right?  really, we need a way to
        // verify that this ordinalMap "matches" the leaves in
        // matchingDocs...
        if (dv is MultiDocValues.MultiSortedSetDocValues multiDv)
        {
            ordinalMap = multiDv.Mapping;
        }
        else
        {
            ordinalMap = null;
        }

        foreach (LeafReaderContext context in state.Reader.Leaves)
        {
            IBits liveDocs = context.Reader.LiveDocs;
            if (liveDocs == null)
            {
                CountOneSegmentNHLD(ordinalMap, context.Reader, context.Ord);
            }
            else
            {
                CountOneSegment(ordinalMap, context.Reader, context.Ord, null, liveDocs);
            }
        }
    }
}
