using Lucene.Search;

namespace Lucene.Index;

public abstract class DocValuesIterator : DocIdSetIterator
{
    /// <summary>
    /// Advance the iterator to exactly {@code target} and return whether {@code target} has a value.
    /// {@code target} must be greater than or equal to the current {@link #docID() doc ID} and must be
    /// a valid doc ID, ie. &ge; 0 and &lt; {@code maxDoc}. After this method returns, {@link #docID()}
    /// returns {@code target}.
    ///
    /// <p>Note: it is illegal to call {@link DocIdSetIterator#intoBitSet} or {@link
    /// DocIdSetIterator#docIDRunEnd()} when this method returns false.
    /// </summary>
    public abstract bool AdvanceExact(int target);
}
