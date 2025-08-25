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

namespace Lucene.Queryparser.Surround.Query;
public class Test01Exceptions : LuceneTestCase
{
    /// <summary>
    /// Main for running test case by itself.
    /// </summary>
    public static void Main(string[] args)
    {
        TestRunner.Run(new TestSuite(typeof(Test01Exceptions)));
    }

    internal bool verbose = false;
    /* to show actual parsing error messages */
    internal readonly string fieldName = "bi";
    internal string[] exceptionQueries = new[]
    {
        "*",
        "a*",
        "ab*",
        "?",
        "a?",
        "ab?",
        "a???b",
        "a?",
        "a*b?",
        "word1 word2",
        "word2 AND",
        "word1 OR",
        "AND(word2)",
        "AND(word2,)",
        "AND(word2,word1,)",
        "OR(word2)",
        "OR(word2 ,",
        "OR(word2 , word1 ,)",
        "xx NOT",
        "xx (a AND b)",
        "(a AND b",
        "a OR b)",
        "or(word2+ not ord+, and xyz,def)",
        ""
    };
    public virtual void DoTest01Exceptions()
    {
        string m = ExceptionQueryTestFacade.GetFailQueries(exceptionQueries, verbose);
        if (m.Length() > 0)
        {
            Fail("No ParseException for:\n" + m);
        }
    }
}