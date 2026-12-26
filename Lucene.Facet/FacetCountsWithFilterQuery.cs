using Lucene.Index;
using Lucene.Search;

namespace Lucene.Facet;

/// <summary>
/// Base class for facet counts. It allows for a query to be passed in to filter the match set.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class FacetCountsWithFilterQuery : Facets
{
    /// <summary>
    /// Optional: if specified, we first test this Query to see whether the document should be checked
    /// for matching ranges. If this is null, all documents are checked.
    /// </summary>
    protected readonly Query fastMatchQuery;

    /// <summary>
    /// Create <c>FacetCounts</c>
    /// </summary>
    protected FacetCountsWithFilterQuery(Query fastMatchQuery)
    {
        this.fastMatchQuery = fastMatchQuery;
    }

    /// <summary>
    /// Create a <see cref="DocIdSetIterator"/> from the provided <c>hits</c> that relies on <c>fastMatchQuery</c> if available for first-pass filtering. If <c>iterators</c> is not empty then
    /// all iterators are intersected. If any of the iterators is null, it indicates no documents will
    /// be matched by it, and therefore no documents will be matched overall. A null response indicates
    /// no documents will match.
    /// </summary>
    protected virtual DocIdSetIterator CreateIterator(FacetsCollector.MatchingDocs hits, params DocIdSetIterator[] iterators)
    {
        List<DocIdSetIterator> allIterators = new List<DocIdSetIterator>();
        allIterators.Add(hits.Bits.GetIterator());
        allIterators.AddAll(Arrays.AsList(iterators));
        if (allIterators.Any(x => x is null))
        {
            // if any of the iterators are null, there are no matching docs
            return null;
        }

        if (fastMatchQuery != null)
        {
            IndexReaderContext topLevelContext = ReaderUtil.GetTopLevelContext(hits.Context);
            IndexSearcher searcher = new IndexSearcher(topLevelContext);
            searcher.QueryCache = null;
            Weight fastMatchWeight = searcher.CreateWeight(searcher.Rewrite(fastMatchQuery), ScoreMode.CompleteNoScores, 1);
            Scorer s = fastMatchWeight.GetScorer(hits.Context);
            if (s == null)
            {
                // no matching docs by the fast match query
                return null;
            }
            else
            {
                DocIdSetIterator fastMatchQueryIterator = s.GetIterator();
                allIterators.Add(fastMatchQueryIterator);
            }
        }

        if (allIterators.Count == 1)
        {
            return allIterators[0];
        }
        else
        {
            return ConjunctionUtils.IntersectIterators(allIterators);
        }
    }
}
