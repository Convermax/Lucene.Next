using Lucene.Analysis;
using Lucene.Queries.Intervals;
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
        catch (System.IO.IOException e)
        {
            throw new Exception(e);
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
        return Pattern.Compile("[\\s]").Matcher(term).Find();
    }
}
