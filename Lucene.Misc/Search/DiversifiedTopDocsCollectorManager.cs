using J2N;
using Lucene.Internal.Hppc;
using Lucene.Search;
using static Lucene.Misc.Search.DiversifiedTopDocsCollector;

namespace Lucene.Misc.Search;

public abstract class DiversifiedTopDocsCollectorManager<C> : CollectorManager<C, TopDocs>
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
    /// Merges per-slice results into a single {@link TopDocs} while re-applying the diversity
    /// constraint globally. Each per-slice collector may contain up to {@code numHits} results, but
    /// the same key can appear in multiple slices; {@code reduce} enforces {@code maxHitsPerKey}
    /// across all slices.
    /// </summary>
    public virtual TopDocs Reduce(ICollection<C> collectors)
    {
        long totalHits = 0;
        List<ScoreDocKey> allDocs = new List<ScoreDocKey>();
        foreach (C collector in collectors)
        {
            TopDocs topDocs = collector.TopDocs();
            totalHits += topDocs.totalHits.value;
            foreach (ScoreDoc sd in topDocs.scoreDocs)
            {
                allDocs.Add((ScoreDocKey)(sd));
            }
        }

        // Sort descending by score; break ties ascending by doc for determinism
        Collections.Sort(allDocs, WrapperUtils.Create<ScoreDocKey>((a, b) =>
        {
            int cmp = FloatUtils.Compare(b.score, a.score);
            return cmp != 0 ? cmp : a.doc.CompareTo(b.doc);
        }));
        // Greedy pick: take up to numHits while honouring maxHitsPerKey per key
        LongIntHashMap keyCounts = new LongIntHashMap();
        IList<ScoreDoc> result = new List<ScoreDoc>();
        foreach (ScoreDocKey sdk in allDocs)
        {
            if (Asserts.Enabled && !(sdk.key != null))
                throw new InvalidOperationException("sdk.key!=null");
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

        return new TopDocs(new TotalHits(totalHits, TotalHits.Relation.EQUAL_TO), result.ToArray());
    }

    public abstract C NewCollector();
}
