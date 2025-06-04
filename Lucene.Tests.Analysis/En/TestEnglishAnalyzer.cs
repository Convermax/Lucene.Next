using Lucene.Analysis;
using Lucene.Tests.Analysis;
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

namespace Lucene.Analysis.En;
public class TestEnglishAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new EnglishAnalyzer().Dispose();
    }

    /// <summary>
    /// test stopwords and stemming
    /// </summary>
    public virtual void TestBasics()
    {
        Analyzer a = new EnglishAnalyzer();
        // stemming
        CheckOneTerm(a, "books", "book");
        CheckOneTerm(a, "book", "book");
        // stopword
        AssertAnalyzesTo(a, "the", new string[] { });
        // possessive removal
        CheckOneTerm(a, "steven's", "steven");
        CheckOneTerm(a, "steven’s", "steven");
        CheckOneTerm(a, "steven＇s", "steven");
        a.Dispose();
    }

    /// <summary>
    /// test use of exclusion set
    /// </summary>
    public virtual void TestExclude()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("books"), false);
        Analyzer a = new EnglishAnalyzer(EnglishAnalyzer.GetDefaultStopSet(), exclusionSet);
        CheckOneTerm(a, "books", "books");
        CheckOneTerm(a, "book", "book");
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer a = new EnglishAnalyzer();
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
        a.Dispose();
    }
}