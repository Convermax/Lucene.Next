using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;

namespace Lucene.Search.MatchHighlight;

/// <summary>
/// <para>
/// This strategy works for fields where we know the match occurred but there are no known positions
/// or offsets.
/// </para>
/// <para>
/// We re-analyze field values and return offset ranges for entire values (not individual tokens).
/// Re-analysis is required because analyzer may return an unknown offset gap.
/// </para>
/// </summary>
public sealed class OffsetsFromValues : IOffsetsRetrievalStrategy
{
    private readonly string field;
    private readonly Analyzer analyzer;

    public OffsetsFromValues(string field, Analyzer analyzer)
    {
        this.field = field;
        this.analyzer = analyzer;
    }

    public IList<OffsetRange> Get(IMatchesIterator matchesIterator, MatchRegionRetriever.IFieldValueProvider doc)
    {
        IList<string> values = doc.GetValues(field);

        List<OffsetRange> ranges = new List<OffsetRange>();
        int valueOffset = 0;
        foreach (string charSequence in values)
        {
            string value = charSequence.ToString();

            TokenStream ts = analyzer.GetTokenStream(field, value);
            IOffsetAttribute offsetAttr = ts.GetAttribute<IOffsetAttribute>();
            ts.Reset();
            int startOffset = valueOffset;
            while (ts.IncrementToken())
            {
                // Go through all tokens to increment offset attribute properly.
            }

            ts.End();
            valueOffset += offsetAttr.EndOffset;
            ranges.Add(new OffsetRange(startOffset, valueOffset));
            valueOffset += analyzer.GetOffsetGap(field);
            ts.Dispose();
        }

        return ranges;
    }
}
