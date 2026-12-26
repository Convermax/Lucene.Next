using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Facet;

/// <summary>
/// A <see cref="ICollectorManager{C, T}"/> implementation which produces FacetsCollector and produces a merged
/// FacetsCollector. This is used for concurrent FacetsCollection.
/// </summary>
public class FacetsCollectorManager : ICollectorManager<FacetsCollector, FacetsCollector>
{
    private readonly bool keepScores;

    /// <summary>
    /// Sole constructor.
    /// </summary>
    public FacetsCollectorManager() : this(false)
    {
    }

    /// <summary>
    /// Creates a new collector manager that in turn creates <see cref="FacetsCollector"/> using the provided
    /// <c>keepScores</c> flag. hits.
    /// </summary>
    public FacetsCollectorManager(bool keepScores)
    {
        this.keepScores = keepScores;
    }

    public virtual FacetsCollector NewCollector()
    {
        return new FacetsCollector(keepScores);
    }

    public virtual FacetsCollector Reduce(ICollection<FacetsCollector> collectors)
    {
        if (collectors == null || collectors.Count == 0)
        {
            return new FacetsCollector();
        }

        if (collectors.Count == 1)
        {
            return collectors.First();
        }

        if (Asserts.Enabled && !collectors.Stream().AllMatch(fc => fc.KeepScores == keepScores))
            throw new InvalidOperationException("collectors.Stream().AllMatch(fc=>fc.KeepScores==keepScores)");
        return new ReducedFacetsCollector(collectors, keepScores);
    }

    private class ReducedFacetsCollector : FacetsCollector
    {
        internal ReducedFacetsCollector(ICollection<FacetsCollector> facetsCollectors, bool keepScores) : base(keepScores)
        {
            this.GetMatchingDocs().AddAll(ReduceMatchingDocs(facetsCollectors));
        }
    }

    /// <summary>
    /// Reduces matching docs held by the provided facets collectors, merging matching docs for the
    /// same leaf into a single matching docs instance
    /// </summary>
    /// <param name="facetsCollectors">the facets collectors</param>
    /// <returns>the reduced matching docs, with one instance per leaf reader context</returns>
    internal static ICollection<FacetsCollector.MatchingDocs> ReduceMatchingDocs(ICollection<FacetsCollector> facetsCollectors)
    {
        // When a segment is split into partitions, each partition gets its own FacetsCollector that
        // pulls doc_values independently, and builds a bitset of the size of the entire segment. When
        // segments are partitioned, each partition will collect only the docs in its docid range, hence
        // there will be multiple MatchingDocs pointing to the same LeafReaderContext. As part of the
        // reduction we merge back partitions into a single MatchingDocs per segment.
        Dictionary<LeafReaderContext, FacetsCollector.MatchingDocs> matchingDocsMap = new Dictionary<LeafReaderContext, FacetsCollector.MatchingDocs>();
        foreach (FacetsCollector facetsCollector in facetsCollectors)
        {
            foreach (FacetsCollector.MatchingDocs matchingDocs in facetsCollector.GetMatchingDocs())
            {
                matchingDocsMap.Compute(matchingDocs.Context, (_, existing) =>
                {
                    if (existing == null)
                    {
                        return matchingDocs;
                    }

                    return Merge(existing, matchingDocs);
                });
            }
        }

        return matchingDocsMap.Values();
    }

    private static FacetsCollector.MatchingDocs Merge(FacetsCollector.MatchingDocs matchingDocs1, FacetsCollector.MatchingDocs matchingDocs2)
    {
        if (Asserts.Enabled && !(matchingDocs1.Context == matchingDocs2.Context))
            throw new InvalidOperationException("matchingDocs1.Context==matchingDocs2.Context");
        float[] scores;

        // scores array is null when keepScores is true, and may be null when there are no matches for a
        // segment partition, despite keepScores is true.
        if (matchingDocs1.Scores == null && matchingDocs2.Scores == null)
        {
            scores = new float[0];
        }
        else
        {
            if (matchingDocs2.Scores == null)
            {
                scores = matchingDocs1.Scores;
            }
            else if (matchingDocs1.Scores == null)
            {
                scores = matchingDocs2.Scores;
            }
            else
            {
                int length = Math.Max(matchingDocs1.Scores.Length, matchingDocs2.Scores.Length);
                // merge the arrays if both have values, their size is bound to the highest collected docid
                scores = new float[length];
                for (int i = 0; i < length; i++)
                {
                    float firstScore = i < matchingDocs1.Scores.Length ? matchingDocs1.Scores[i] : 0;
                    float secondScore = i < matchingDocs2.Scores.Length ? matchingDocs2.Scores[i] : 0;
                    if (Asserts.Enabled && !((firstScore > 0 && secondScore > 0) == false))
                        throw new InvalidOperationException("(firstScore>0&&secondScore>0)==false");
                    scores[i] = Math.Max(firstScore, secondScore);
                }
            }
        }

        DocIdSetBuilder docIdSetBuilder = new DocIdSetBuilder(matchingDocs1.Context.Reader.MaxDoc);
        docIdSetBuilder.Add(matchingDocs1.Bits.GetIterator());
        docIdSetBuilder.Add(matchingDocs2.Bits.GetIterator());
        int totalHits = matchingDocs1.TotalHits + matchingDocs2.TotalHits;
        return new FacetsCollector.MatchingDocs(matchingDocs1.Context, docIdSetBuilder.Build(), totalHits, scores);
    }

    /// <summary>
    /// Utility method, to search and also populate a <c>FacetsCollector</c> with hits. The provided
    /// <c>FacetsCollectorManager</c> will be used for creating/reducing <c>FacetsCollector</c>
    /// instances.
    /// </summary>
    public static FacetsResult Search(IndexSearcher searcher, Query q, int n, FacetsCollectorManager fcm)
    {
        return DoSearch(searcher, null, q, n, null, false, fcm);
    }

    /// <summary>
    /// Utility method, to search and also populate a <c>FacetsCollector</c> with hits. The provided
    /// <c>FacetsCollectorManager</c> will be used for creating/reducing <c>FacetsCollector</c>
    /// instances.
    /// </summary>
    public static FacetsResult Search(IndexSearcher searcher, Query q, int n, Sort sort, FacetsCollectorManager fcm)
    {
        if (sort == null)
        {
            throw new ArgumentException("sort must not be null");
        }

        return DoSearch(searcher, null, q, n, sort, false, fcm);
    }

    /// <summary>
    /// Utility method, to search and also populate a <c>FacetsCollector</c> with hits. The provided
    /// <c>FacetsCollectorManager</c> will be used for creating/reducing <c>FacetsCollector</c>
    /// instances.
    /// </summary>
    public static FacetsResult Search(IndexSearcher searcher, Query q, int n, Sort sort, bool doDocScores, FacetsCollectorManager fcm)
    {
        if (sort == null)
        {
            throw new ArgumentException("sort must not be null");
        }

        return DoSearch(searcher, null, q, n, sort, doDocScores, fcm);
    }

    /// <summary>
    /// Utility method, to search and also populate a <c>FacetsCollector</c> with hits. The provided
    /// <c>FacetsCollectorManager</c> will be used for creating/reducing <c>FacetsCollector</c>
    /// instances.
    /// </summary>
    public static FacetsResult SearchAfter(IndexSearcher searcher, ScoreDoc after, Query q, int n, FacetsCollectorManager fcm)
    {
        return DoSearch(searcher, after, q, n, null, false, fcm);
    }

    /// <summary>
    /// Utility method, to search and also populate a <c>FacetsCollector</c> with hits. The provided
    /// <c>FacetsCollectorManager</c> will be used for creating/reducing <c>FacetsCollector</c>
    /// instances.
    /// </summary>
    public static FacetsResult SearchAfter(IndexSearcher searcher, ScoreDoc after, Query q, int n, Sort sort, FacetsCollectorManager fcm)
    {
        if (sort == null)
        {
            throw new ArgumentException("sort must not be null");
        }

        return DoSearch(searcher, after, q, n, sort, false, fcm);
    }

    /// <summary>
    /// Utility method, to search and also populate a <c>FacetsCollector</c> with hits. The provided
    /// <c>FacetsCollectorManager</c> will be used for creating/reducing <c>FacetsCollector</c>
    /// instances.
    /// </summary>
    public static FacetsResult SearchAfter(IndexSearcher searcher, ScoreDoc after, Query q, int n, Sort sort, bool doDocScores, FacetsCollectorManager fcm)
    {
        if (sort == null)
        {
            throw new ArgumentException("sort must not be null");
        }

        return DoSearch(searcher, after, q, n, sort, doDocScores, fcm);
    }

    private static FacetsResult DoSearch(IndexSearcher searcher, ScoreDoc after, Query q, int n, Sort sort, bool doDocScores, FacetsCollectorManager fcm)
    {
        int limit = searcher.IndexReader.MaxDoc;
        if (limit == 0)
        {
            limit = 1;
        }

        n = Math.Min(n, limit);

        if (after != null && after.Doc >= limit)
        {
            throw new ArgumentException("after.doc exceeds the number of documents in the reader: after.doc=" + after.Doc + " limit=" + limit);
        }

        TopDocs topDocs;
        FacetsCollector facetsCollector;
        if (n == 0)
        {
            TotalHitCountCollectorManager hitCountCollectorManager = new TotalHitCountCollectorManager(searcher.Slices);
            MultiCollectorManager multiCollectorManager = new MultiCollectorManager(CollectorManagerAdapter.Adapt(hitCountCollectorManager), CollectorManagerAdapter.Adapt(fcm));
            object[] result = searcher.Search(q, multiCollectorManager);
            topDocs = new TopDocs(new TotalHits((int)result[0], TotalHitsRelation.EqualTo), new ScoreDoc[0]);
            facetsCollector = (FacetsCollector)result[1];
        }
        else
        {
            MultiCollectorManager multiCollectorManager;
            if (sort != null)
            {
                if (after != null && !(after is FieldDoc))
                {
                    // TODO: if we fix type safety of TopFieldDocs we can
                    // remove this
                    throw new ArgumentException("after must be a FieldDoc; got " + after);
                }

                TopFieldCollectorManager topFieldCollectorManager = new TopFieldCollectorManager(sort, n, (FieldDoc)after, int.MaxValue);
                multiCollectorManager = new MultiCollectorManager(CollectorManagerAdapter.Adapt(topFieldCollectorManager), CollectorManagerAdapter.Adapt(fcm));
            }
            else
            {
                TopScoreDocCollectorManager topScoreDocCollectorManager = new TopScoreDocCollectorManager(n, after, int.MaxValue);
                multiCollectorManager = new MultiCollectorManager(CollectorManagerAdapter.Adapt(topScoreDocCollectorManager), CollectorManagerAdapter.Adapt(fcm));
            }

            object[] result = searcher.Search(q, multiCollectorManager);
            topDocs = (TopDocs)result[0];
            if (doDocScores)
            {
                TopFieldCollector.PopulateScores(topDocs.ScoreDocs, searcher, q);
            }

            facetsCollector = (FacetsCollector)result[1];
        }

        return new FacetsResult(topDocs, facetsCollector);
    }

    /// <summary>
    /// Holds results of a search run via static utility methods exposed by this class. Those include
    /// <see cref="TopDocs"/> as well as facets result included in the returned <see cref="FacetsCollector"/>
    /// </summary>
    /// <param name="TopDocs">the top docs</param>
    /// <param name="FacetsCollector">the facets result included in a <see cref="FacetsCollector"/> instance</param>
    public record FacetsResult(TopDocs TopDocs, FacetsCollector FacetsCollector)
    {
    }
}

internal static class CollectorManagerAdapter
{
    public static ICollectorManager<ICollector, object> Adapt<C, T>(ICollectorManager<C, T> inner) where C : ICollector
        => new Wrapper<C, T>(inner);

    private sealed class Wrapper<C, T>(ICollectorManager<C, T> inner) : ICollectorManager<ICollector, object> where C : ICollector
    {
        public ICollector NewCollector() => inner.NewCollector();

        public object Reduce(ICollection<ICollector> collectors)
        {
            List<C> typed = new(collectors.Count);
            foreach (ICollector collector in collectors)
            {
                typed.Add((C)collector);
            }

            return inner.Reduce(typed);
        }
    }
}
