namespace Lucene.Search;

/// <summary>
/// Abstract implementation of a <see cref="DocIdSetIterator"/> that tracks the current doc ID.
/// Implementing <see cref="DocIdSetIterator"/> by extending either this class or <see cref="FilterDocIdSetIterator"/> is a good idea in order to reduce polymorphism of call sites to <see cref="DocIdSetIterator.DocID()"/>.
/// </summary>
public abstract class AbstractDocIdSetIterator : DocIdSetIterator
{
    /// <summary>
    /// The current doc ID, initialized at -1.
    /// </summary>
    protected internal int doc = -1;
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
