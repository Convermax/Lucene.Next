using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.MatchHighlight;

/// <summary>
/// <para>
/// This strategy works for fields where we know the match occurred but there are no known positions
/// or offsets.
/// </para>
/// <para>
/// We re-analyze field values and return offset ranges for returned tokens that are also returned
/// by the query's term collector.
/// </para>
/// </summary>
public sealed class OffsetsFromTokens : IOffsetsRetrievalStrategy
{
    private readonly string field;
    private readonly Analyzer analyzer;

    public OffsetsFromTokens(string field, Analyzer analyzer)
    {
        this.field = field;
        this.analyzer = analyzer;
    }

    public IList<OffsetRange> Get(IMatchesIterator matchesIterator, MatchRegionRetriever.IFieldValueProvider doc)
    {
        IList<string> values = doc.GetValues(field);

        HashSet<BytesRef> matchTerms = new HashSet<BytesRef>();
        while (matchesIterator.Next())
        {
            Query q = matchesIterator.Query;
            q.Visit(new AnonymousQueryVisitor(this, matchTerms));
        }

        List<OffsetRange> ranges = new List<OffsetRange>();
        int valueOffset = 0;
        for (int valueIndex = 0, max = values.Count; valueIndex < max; valueIndex++)
        {
            string value = values[valueIndex];

            TokenStream ts = analyzer.GetTokenStream(field, value);
            IOffsetAttribute offsetAttr = ts.GetAttribute<IOffsetAttribute>();
            ITermToBytesRefAttribute termAttr = ts.GetAttribute<ITermToBytesRefAttribute>();
            ts.Reset();
            while (ts.IncrementToken())
            {
                if (matchTerms.Contains(termAttr.BytesRef))
                {
                    int startOffset = valueOffset + offsetAttr.StartOffset;
                    int endOffset = valueOffset + offsetAttr.EndOffset;
                    ranges.Add(new OffsetRange(startOffset, endOffset));
                }
            }

            ts.End();
            valueOffset += offsetAttr.EndOffset + analyzer.GetOffsetGap(field);
            ts.Dispose();
        }

        return ranges;
    }

    private sealed class AnonymousQueryVisitor(OffsetsFromTokens pclass, HashSet<BytesRef> matchTerms) : QueryVisitor
    {
        public override void ConsumeTerms(Query query, params Term[] terms)
        {
            foreach (Term t in terms)
            {
                if (pclass.field.Equals(t.Field))
                {
                    matchTerms.Add(t.Bytes);
                }
            }
        }
    }
}
