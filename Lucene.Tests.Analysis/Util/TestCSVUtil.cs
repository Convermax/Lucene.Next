using Lucene.Tests.Util;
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
public class TestCSVUtil : LuceneTestCase
{
    public virtual void TestQuoteEscapeQuotes()
    {
        string input = "\"Let It Be\" is a song and album by the The Beatles.";
        string expectedOutput = input.Replace("\"", "\"\"");
        ImplTestQuoteEscape(input, expectedOutput);
    }

    public virtual void TestQuoteEscapeComma()
    {
        string input = "To be, or not to be ...";
        string expectedOutput = '"' + input + '"';
        ImplTestQuoteEscape(input, expectedOutput);
    }

    public virtual void TestQuoteEscapeQuotesAndComma()
    {
        string input = "\"To be, or not to be ...\" is a well-known phrase from Shakespeare's Hamlet.";
        string expectedOutput = '"' + input.Replace("\"", "\"\"") + '"';
        ImplTestQuoteEscape(input, expectedOutput);
    }

    private void ImplTestQuoteEscape(string input, string expectedOutput)
    {
        string actualOutput = CSVUtil.QuoteEscape(input);
        AssertEquals(expectedOutput, actualOutput);
    }
}