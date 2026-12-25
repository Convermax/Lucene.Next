using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Bulk iterator over a <see cref="DocIdSetIterator"/>.
/// </summary>
public abstract class DocIdSetBulkIterator
{
    /// <summary>
    /// Sole constructor, invoked by sub-classes.
    /// </summary>
    protected DocIdSetBulkIterator()
    {
    }

    /// <summary>
    /// Iterate over documents contained in this iterator and call <c>LeafCollector.Collect</c> on
    /// them.
    /// </summary>
    public abstract void Iterate(ILeafCollector collector, IBits acceptDocs, int min, int max);
}
