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

namespace Lucene.Analysis.It;
public class TestItalianAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new ItalianAnalyzer().Dispose();
    }

    /// <summary>
    /// test stopwords and stemming
    /// </summary>
    public virtual void TestBasics()
    {
        Analyzer a = new ItalianAnalyzer();
        // stemming
        CheckOneTerm(a, "abbandonata", "abbandonat");
        CheckOneTerm(a, "abbandonati", "abbandonat");
        // stopword
        AssertAnalyzesTo(a, "dallo", new string[] { });
        a.Dispose();
    }

    /// <summary>
    /// test use of exclusion set
    /// </summary>
    public virtual void TestExclude()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("abbandonata"), false);
        Analyzer a = new ItalianAnalyzer(ItalianAnalyzer.GetDefaultStopSet(), exclusionSet);
        CheckOneTerm(a, "abbandonata", "abbandonata");
        CheckOneTerm(a, "abbandonati", "abbandonat");
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer analyzer = new ItalianAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }

    /// <summary>
    /// test that the elisionfilter is working
    /// </summary>
    public virtual void TestContractions()
    {
        Analyzer a = new ItalianAnalyzer();
        AssertAnalyzesTo(a, "dell'Italia", new string[] { "ital" });
        AssertAnalyzesTo(a, "l'Italiano", new string[] { "italian" });
        a.Dispose();
    }
}