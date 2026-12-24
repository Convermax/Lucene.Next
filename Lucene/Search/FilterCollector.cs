using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// <c>Collector</c> delegator.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class FilterCollector : Collector
{
    internal readonly Collector @in;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public FilterCollector(Collector @in)
    {
        this.@in = @in;
    }

    public virtual LeafCollector GetLeafCollector(LeafReaderContext context)
    {
        return @in.GetLeafCollector(context);
    }

    public virtual void SetWeight(Weight weight)
    {
        @in.SetWeight(weight);
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(" + @in + ")";
    }

    public virtual ScoreMode ScoreMode()
    {
        return @in.ScoreMode();
    }
}
