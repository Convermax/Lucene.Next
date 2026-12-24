using Lucene.Index;

namespace Lucene.Search;

public class TotalHitCountCollector : Collector
{
    private Weight weight;
    private int totalHits;
    /// <summary>
    /// Returns how many hits matched the search.
    /// </summary>
    public virtual int GetTotalHits()
    {
        return totalHits;
    }

    public virtual ScoreMode ScoreMode()
    {
        return Search.ScoreMode.COMPLETE_NO_SCORES;
    }

    public virtual void SetWeight(Weight weight)
    {
        this.weight = weight;
    }

    public virtual LeafCollector GetLeafCollector(LeafReaderContext context)
    {
        int leafCount = weight == null ? -1 : weight.Count(context);
        if (leafCount != -1)
        {
            totalHits += leafCount;
            throw new CollectionTerminatedException();
        }

        return CreateLeafCollector();
    }

    protected LeafCollector CreateLeafCollector()
    {
        return new AnonymousLeafCollector(this);
    }

    private sealed class AnonymousLeafCollector : LeafCollector
    {
        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            this.pclass.totalHits++;
        }

        public void Collect(DocIdStream stream)
        {
            this.pclass.totalHits += stream.Count();
        }

        private readonly TotalHitCountCollector pclass;
        public AnonymousLeafCollector(TotalHitCountCollector pclass)
        {
            this.pclass = pclass;
        }
    }
}
