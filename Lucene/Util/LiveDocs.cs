using Lucene.Search;

namespace Lucene.Util;

/// <summary>
/// <para>
/// Extension of <see cref="IBits"/> that provides efficient iteration over deleted documents.
/// </para>
/// <para>
/// This interface enables efficient sequential access to deleted documents, which is beneficial
/// when deletions are sparse (typically for low deletion rates). For sparse deletions, iterating
/// deleted documents directly in O(deletedDocs) time is much more efficient than scanning all
/// documents in O(maxDoc) time.
/// </para>
/// <para>
/// Implementations should provide optimal iteration strategies based on deletion density:
/// </para>
/// <list type="bullet">
/// <item><description>Sparse deletions: Use <see cref="SparseFixedBitSet"/> to store deleted docs, enabling
///       O(deletedDocs) iteration</description></item>
/// <item><description>Dense deletions: Use <see cref="FixedBitSet"/> to store live docs, maintaining current behavior</description></item>
/// </list>
/// <para>
/// A bulk <c>Bits.ApplyMask</c> is recommended, the default falls back to a per-bit loop.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public interface ILiveDocs : IBits
{
    /// <summary>
    /// <para>
    /// Returns an iterator over live document IDs.
    /// </para>
    /// <para>
    /// The returned iterator provides sequential access to all live documents in ascending order.
    /// The iteration complexity depends on the implementation:
    /// </para>
    /// <list type="bullet">
    /// <item><description>For sparse deletions: O(maxDoc) - may need to scan all documents</description></item>
    /// <item><description>For dense deletions: O(liveDocs) - only visits live documents</description></item>
    /// </list>
    /// <para>
    /// Callers can use <c>DocIdSetIterator.Cost</c> to determine the expected number of live
    /// documents.
    /// </para>
    /// </summary>
    /// <returns>an iterator over live document IDs</returns>
    DocIdSetIterator GetLiveDocsIterator();
    /// <summary>
    /// <para>
    /// Returns an iterator over deleted document IDs.
    /// </para>
    /// <para>
    /// The returned iterator provides sequential access to all deleted documents in ascending
    /// order. The iteration complexity depends on the implementation:
    /// </para>
    /// <list type="bullet">
    /// <item><description>For sparse deletions: O(deletedDocs) - only visits deleted documents</description></item>
    /// <item><description>For dense deletions: O(maxDoc) - may need to scan all documents</description></item>
    /// </list>
    /// <para>
    /// Callers can use <c>DocIdSetIterator.Cost</c> to determine if sparse iteration would be
    /// beneficial for their use case.
    /// </para>
    /// </summary>
    /// <returns>an iterator over deleted document IDs, or an empty iterator if no documents are deleted</returns>
    DocIdSetIterator GetDeletedDocsIterator();
    /// <summary>
    /// <para>
    /// Returns the number of deleted documents.
    /// </para>
    /// <para>
    /// This can be used to determine deletion density and choose appropriate algorithms.
    /// </para>
    /// </summary>
    /// <returns>the number of deleted documents in this segment</returns>
    int DeletedCount { get; }
}
