using Lucene.Search;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// Accumulator for documents that have a value for a field. This is optimized for the case that all
/// documents have a value.
/// </summary>
public sealed class DocsWithFieldSet : DocIdSet
{
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(DocsWithFieldSet));
    private FixedBitSet set;
    private int cardinality = 0;
    private int lastDocId = -1;
    /// <summary>
    /// Creates an empty DocsWithFieldSet.
    /// </summary>
    public DocsWithFieldSet()
    {
    }

    /// <summary>
    /// Add a document to the set
    /// </summary>
    /// <param name = "docID">– document ID to be added</param>
    public void Add(int docID)
    {
        if (docID <= lastDocId)
        {
            throw new ArgumentException("Out of order doc ids: last=" + lastDocId + ", next=" + docID);
        }

        if (set != null)
        {
            set = FixedBitSet.EnsureCapacity(set, docID);
            set.Set(docID);
        }
        else if (docID != cardinality)
        {
            // migrate to a sparse encoding using a bit set
            set = new FixedBitSet(docID + 1);
            set.Set(0, cardinality);
            set.Set(docID);
        }

        lastDocId = docID;
        cardinality++;
    }

    /// <summary>
    /// Add a contiguous range of document IDs to the set.
    /// </summary>
    /// <param name = "from">first document ID (inclusive)</param>
    /// <param name = "toExclusive">one past the last document ID (exclusive)</param>
    public void AddRange(int from, int toExclusive)
    {
        if (from >= toExclusive)
        {
            if (from > toExclusive)
            {
                throw new ArgumentException("from=" + from + " must be <= toExclusive=" + toExclusive);
            }

            return;
        }

        if (from <= lastDocId)
        {
            throw new ArgumentException("Out of order doc ids: last=" + lastDocId + ", next=" + from);
        }

        int count = toExclusive - from;
        if (set != null)
        {
            set = FixedBitSet.EnsureCapacity(set, toExclusive - 1);
            set.Set(from, toExclusive);
        }
        else if (from != cardinality)
        {
            // migrate to a sparse encoding using a bit set
            set = new FixedBitSet(toExclusive);
            set.Set(0, cardinality);
            set.Set(from, toExclusive);
        }

        lastDocId = toExclusive - 1;
        cardinality += count;
    }

    public override long RamBytesUsed()
    {
        return BASE_RAM_BYTES_USED + (set == null ? 0 : set.RamBytesUsed());
    }

    public override DocIdSetIterator GetEnumerator()
    {
        return set != null ? new BitSetIterator(set, cardinality) : DocIdSetIterator.All(cardinality);
    }

    /// <summary>
    /// Return the number of documents of this set.
    /// </summary>
    public int Cardinality()
    {
        return cardinality;
    }
}
