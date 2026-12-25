using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// Base <c>Collector</c> implementation that is used to collect all contexts.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class SimpleCollector : ICollector, ILeafCollector
{
    public ILeafCollector GetLeafCollector(LeafReaderContext context)
    {
        DoSetNextReader(context);
        return this;
    }

    /// <summary>
    /// This method is called before collecting <c>context</c>.
    /// </summary>
    protected virtual void DoSetNextReader(LeafReaderContext context)
    {
    }

    public virtual void SetScorer(Scorable scorer)
    {
    }

    public abstract void Collect(int doc);
    public abstract ScoreMode ScoreMode { get; }
}
