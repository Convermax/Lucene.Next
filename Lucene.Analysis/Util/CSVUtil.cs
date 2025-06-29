using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Analysis.Util;
public sealed class CSVUtil
{
    private static readonly char QUOTE = '"';
    private static readonly char COMMA = ',';
    private static readonly Regex QUOTE_REPLACE_PATTERN = new Regex("^\"([^\"]+)\"$", RegexOptions.Compiled);
    private static readonly string ESCAPED_QUOTE = "\"\"";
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
            if (c == QUOTE)
            {
                insideQuote = !insideQuote;
                quoteCount++;
            }

            if (c == COMMA && !insideQuote)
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

        return result.ToArray<String[]>();
    }

    private static string UnQuoteUnEscape(string original)
    {
        string result = original;
        // Unquote
        if (result.IndexOf('"') >= 0)
        {
            Matcher m = QUOTE_REPLACE_PATTERN.Matcher(original);
            if (m.Matches())
            {
                result = m.Group(1);
            }

            // Unescape
            if (result.Contains(ESCAPED_QUOTE))
            {
                result = result.Replace(ESCAPED_QUOTE, "\"");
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
            result = result.Replace("\"", ESCAPED_QUOTE);
        }

        if (result.IndexOf(COMMA) >= 0)
        {
            result = "\"" + result + "\"";
        }

        return result;
    }
}