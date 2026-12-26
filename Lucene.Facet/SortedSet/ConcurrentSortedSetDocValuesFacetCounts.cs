using Lucene.Index;
using Lucene.Search;
using Lucene.Util;
using MatchingDocs = Lucene.Facet.FacetsCollector.MatchingDocs;

namespace Lucene.Facet.SortedSet;

/// <summary>
/// Like <see cref="SortedSetDocValuesFacetCounts"/>, but aggregates counts concurrently across segments.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class ConcurrentSortedSetDocValuesFacetCounts : AbstractSortedSetDocValueFacetCounts
{
    internal readonly TaskScheduler exec;
    internal readonly int[] counts;

    /// <summary>
    /// Returns all facet counts, same result as searching on <see cref="MatchAllDocsQuery"/> but faster.
    /// </summary>
    public ConcurrentSortedSetDocValuesFacetCounts(SortedSetDocValuesReaderState state, TaskScheduler exec) : this(state, null, exec)
    {
    }

    /// <summary>
    /// Counts all facet dimensions across the provided hits.
    /// </summary>
    public ConcurrentSortedSetDocValuesFacetCounts(SortedSetDocValuesReaderState state, FacetsCollector hits, TaskScheduler exec) : base(state)
    {
        this.exec = exec;
        counts = new int[state.Size];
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

    internal override bool HasCounts()
    {
        // TODO: safe to always assume there are counts, but maybe it would be more optimal to
        // actually track if we see a count?
        return true;
    }

    internal override int GetCount(int ord)
    {
        return Volatile.Read(ref counts[ord]);
    }

    private class CountOneSegment
    {
        private readonly ConcurrentSortedSetDocValuesFacetCounts pclass;
        internal readonly LeafReader leafReader;
        internal readonly MatchingDocs hits;
        internal readonly OrdinalMap ordinalMap;
        internal readonly int segOrd;

        public CountOneSegment(ConcurrentSortedSetDocValuesFacetCounts pclass, LeafReader leafReader, MatchingDocs hits, OrdinalMap ordinalMap, int segOrd)
        {
            this.pclass = pclass;
            if (Asserts.Enabled && !(leafReader != null))
                throw new InvalidOperationException("leafReader!=null");
            this.leafReader = leafReader;
            this.hits = hits;
            this.ordinalMap = ordinalMap;
            this.segOrd = segOrd;
        }

        public virtual void Run()
        {
            // If we're counting collected hits but there were none, short-circuit:
            if (hits != null && hits.TotalHits == 0)
            {
                return;
            }

            SortedSetDocValues multiValues = DocValues.GetSortedSet(leafReader, pclass.field);
            if (multiValues == null)
            {
                // nothing to count here
                return;
            }

            // It's slightly more efficient to work against SortedDocValues if the field is actually
            // single-valued (see: LUCENE-5309)
            SortedDocValues singleValues = DocValues.UnwrapSingleton(multiValues);
            DocIdSetIterator valuesIt = singleValues != null ? singleValues : multiValues;

            // TODO: yet another option is to count all segs
            // first, only in seg-ord space, and then do a
            // merge-sort-PQ in the end to only "resolve to
            // global" those seg ords that can compete, if we know
            // we just want top K?  ie, this is the same algo
            // that'd be used for merging facets across shards
            // (distributed faceting).  but this has much higher
            // temp ram req'ts (sum of number of ords across all
            // segs)
            DocIdSetIterator it;
            if (hits == null)
            {
                // count all
                // Initializing liveDocs bits in the constructor leads to a situation where liveDocs bits
                // get initialized in the calling thread but get used in a different thread leading to an
                // AssertionError. See LUCENE-10134
                IBits liveDocs = leafReader.LiveDocs;
                it = (liveDocs != null) ? FacetUtils.LiveDocsDISI(valuesIt, liveDocs) : valuesIt;
            }
            else
            {
                it = ConjunctionUtils.IntersectIterators(Arrays.AsList(hits.Bits.GetIterator(), valuesIt));
            }

            if (ordinalMap != null)
            {
                Lucene.Util.LongValues ordMap = ordinalMap.GetGlobalOrds(segOrd);

                int numSegOrds = (int)multiValues.ValueCount;

                if (hits != null && hits.TotalHits < numSegOrds / 10)
                {
                    // Remap every ord to global ord as we iterate:
                    if (singleValues != null)
                    {
                        if (singleValues == it)
                        {
                            for (int doc = singleValues.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = singleValues.NextDoc())
                            {
                                Interlocked.Increment(ref pclass.counts[(int)ordMap.Get(singleValues.OrdValue)]);
                            }
                        }
                        else
                        {
                            for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = it.NextDoc())
                            {
                                Interlocked.Increment(ref pclass.counts[(int)ordMap.Get(singleValues.OrdValue)]);
                            }
                        }
                    }
                    else
                    {
                        if (multiValues == it)
                        {
                            for (int doc = multiValues.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = multiValues.NextDoc())
                            {
                                for (int i = 0; i < multiValues.DocValueCount; i++)
                                {
                                    int term = (int)multiValues.NextOrd();
                                    Interlocked.Increment(ref pclass.counts[(int)ordMap.Get(term)]);
                                }
                            }
                        }
                        else
                        {
                            for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = it.NextDoc())
                            {
                                for (int i = 0; i < multiValues.DocValueCount; i++)
                                {
                                    int term = (int)multiValues.NextOrd();
                                    Interlocked.Increment(ref pclass.counts[(int)ordMap.Get(term)]);
                                }
                            }
                        }
                    }
                }
                else
                {
                    // First count in seg-ord space:
                    int[] segCounts = new int[numSegOrds];
                    if (singleValues != null)
                    {
                        if (singleValues == it)
                        {
                            for (int doc = singleValues.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = singleValues.NextDoc())
                            {
                                segCounts[singleValues.OrdValue]++;
                            }
                        }
                        else
                        {
                            for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = it.NextDoc())
                            {
                                segCounts[singleValues.OrdValue]++;
                            }
                        }
                    }
                    else
                    {
                        if (multiValues == it)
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
                    }

                    // Then, migrate to global ords:
                    for (int ord = 0; ord < numSegOrds; ord++)
                    {
                        int count = segCounts[ord];
                        if (count != 0)
                        {
                            Interlocked.Add(ref pclass.counts[(int)ordMap.Get(ord)], count);
                        }
                    }
                }
            }
            else
            {
                // No ord mapping (e.g., single segment index):
                // just aggregate directly into counts:
                if (singleValues != null)
                {
                    if (singleValues == it)
                    {
                        for (int doc = singleValues.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = singleValues.NextDoc())
                        {
                            Interlocked.Increment(ref pclass.counts[singleValues.OrdValue]);
                        }
                    }
                    else
                    {
                        for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = it.NextDoc())
                        {
                            Interlocked.Increment(ref pclass.counts[singleValues.OrdValue]);
                        }
                    }
                }
                else
                {
                    if (multiValues == it)
                    {
                        for (int doc = multiValues.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = multiValues.NextDoc())
                        {
                            for (int i = 0; i < multiValues.DocValueCount; i++)
                            {
                                int term = (int)multiValues.NextOrd();
                                Interlocked.Increment(ref pclass.counts[term]);
                            }
                        }
                    }
                    else
                    {
                        for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = it.NextDoc())
                        {
                            for (int i = 0; i < multiValues.DocValueCount; i++)
                            {
                                int term = (int)multiValues.NextOrd();
                                Interlocked.Increment(ref pclass.counts[term]);
                            }
                        }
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
        IList<Task> results = new List<Task>();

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

            CountOneSegment task = new CountOneSegment(this, hits.Context.Reader, hits, ordinalMap, hits.Context.Ord);
            results.Add(Task.Factory.StartNew(task.Run, CancellationToken.None, TaskCreationOptions.DenyChildAttach, exec));
        }

        foreach (Task result in results)
        {
            result.GetAwaiter().GetResult();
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

        IList<Task> results = new List<Task>();

        foreach (LeafReaderContext context in state.Reader.Leaves)
        {
            CountOneSegment task = new CountOneSegment(this, context.Reader, null, ordinalMap, context.Ord);
            results.Add(Task.Factory.StartNew(task.Run, CancellationToken.None, TaskCreationOptions.DenyChildAttach, exec));
        }

        foreach (Task result in results)
        {
            result.GetAwaiter().GetResult();
        }
    }
}
