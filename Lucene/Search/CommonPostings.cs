using BlockPostingsEnum = Lucene.Codecs.Lucene104.Lucene104PostingsReader.BlockPostingsEnum;
using Lucene.Codecs.Lucene104;

namespace Lucene.Search;

/// <summary>
/// The documents that several lists of postings have in common, many at a time: those between the current document and the end of the first block that
/// ends. In Java each step goes through all of the lists, and asks each to search its block.
/// </summary>
internal sealed class CommonPostings
{
    // as much as FixedBitSet.IntoArray writes at once behind the end of a block
    private static readonly int Room = Lucene104PostingsFormat.BlockSize + 80;

    private readonly BlockPostingsEnum[] postings;
    private readonly int[] docs = new int[Room], places = new int[Room];
    // for each of the postings where in its block the documents are
    private readonly int[][] indexes;
    private int[] scratch;
    private int size, next;

    private CommonPostings(BlockPostingsEnum[] postings)
    {
        this.postings = postings;
        indexes = new int[postings.Length][];
        for (int i = 0; i < indexes.Length; i++)
        {
            indexes[i] = new int[Room];
        }
    }

    /// <summary>
    /// The postings, the one with the fewest documents first, or <c>null</c> if there are other iterators among them or none has a whole block.
    /// </summary>
    internal static CommonPostings Create(IList<DocIdSetIterator> iterators)
    {
        if (iterators[0].Cost < Lucene104PostingsFormat.BlockSize)
        {
            return null;
        }

        var postings = new BlockPostingsEnum[iterators.Count];
        for (int i = 0; i < postings.Length; i++)
        {
            if (iterators[i] is not BlockPostingsEnum blocks)
            {
                return null;
            }

            postings[i] = blocks;
        }

        return new CommonPostings(postings);
    }

    /// <summary>
    /// The last document up to which all that are in common are known.
    /// </summary>
    internal int KnownUpTo { get; private set; } = -1;

    /// <summary>
    /// Goes to the first one that is not before <c>target</c>, if it is known.
    /// </summary>
    /// <returns>the document, -1 if it is not known</returns>
    internal int Advance(int target)
    {
        while (next < size && docs[next] < target)
        {
            next++;
        }

        if (next == size)
        {
            return -1;
        }

        int at = next++, doc = docs[at];
        for (int i = 0; i < postings.Length; i++)
        {
            postings[i].Place(doc, indexes[i][at]);
        }

        return doc;
    }

    /// <summary>
    /// Looks for those that follow. All the postings have to be at this document.
    /// </summary>
    internal void LookAhead(int doc)
    {
        size = next = 0;
        KnownUpTo = doc;
        if (doc == DocIdSetIterator.NoMoreDocs)
        {
            return;
        }

        int last = DocIdSetIterator.NoMoreDocs;
        foreach (BlockPostingsEnum each in postings)
        {
            last = Math.Min(last, each.LastOfBlock);
        }

        KnownUpTo = last;
        int[] candidates = scratch ??= new int[Room];
        int offset = postings[0].RestOfBlock(last, ref candidates, out int start, out int end);
        if (start == end)
        {
            return;
        }

        int found = postings[1].IntersectBlock(candidates, start, end, places, indexes[1]);
        int[] first = indexes[0];
        for (int i = 0; i < found; i++)
        {
            int place = places[i];
            docs[i] = candidates[place];
            first[i] = place + offset;
        }

        for (int other = 2; other < postings.Length && found > 0; other++)
        {
            found = postings[other].IntersectBlock(docs, 0, found, places, indexes[other]);
            Keep(docs, found);
            for (int i = 0; i < other; i++)
            {
                Keep(indexes[i], found);
            }
        }

        size = found;
    }

    private void Keep(int[] numbers, int count)
    {
        for (int i = 0; i < count; i++)
        {
            numbers[i] = numbers[places[i]];
        }
    }
}
