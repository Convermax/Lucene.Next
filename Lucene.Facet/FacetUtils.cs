using Lucene.Search;
using Lucene.Util;

namespace Lucene.Facet;

/// <summary>
/// Utility class with a single method for getting a DocIdSetIterator that skips deleted docs
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class FacetUtils
{
    /// <summary>
    /// Do not instantiate this class
    /// </summary>
    private FacetUtils()
    {
    }

    /// <summary>
    /// <para>
    /// Wrap the given DocIdSetIterator and liveDocs into another DocIdSetIterator that returns
    /// non-deleted documents during iteration. This is useful for computing facet counts on match-all
    /// style queries that need to exclude deleted documents.
    /// </para>
    /// <para>
    /// <see cref="Lucene.Search.ConjunctionUtils"/> could be better home for this method if we
    /// can identify use cases outside facets module.
    /// </para>
    /// <para>
    /// Making this class pkg-private unfortunately limits the visibility of this method to <see cref="Lucene.Facet.SortedSet.SortedSetDocValuesFacetCounts"/> and <see cref="Lucene.Facet.SortedSet.ConcurrentSortedSetDocValuesFacetCounts"/> classes as Java does
    /// not allow pkg-private classes to be visible to sub-packages.
    /// </para>
    /// </summary>
    /// <param name="it"><see cref="DocIdSetIterator"/> being wrapped</param>
    /// <param name="liveDocs"><see cref="IBits"/> containing set bits for non-deleted docs</param>
    /// <returns>wrapped iterator</returns>
    public static DocIdSetIterator LiveDocsDISI(DocIdSetIterator it, IBits liveDocs)
    {
        return new AnonymousFilterDocIdSetIterator(it, liveDocs);
    }

    private sealed class AnonymousFilterDocIdSetIterator(DocIdSetIterator it, IBits liveDocs) : FilterDocIdSetIterator(it)
    {
        private int DoNext(int doc)
        {
            if (Asserts.Enabled && !(doc == it.DocID))
                throw new InvalidOperationException("doc==it.DocID");
            // Find next document that is not deleted until we exhaust all documents
            while (doc != NoMoreDocs && liveDocs.Get(doc) == false)
            {
                doc = it.NextDoc();
            }

            return doc;
        }

        public override int NextDoc()
        {
            return DoNext(it.NextDoc());
        }

        public override int Advance(int target)
        {
            return DoNext(it.Advance(target));
        }
    }
}
