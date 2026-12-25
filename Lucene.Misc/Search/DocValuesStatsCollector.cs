using Lucene.Index;
using Lucene.Search;

namespace Lucene.Misc.Search;

/// <summary>
/// A <c>Collector</c> which computes statistics for a DocValues field.
/// </summary>
public class DocValuesStatsCollector : ICollector
{
    private readonly IDocValuesStats stats;
    /// <summary>
    /// Creates a collector to compute statistics for a DocValues field using the given <c>stats</c>.
    /// </summary>
    public DocValuesStatsCollector(IDocValuesStats stats)
    {
        this.stats = stats;
    }

    public virtual ILeafCollector GetLeafCollector(LeafReaderContext context)
    {
        bool shouldProcess = stats.Init(context);
        if (!shouldProcess)
        {
            // Stats cannot be computed for this segment, therefore consider all matching documents as a
            // 'miss'.
            return new AnonymousLeafCollector(this);
        }

        return new AnonymousLeafCollector1(this);
    }

    private sealed class AnonymousLeafCollector : ILeafCollector
    {
        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            this.pclass.// All matching documents in this reader are missing a value
            stats.AddMissing();
        }

        private readonly DocValuesStatsCollector pclass;
        public AnonymousLeafCollector(DocValuesStatsCollector pclass)
        {
            this.pclass = pclass;
        }
    }

    private sealed class AnonymousLeafCollector1 : ILeafCollector
    {
        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            this.pclass.stats.Accumulate(doc);
        }

        private readonly DocValuesStatsCollector pclass;
        public AnonymousLeafCollector1(DocValuesStatsCollector pclass)
        {
            this.pclass = pclass;
        }
    }

    public virtual ScoreMode ScoreMode()
    {
        return Lucene.Search.ScoreMode.COMPLETE_NO_SCORES;
    }

    /// <summary>
    /// Returns the statistics computed by this collector.
    /// </summary>
    internal virtual IDocValuesStats GetStats()
    {
        return stats;
    }
}
