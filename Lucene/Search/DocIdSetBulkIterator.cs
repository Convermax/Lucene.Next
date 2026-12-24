using Lucene.Util;

namespace Lucene.Search;

public abstract class DocIdSetBulkIterator
{
    /// <summary>
    /// Sole constructor, invoked by sub-classes.
    /// </summary>
    protected DocIdSetBulkIterator()
    {
    }

    /// <summary>
    /// Iterate over documents contained in this iterator and call {@link LeafCollector#collect} on
    /// them.
    /// </summary>
    public abstract void Iterate(LeafCollector collector, Bits acceptDocs, int min, int max);
}
