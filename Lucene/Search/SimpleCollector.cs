using Lucene.Index;

namespace Lucene.Search;

public abstract class SimpleCollector : Collector, LeafCollector
{
    public LeafCollector GetLeafCollector(LeafReaderContext context)
    {
        DoSetNextReader(context);
        return this;
    }

    /// <summary>
    /// This method is called before collecting <code>context</code>.
    /// </summary>
    protected virtual void DoSetNextReader(LeafReaderContext context)
    {
    }

    public virtual void SetScorer(Scorable scorer)
    {
    }

    public abstract void Collect(int doc);
    public abstract Lucene.Search.ScoreMode ScoreMode();
}
