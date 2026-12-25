using Lucene.Index;
using Lucene.Search;

namespace Lucene.Tests.Search;

public class DummyTotalHitCountCollector : ICollector
{
    private int totalHits;
    /// <summary>
    /// Constructor
    /// </summary>
    public DummyTotalHitCountCollector()
    {
    }

    /// <summary>
    /// Get the number of hits.
    /// </summary>
    public virtual int GetTotalHits()
    {
        return totalHits;
    }

    public virtual ScoreMode ScoreMode()
    {
        return Lucene.Search.ScoreMode.COMPLETE_NO_SCORES;
    }

    public virtual ILeafCollector GetLeafCollector(LeafReaderContext context)
    {
        return new AnonymousLeafCollector(this);
    }

    private sealed class AnonymousLeafCollector : ILeafCollector
    {
        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            this.pclass.totalHits++;
        }

        private readonly DummyTotalHitCountCollector pclass;
        public AnonymousLeafCollector(DummyTotalHitCountCollector pclass)
        {
            this.pclass = pclass;
        }
    }

    /// <summary>
    /// Create a collector manager.
    /// </summary>
    public static ICollectorManager<DummyTotalHitCountCollector, int> CreateManager()
    {
        return new AnonymousCollectorManager();
    }

    private sealed class AnonymousCollectorManager : ICollectorManager<DummyTotalHitCountCollector, int>
    {
        public DummyTotalHitCountCollector NewCollector()
        {
            return new DummyTotalHitCountCollector();
        }

        public int Reduce(ICollection<DummyTotalHitCountCollector> collectors)
        {
            int sum = 0;
            foreach (DummyTotalHitCountCollector coll in collectors)
            {
                sum += coll.totalHits;
            }

            return sum;
        }
    }
}
