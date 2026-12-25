using System.Text;
using System.Text.RegularExpressions;

namespace Lucene.Analysis.Util;

/// <summary>
/// Utility class for parsing CSV text
/// </summary>
public sealed class CSVUtil
{
    private static readonly char Quote = '"';
    private static readonly char Comma = ',';
    private static readonly Regex QuoteReplacePattern = new Regex("^\"([^\"]+)\"$", RegexOptions.Compiled);
    private static readonly string EscapedQuote = "\"\"";
    // no instance!!!
    private CSVUtil()
    {
    }

    /// <summary>
    /// Parse CSV line
    /// </summary>
    /// <param name = "line">line containing csv-encoded data</param>
    /// <returns>Array of values</returns>
    public static string[] Parse(string line)
    {
        bool insideQuote = false;
        List<string> result = new List<string>();
        int quoteCount = 0;
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < line.Length; i++)
        {
            char c = line.CharAt(i);
            if (c == Quote)
            {
                insideQuote = !insideQuote;
                quoteCount++;
            }

            if (c == Comma && !insideQuote)
            {
                string value = sb.ToString();
                value = UnQuoteUnEscape(value);
                result.Add(value);
                sb.SetLength(0);
                continue;
            }

            sb.Append(c);
        }

        result.Add(sb.ToString());
        // Validate
        if (quoteCount % 2 != 0)
        {
            return new string[0];
        }

        return result.ToArray();
    }

    private static string UnQuoteUnEscape(string original)
    {
        string result = original;
        // Unquote
        if (result.IndexOf('"') >= 0)
        {
            Matcher m = QuoteReplacePattern.Matcher(original);
            if (m.Matches())
            {
                result = m.Group(1);
            }

            // Unescape
            if (result.Contains(EscapedQuote))
            {
                result = result.Replace(EscapedQuote, "\"");
            }
        }

        return result;
    }

    /// <summary>
    /// Quote and escape input value for CSV
    /// </summary>
    public static string QuoteEscape(string original)
    {
        string result = original;
        if (result.IndexOf('"') >= 0)
        {
            result = result.Replace("\"", EscapedQuote);
        }

        if (result.IndexOf(Comma) >= 0)
        {
            result = "\"" + result + "\"";
        }

        return result;
    }
}
