using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// A DocIdSet contains a set of doc ids. Implementing classes must only implement <c>GetEnumerator</c>
/// to provide access to the set.
/// </summary>
public abstract class DocIdSet : IAccountable
{
    /// <summary>
    /// An empty <c>DocIdSet</c> instance
    /// </summary>
    public static readonly DocIdSet Empty = new AnonymousDocIdSet();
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
    /// Provides a <see cref="DocIdSetIterator"/> to access the set. This implementation can return <c>null</c> if there are no docs that match.
    /// </summary>
    public abstract DocIdSetIterator GetEnumerator();
    public abstract long RamBytesUsed();
}
