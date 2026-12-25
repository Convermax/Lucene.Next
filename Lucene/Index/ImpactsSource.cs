namespace Lucene.Index;

/// <summary>
/// Source of <see cref="Impacts"/>.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public interface IImpactsSource
{
    /// <summary>
    /// Shallow-advance to <c>target</c>. This is cheaper than calling <see cref="Lucene.Search.DocIdSetIterator.Advance(int)"/> and allows further calls to <c>GetImpacts()</c> to ignore doc
    /// IDs that are less than <c>target</c> in order to get more precise information about impacts.
    /// This method may not be called on targets that are less than the current <see cref="Lucene.Search.DocIdSetIterator.DocID()"/>. After this method has been called, <see cref="Lucene.Search.DocIdSetIterator.NextDoc()"/> may not be called if the current doc ID is less than <c>target - 1</c> and <see cref="Lucene.Search.DocIdSetIterator.Advance(int)"/> may not be called on targets that are less than
    /// <c>target</c>.
    /// </summary>
    void AdvanceShallow(int target);
    /// <summary>
    /// Get information about upcoming impacts for doc ids that are greater than or equal to the
    /// maximum of <see cref="Lucene.Search.DocIdSetIterator.DocID()"/> and the last target that was passed to <c>AdvanceShallow(int)</c>. This method may not be called on an unpositioned iterator on which
    /// <c>AdvanceShallow(int)</c> has never been called. NOTE: advancing this iterator may
    /// invalidate the returned impacts, so they should not be used after the iterator has been
    /// advanced.
    /// </summary>
    Impacts GetImpacts();
}
