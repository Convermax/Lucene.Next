using Lucene.Analysis;
using Lucene.Queries.Intervals;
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

namespace Lucene.Queryparser.Flexible.Standard.Nodes.Intervalfn;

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
