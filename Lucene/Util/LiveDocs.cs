using Lucene.Search;

namespace Lucene.Util;
public interface LiveDocs : Bits
{
    /// <summary>
    /// Returns an iterator over live document IDs.
    /// 
    /// <p>The returned iterator provides sequential access to all live documents in ascending order.
    /// The iteration complexity depends on the implementation:
    /// 
    /// <ul>
    ///   <li>For sparse deletions: O(maxDoc) - may need to scan all documents
    ///   <li>For dense deletions: O(liveDocs) - only visits live documents
    /// </ul>
    /// 
    /// <p>Callers can use {@link DocIdSetIterator#cost()} to determine the expected number of live
    /// documents.
    /// </summary>
    /// <returns>an iterator over live document IDs</returns>
    DocIdSetIterator LiveDocsIterator();
    /// <summary>
    /// Returns an iterator over deleted document IDs.
    /// 
    /// <p>The returned iterator provides sequential access to all deleted documents in ascending
    /// order. The iteration complexity depends on the implementation:
    /// 
    /// <ul>
    ///   <li>For sparse deletions: O(deletedDocs) - only visits deleted documents
    ///   <li>For dense deletions: O(maxDoc) - may need to scan all documents
    /// </ul>
    /// 
    /// <p>Callers can use {@link DocIdSetIterator#cost()} to determine if sparse iteration would be
    /// beneficial for their use case.
    /// </summary>
    /// <returns>an iterator over deleted document IDs, or an empty iterator if no documents are deleted</returns>
    DocIdSetIterator DeletedDocsIterator();
    /// <summary>
    /// Returns the number of deleted documents.
    /// 
    /// <p>This can be used to determine deletion density and choose appropriate algorithms.
    /// </summary>
    /// <returns>the number of deleted documents in this segment</returns>
    int DeletedCount();
}