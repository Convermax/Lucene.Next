using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;

namespace Lucene.Search.MatchHighlight;

/// <summary>
/// <para>
/// This strategy applies to fields with stored positions but no offsets. We re-analyze the field's
/// value to find out offsets of match positions.
/// </para>
/// <para>
/// Note that this may fail if index data (positions stored in the index) is out of sync with the
/// field values or the analyzer. This strategy assumes it'll never happen.
/// </para>
/// </summary>
public sealed class OffsetsFromPositions : IOffsetsRetrievalStrategy
{
    private readonly string field;
    private readonly Analyzer analyzer;

    public OffsetsFromPositions(string field, Analyzer analyzer)
    {
        this.field = field;
        this.analyzer = analyzer;
    }

    public IList<OffsetRange> Get(IMatchesIterator matchesIterator, MatchRegionRetriever.IFieldValueProvider doc)
    {
        List<OffsetRange> positionRanges = new List<OffsetRange>();
        while (matchesIterator.Next())
        {
            int from = matchesIterator.StartPosition;
            int to = matchesIterator.EndPosition;
            if (from < 0 || to < 0)
            {
                throw new IOException("Matches API returned negative positions for field: " + field);
            }

            positionRanges.Add(new OffsetRange(from, to));
        }

        // Convert from positions to offsets.
        return ConvertPositionsToOffsets(positionRanges, doc.GetValues(field));
    }

    internal IList<OffsetRange> ConvertPositionsToOffsets(List<OffsetRange> positionRanges, IList<string> values)
    {
        if (positionRanges.IsEmpty())
        {
            return positionRanges;
        }

        // If values are not stored, there is nothing to highlight...
        if (values.IsEmpty())
        {
            return ListUtils.Of<OffsetRange>();
        }

        List<PositionSpan> spans = new List<PositionSpan>();
        int minPosition = int.MaxValue;
        int maxPosition = int.MinValue;
        foreach (OffsetRange range in positionRanges)
        {
            spans.Add(new PositionSpan(range.From, range.To));
            minPosition = Math.Min(minPosition, range.From);
            maxPosition = Math.Max(maxPosition, range.To);
        }

        PositionSpan[] spansTable = spans.ToArray();
        int spanCount = spansTable.Length;
        int position = -1;
        int valueOffset = 0;
        for (int valueIndex = 0, max = values.Count; valueIndex < max; valueIndex++)
        {
            string value = values[valueIndex];
            bool lastValue = valueIndex + 1 == max;

            TokenStream ts = analyzer.GetTokenStream(field, value);
            IOffsetAttribute offsetAttr = ts.GetAttribute<IOffsetAttribute>();
            IPositionIncrementAttribute posAttr = ts.GetAttribute<IPositionIncrementAttribute>();
            ts.Reset();
            while (ts.IncrementToken())
            {
                position += posAttr.PositionIncrement;

                if (position >= minPosition)
                {
                    // Correct left and right offsets for each span this position applies to.
                    int startOffset = valueOffset + offsetAttr.StartOffset;
                    int endOffset = valueOffset + offsetAttr.EndOffset;

                    int j = 0;
                    for (int i = 0; i < spanCount; i++)
                    {
                        PositionSpan span = spansTable[j] = spansTable[i];
                        if (position >= span.From)
                        {
                            if (position <= span.To)
                            {
                                span.LeftOffset = Math.Min(span.LeftOffset, startOffset);
                                span.RightOffset = Math.Max(span.RightOffset, endOffset);
                            }
                            else
                            {
                                // this span can't intersect with any following position
                                // so omit it by skipping j++.
                                continue;
                            }
                        }

                        j++;
                    }

                    spanCount = j;

                    // Only short-circuit if we're on the last value (which should be the common
                    // case since most fields would only have a single value anyway). We need
                    // to make sure of this because otherwise offsetAttr would have incorrect value.
                    if (position > maxPosition && lastValue)
                    {
                        break;
                    }
                }
            }

            ts.End();
            position += posAttr.PositionIncrement + analyzer.GetPositionIncrementGap(field);
            valueOffset += offsetAttr.EndOffset + analyzer.GetOffsetGap(field);
            ts.Dispose();
        }

        List<OffsetRange> converted = new List<OffsetRange>(spans.Count);
        foreach (PositionSpan span in spans)
        {
            if (span.LeftOffset == int.MaxValue || span.RightOffset == int.MinValue)
            {
                throw new Exception("One of the offsets missing for position range: " + span);
            }

            converted.Add(new OffsetRange(span.LeftOffset, span.RightOffset));
        }

        return converted;
    }

    private sealed class PositionSpan(int from, int to) : OffsetRange(from, to)
    {
        public int LeftOffset = int.MaxValue;
        public int RightOffset = int.MinValue;

        public override string ToString()
        {
            return "[from=" + From + ", to=" + To + ", L: " + LeftOffset + ", R: " + RightOffset + ']';
        }
    }
}
