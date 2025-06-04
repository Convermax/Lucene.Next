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

namespace Lucene.Analysis.Da;
public class TestDanishAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new DanishAnalyzer().Dispose();
    }

    /// <summary>
    /// test stopwords and stemming
    /// </summary>
    public virtual void TestBasics()
    {
        Analyzer a = new DanishAnalyzer();
        // stemming
        CheckOneTerm(a, "undersøg", "undersøg");
        CheckOneTerm(a, "undersøgelse", "undersøg");
        // stopword
        AssertAnalyzesTo(a, "på", new string[] { });
        a.Dispose();
    }

    /// <summary>
    /// test use of exclusion set
    /// </summary>
    public virtual void TestExclude()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("undersøgelse"), false);
        Analyzer a = new DanishAnalyzer(DanishAnalyzer.GetDefaultStopSet(), exclusionSet);
        CheckOneTerm(a, "undersøgelse", "undersøgelse");
        CheckOneTerm(a, "undersøg", "undersøg");
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer analyzer = new DanishAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }
}