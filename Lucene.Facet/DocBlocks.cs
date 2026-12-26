using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Facet;

/// <summary>
/// The documents of an iterator, many at a time. Java asks for one after the other, and HotSpot makes one loop of the iterator, the values and the counting.
/// .NET calls each of them for every document.
/// </summary>
internal sealed class DocBlocks(DocIdSetIterator iterator, int maxDoc)
{
    // small enough for the documents and what belongs to them to stay in the nearest cache, with room for what FixedBitSet.IntoArray writes behind the last one
    private const int WindowSize = 1024, Room = WindowSize + 80;
    private readonly FixedBitSet window = new FixedBitSet(WindowSize);
    private readonly bool sparse = iterator.Cost < maxDoc / 64;

    /// <summary>
    /// The documents, in order.
    /// </summary>
    internal readonly int[] Docs = new int[Room];

    /// <summary>
    /// Goes on.
    /// </summary>
    /// <returns>how many of <see cref="Docs"/> are valid now, 0 at the end</returns>
    internal int Next()
    {
        int doc = iterator.DocID == -1 ? iterator.NextDoc() : iterator.DocID;
        if (doc == DocIdSetIterator.NoMoreDocs)
        {
            return 0;
        }

        int size = 0;
        if (sparse)
        {
            for (; doc != DocIdSetIterator.NoMoreDocs && size < WindowSize; doc = iterator.NextDoc())
            {
                Docs[size++] = doc;
            }

            return size;
        }

        iterator.IntoBitSet((int)Math.Min(DocIdSetIterator.NoMoreDocs, (long)doc + WindowSize), window, doc);
        size = window.IntoArray(0, WindowSize, doc, Docs);
        window.Clear();
        return size;
    }

    /// <summary>
    /// Counts the ordinals of all documents.
    /// </summary>
    /// <returns>false where not every document has a value. Then nothing is counted</returns>
    internal bool TryCount(NumericDocValues single, SortedNumericDocValues several, int[] counts)
    {
        if (single is { HasBulkRange: false })
        {
            return false;
        }

        long[] values = single == null ? null : new long[Room];
        int[] ordinals = [];
        for (int size = Next(); size > 0; size = Next())
        {
            if (single != null)
            {
                single.LongValues(size, Docs, values, 0);
                foreach (long ordinal in values.AsSpan(0, size))
                {
                    counts[(int)ordinal]++;
                }
            }
            else if (!Count(several.AllOrdinals(Docs.AsSpan(0, size), ref ordinals), ordinals, counts))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// The same for the ordinals of texts.
    /// </summary>
    internal bool TryCount(SortedDocValues single, SortedSetDocValues several, int[] counts)
    {
        var singleOrdinals = single?.GetOrdsAhead();
        if (single != null && singleOrdinals == null)
        {
            return false;
        }

        int[] ordinals = single == null ? [] : new int[Room];
        for (int size = Next(); size > 0; size = Next())
        {
            if (single != null)
            {
                singleOrdinals.Get<int>(Docs.AsSpan(0, size), ordinals);
                Count(size, ordinals, counts);
            }
            else if (!Count(several.AllOrdinals(Docs.AsSpan(0, size), ref ordinals), ordinals, counts))
            {
                return false;
            }
        }

        return true;
    }

    // -1 comes at the first call or never
    private static bool Count(int size, int[] ordinals, int[] counts)
    {
        if (size < 0)
        {
            return false;
        }

        foreach (int ordinal in ordinals.AsSpan(0, size))
        {
            counts[ordinal]++;
        }

        return true;
    }
}
