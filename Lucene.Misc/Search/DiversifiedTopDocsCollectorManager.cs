using Lucene.Internal.Hppc;
using Lucene.Search;
using static Lucene.Misc.Search.DiversifiedTopDocsCollector;

namespace Lucene.Misc.Search;

/// <summary>
/// A <see cref="ICollectorManager{T1, T2}"/> for <see cref="DiversifiedTopDocsCollector"/>. Subclasses implement <c>NewCollector()</c> to supply concrete collector instances; this class provides the <c>Reduce(ICollection)</c> that merges per-slice results while preserving the diversity constraint
/// across the whole result set.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class DiversifiedTopDocsCollectorManager<C> : ICollectorManager<C, TopDocs>
    where C : DiversifiedTopDocsCollector
{
    private readonly int numHits;
    private readonly int maxHitsPerKey;
    /// <summary>
    /// </summary>
    /// <param name = "numHits">maximum number of results to return</param>
    /// <param name = "maxHitsPerKey">maximum number of results per key allowed in the final results</param>
    protected DiversifiedTopDocsCollectorManager(int numHits, int maxHitsPerKey)
    {
        this.numHits = numHits;
        this.maxHitsPerKey = maxHitsPerKey;
    }

    /// <summary>
    /// Merges per-slice results into a single <see cref="TopDocs"/> while re-applying the diversity
    /// constraint globally. Each per-slice collector may contain up to <c>numHits</c> results, but
    /// the same key can appear in multiple slices; <c>reduce</c> enforces <c>maxHitsPerKey</c>
    /// across all slices.
    /// </summary>
    public virtual TopDocs Reduce(ICollection<C> collectors)
    {
        long totalHits = 0;
        List<ScoreDocKey> allDocs = new List<ScoreDocKey>();
        foreach (C collector in collectors)
        {
            TopDocs topDocs = collector.GetTopDocs();
            totalHits += topDocs.TotalHits.Value;
            foreach (ScoreDoc sd in topDocs.ScoreDocs)
            {
                allDocs.Add((ScoreDocKey)sd);
            }
        }

        // Sort descending by score; break ties ascending by doc for determinism
        Collections.Sort(allDocs, WrapperUtils.Create<ScoreDocKey>((a, b) =>
        {
            int cmp = FloatUtils.Compare(b.Score, a.Score);
            return cmp != 0 ? cmp : a.Doc.CompareTo(b.Doc);
        }));
        // Greedy pick: take up to numHits while honouring maxHitsPerKey per key
        LongIntHashMap keyCounts = new LongIntHashMap();
        IList<ScoreDoc> result = new List<ScoreDoc>();
        foreach (ScoreDocKey sdk in allDocs)
        {
            int count = keyCounts.GetOrDefault(sdk.key, 0);
            if (count < maxHitsPerKey)
            {
                result.Add(sdk);
                keyCounts.Put(sdk.key, count + 1);
                if (result.Count == numHits)
                {
                    break;
                }
            }
        }

        return new TopDocs(new TotalHits(totalHits, TotalHitsRelation.EqualTo), result.ToArray());
    }

    public abstract C NewCollector();
}
