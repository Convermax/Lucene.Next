using Lucene.Analysis;
using Lucene.Documents;

namespace Lucene.Search.MatchHighlight;

/// <summary>
/// A simple ASCII match range highlighter for tests.
/// </summary>
internal sealed class AsciiMatchRangeHighlighter
{
    private readonly Analyzer analyzer;
    private readonly PassageFormatter passageFormatter;
    private readonly PassageSelector selector;

    private int maxPassageWindow = 160;
    private int maxPassages = 10;

    public AsciiMatchRangeHighlighter(Analyzer analyzer)
    {
        this.passageFormatter = new PassageFormatter("...", ">", "<");
        this.selector = new PassageSelector();
        this.analyzer = analyzer;
    }

    public Dictionary<string, IList<string>> Apply(Document document, IDictionary<string, IList<OffsetRange>> fieldHighlights)
    {
        List<OffsetRange> valueRanges = new List<OffsetRange>();
        Dictionary<string, IList<string>> fieldSnippets = new LinkedHashMap<string, IList<string>>();

        fieldHighlights.ForEach((field, matchRanges) =>
        {
            int offsetGap = analyzer.GetOffsetGap(field);

            string[] values = document.GetValues(field);
            string value;
            if (values.Length == 1)
            {
                value = values[0];
            }
            else
            {
                // This can be inefficient if offset gap is large but recomputing
                // offsets in a smart way doesn't make sense for tests.
                string fieldGapPadding = " ".Repeat(offsetGap);
                value = string.Join(fieldGapPadding, values);
            }

            // Create permitted range windows for passages so that they don't cross
            // multi-value boundary.
            valueRanges.Clear();
            int offset = 0;
            foreach (string v in values)
            {
                valueRanges.Add(new OffsetRange(offset, offset + v.Length));
                offset += v.Length;
                offset += offsetGap;
            }

            IList<Passage> passages = selector.PickBest(value, matchRanges, maxPassageWindow, maxPassages, valueRanges);

            fieldSnippets.Put(field, passageFormatter.Format(value, passages, valueRanges));
        });

        return fieldSnippets;
    }
}
