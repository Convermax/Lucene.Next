using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// Just counts the total number of hits. This is the collector behind <see cref="IndexSearcher.Count"/>.
/// When the <see cref="Weight"/> implements <see cref="Weight.Count"/>, this collector will skip collecting
/// segments.
/// </summary>
public class TotalHitCountCollector : ICollector
{
    private Weight weight;
    private int totalHits;
    /// <summary>
    /// Returns how many hits matched the search.
    /// </summary>
    public virtual int TotalHits => totalHits;

    public virtual ScoreMode ScoreMode => Search.ScoreMode.CompleteNoScores;

    public virtual void SetWeight(Weight weight)
    {
        this.weight = weight;
    }

    public virtual ILeafCollector GetLeafCollector(LeafReaderContext context)
    {
        if (CountWithoutCollecting(context))
        {
            throw new CollectionTerminatedException();
        }

        return CreateLeafCollector();
    }

    // Whether the query knew the number of hits in the segment. IndexSearcher asks here first, because an exception takes longer in .NET than the count
    internal bool CountWithoutCollecting(LeafReaderContext context)
    {
        int leafCount = weight == null ? -1 : weight.Count(context);
        if (leafCount == -1)
        {
            return false;
        }

        totalHits += leafCount;
        return true;
    }

    protected internal ILeafCollector CreateLeafCollector()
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
