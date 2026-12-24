using Lucene.Util;

namespace Lucene.Search;

public abstract class DocIdSet : Accountable
{
    /// <summary>
    /// An empty {@code DocIdSet} instance
    /// </summary>
    public static readonly DocIdSet EMPTY = new AnonymousDocIdSet();
    private sealed class AnonymousDocIdSet : DocIdSet
    {
        public override DocIdSetIterator GetEnumerator()
        {
            return DocIdSetIterator.Empty();
        }

        public override long RamBytesUsed()
        {
            return 0L;
        }
    }

    /// <summary>
    /// Provides a {@link DocIdSetIterator} to access the set. This implementation can return <code>
    /// null</code> if there are no docs that match.
    /// </summary>
    public abstract DocIdSetIterator GetEnumerator();
    public abstract long RamBytesUsed();
}
