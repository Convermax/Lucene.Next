namespace Lucene.Search;

public abstract class AbstractDocIdSetIterator : DocIdSetIterator
{
    /// <summary>
    /// The current doc ID, initialized at -1.
    /// </summary>
    public int doc = -1;
    /// <summary>
    /// Sole constructor, invoked by sub-classes.
    /// </summary>
    protected AbstractDocIdSetIterator()
    {
    }

    public override int DocID()
    {
        return doc;
    }
}
