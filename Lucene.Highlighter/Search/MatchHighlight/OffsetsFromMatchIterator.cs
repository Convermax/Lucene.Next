namespace Lucene.Search.MatchHighlight;

/// <summary>
/// This strategy retrieves offsets directly from <see cref="IMatchesIterator"/>, if they are available,
/// otherwise it falls back to using <see cref="OffsetsFromPositions"/>.
/// </summary>
public sealed class OffsetsFromMatchIterator : IOffsetsRetrievalStrategy
{
    private readonly string field;
    private readonly OffsetsFromPositions noOffsetsFallback;

    public OffsetsFromMatchIterator(string field, OffsetsFromPositions noOffsetsFallback)
    {
        this.field = field;
        this.noOffsetsFallback = Objects.RequireNonNull(noOffsetsFallback);
    }

    public IList<OffsetRange> Get(IMatchesIterator matchesIterator, MatchRegionRetriever.IFieldValueProvider doc)
    {
        List<OffsetRange> positionRanges = new List<OffsetRange>();
        List<OffsetRange> offsetRanges = new List<OffsetRange>();
        while (matchesIterator.Next())
        {
            int fromPosition = matchesIterator.StartPosition;
            int toPosition = matchesIterator.EndPosition;
            if (fromPosition < 0 || toPosition < 0)
            {
                throw new IOException("Matches API returned negative positions for field: " + field);
            }

            positionRanges.Add(new OffsetRange(fromPosition, toPosition));

            if (offsetRanges != null)
            {
                int from = matchesIterator.StartOffset;
                int to = matchesIterator.EndOffset;
                if (from < 0 || to < 0)
                {
                    // At least one offset isn't available. Fallback to just positions.
                    offsetRanges = null;
                }
                else
                {
                    offsetRanges.Add(new OffsetRange(from, to));
                }
            }
        }

        // Use the fallback conversion from positions if not all offsets were available.
        if (offsetRanges == null)
        {
            return noOffsetsFallback.ConvertPositionsToOffsets(positionRanges, doc.GetValues(field));
        }
        else
        {
            return offsetRanges;
        }
    }
}
