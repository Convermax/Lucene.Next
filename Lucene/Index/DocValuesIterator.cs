using Lucene.Search;

namespace Lucene.Index;

public abstract class DocValuesIterator : DocIdSetIterator
{
    /// <summary>
    /// <para>
    /// Advance the iterator to exactly <c>target</c> and return whether <c>target</c> has a value.
    /// <c>target</c> must be greater than or equal to the current doc ID and must be
    /// a valid doc ID, ie. ≥ 0 and &lt; <c>maxDoc</c>. After this method returns, <c>DocID()</c>
    /// returns <c>target</c>.
    /// </para>
    /// <para>
    /// Note: it is illegal to call <c>DocIdSetIterator.IntoBitSet</c> or <c>DocIdSetIterator.DocIDRunEnd()</c> when this method returns false.
    /// </para>
    /// </summary>
    public abstract bool AdvanceExact(int target);
}
