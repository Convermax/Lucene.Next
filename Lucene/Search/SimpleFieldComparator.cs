using Lucene.Index;

namespace Lucene.Search;

public abstract class SimpleFieldComparator<T> : FieldComparator<T>, LeafFieldComparator
{
    /// <summary>
    /// This method is called before collecting <code>context</code>.
    /// </summary>
    protected abstract void DoSetNextReader(LeafReaderContext context);
    public override LeafFieldComparator GetLeafComparator(LeafReaderContext context)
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
