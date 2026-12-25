using Lucene.Analysis;
using Lucene.Queries.Intervals;
using System.Text.RegularExpressions;

namespace Lucene.QueryParsers.Flexible.Standard.Nodes.IntervalFn;

/// <summary>
/// Node that represents <c>Intervals.AnalyzedText(string, Analyzer, string, int, bool)</c>.
/// </summary>
public class AnalyzedText : IntervalFunction
{
    private readonly string term;
    public AnalyzedText(string term)
    {
        this.term = term;
    }

    public override IntervalsSource ToIntervalSource(string field, Analyzer analyzer)
    {
        int gaps = 0;
        bool ordered = true;
        try
        {
            return Intervals.AnalyzedText(term, analyzer, field, gaps, ordered);
        }
        catch (IOException e)
        {
            throw new Exception(e.Message, e);
        }
    }

    public override string ToString()
    {
        if (RequiresQuotes(term))
        {
            return '"' + term + '"';
        }
        else
        {
            return term;
        }
    }

    internal static bool RequiresQuotes(string term)
    {
        return Regex.IsMatch(term, "[ \t\n\x0B\f\r]");
    }
}
