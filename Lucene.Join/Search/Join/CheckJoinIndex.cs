using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Join;

/// <summary>
/// Utility class to check a block join index.
/// </summary>
public class CheckJoinIndex
{
    private CheckJoinIndex()
    {
    }

    /// <summary>
    /// Check that the given index is good to use for block joins.
    /// </summary>
    /// <exception cref="InvalidOperationException">if the index does not have an appropriate structure</exception>
    public static void Check(IndexReader reader, IBitSetProducer parentsFilter)
    {
        foreach (LeafReaderContext context in reader.Leaves)
        {
            if (context.Reader.MaxDoc == 0)
            {
                continue;
            }

            BitSet parents = parentsFilter.GetBitSet(context);
            if (parents == null || parents.Cardinality() == 0)
            {
                throw new InvalidOperationException("Every segment should have at least one parent, but " + context.Reader + " does not have any");
            }

            if (parents.Get(context.Reader.MaxDoc - 1) == false)
            {
                throw new InvalidOperationException("The last document of a segment must always be a parent, but " + context.Reader + " has a child as a last doc");
            }

            IBits liveDocs = context.Reader.LiveDocs;
            if (liveDocs != null)
            {
                int prevParentDoc = -1;
                DocIdSetIterator it = new BitSetIterator(parents, 0L);
                for (int parentDoc = it.NextDoc(); parentDoc != DocIdSetIterator.NoMoreDocs; parentDoc = it.NextDoc())
                {
                    bool parentIsLive = liveDocs.Get(parentDoc);
                    for (int child = prevParentDoc + 1; child != parentDoc; child++)
                    {
                        bool childIsLive = liveDocs.Get(child);
                        if (parentIsLive != childIsLive)
                        {
                            if (parentIsLive)
                            {
                                throw new InvalidOperationException("Parent doc " + parentDoc + " of segment " + context.Reader + " is live but has a deleted child document " + child);
                            }
                            else
                            {
                                throw new InvalidOperationException("Parent doc " + parentDoc + " of segment " + context.Reader + " is deleted but has a live child document " + child);
                            }
                        }
                    }

                    prevParentDoc = parentDoc;
                }
            }
        }
    }
}
