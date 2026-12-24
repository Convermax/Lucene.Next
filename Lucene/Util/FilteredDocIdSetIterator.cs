using Lucene.Search;

namespace Lucene.Util;

/// <summary>
/// <para>
/// <see cref="DocIdSetIterator"/> that returns documents matching a predicate by scanning all document
/// positions.
/// </para>
/// <para>
/// This generic iterator can be used to iterate either live or deleted documents based on a
/// predicate function. Iteration has O(maxDoc) complexity since it must scan all document positions.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
internal sealed class FilteredDocIdSetIterator : DocIdSetIterator
{
    private readonly int maxDoc;
    private readonly int cost;
    private readonly Func<int, bool> predicate;
    private int doc = -1;
    /// <summary>
    /// Creates a filtered iterator over documents.
    /// </summary>
    /// <param name="maxDoc">the maximum document ID (exclusive)</param>
    /// <param name="cost">the expected number of documents to return</param>
    /// <param name="predicate">predicate to test each document ID; returns <c>true</c> if document should be
    ///     included in iteration</param>
    internal FilteredDocIdSetIterator(int maxDoc, int cost, Func<int, bool> predicate)
    {
        this.maxDoc = maxDoc;
        this.cost = cost;
        this.predicate = predicate;
    }

    public override int DocID()
    {
        return doc;
    }

    public override int NextDoc()
    {
        return Advance(doc + 1);
    }

    public override int Advance(int target)
    {
        if (target >= maxDoc)
        {
            doc = NO_MORE_DOCS;
            return doc;
        }

        doc = target;
        while (doc < maxDoc)
        {
            if (predicate(doc))
            {
                return doc;
            }

            doc++;
        }

        doc = NO_MORE_DOCS;
        return doc;
    }

    public override long Cost()
    {
        return cost;
    }
}
