using Lucene.Queryparser.Surround.Parser;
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

namespace Lucene.Queryparser.Surround.Query;
public class ExceptionQueryTestFacade
{
    private string queryText;
    private bool verbose;
    public ExceptionQueryTestFacade(string queryText, bool verbose)
    {
        this.queryText = queryText;
        this.verbose = verbose;
    }

    public virtual void DoTest(StringBuilder failQueries)
    {
        bool pass = false;
        SrndQuery lq = null;
        try
        {
            lq = QueryParser.Parse(queryText);
            if (verbose)
            {
                DummySystem.@out.Println("Query: " + queryText + "\nParsed as: " + lq.ToString());
            }
        }
        catch (Lucene.Queryparser.Surround.Parser.ParseException e)
        {
            if (verbose)
            {
                DummySystem.@out.Println("Parse exception for query:\n" + queryText + "\n" + e.GetMessage());
            }

            pass = true;
        }

        if (!pass)
        {
            failQueries.Append(queryText);
            failQueries.Append("\nParsed as: ");
            failQueries.Append(lq.ToString());
            failQueries.Append("\n");
        }
    }

    public static string GetFailQueries(string[] exceptionQueries, bool verbose)
    {
        StringBuilder failQueries = new StringBuilder();
        for (int i = 0; i < exceptionQueries.Length; i++)
        {
            new ExceptionQueryTestFacade(exceptionQueries[i], verbose).DoTest(failQueries);
        }

        return failQueries.ToString();
    }
}