using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// Base <c>FieldComparator</c> implementation that is used for all contexts.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class SimpleFieldComparator<T> : FieldComparator<T>, ILeafFieldComparator
{
    /// <summary>
    /// This method is called before collecting <c>context</c>.
    /// </summary>
    protected abstract void DoSetNextReader(LeafReaderContext context);
    public override ILeafFieldComparator GetLeafComparator(LeafReaderContext context)
    {
        DoSetNextReader(context);
        return this;
    }

    public virtual void SetScorer(Scorable scorer)
    {
    }

    public abstract void SetBottom(int slot);
    public abstract int CompareBottom(int doc);
    public abstract int CompareTop(int doc);
    public abstract void Copy(int slot, int doc);
}
