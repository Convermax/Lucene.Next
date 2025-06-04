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

namespace Lucene.Analysis.Es;
public class TestSpanishAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new SpanishAnalyzer().Dispose();
    }

    /// <summary>
    /// test stopwords and stemming
    /// </summary>
    public virtual void TestBasics()
    {
        Analyzer a = new SpanishAnalyzer();
        // stemming
        CheckOneTerm(a, "chicana", "chican");
        CheckOneTerm(a, "chicano", "chican");
        // stopword
        AssertAnalyzesTo(a, "los", new string[] { });
        a.Dispose();
    }

    /// <summary>
    /// test use of exclusion set
    /// </summary>
    public virtual void TestExclude()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("chicano"), false);
        Analyzer a = new SpanishAnalyzer(SpanishAnalyzer.GetDefaultStopSet(), exclusionSet);
        CheckOneTerm(a, "chicana", "chican");
        CheckOneTerm(a, "chicano", "chicano");
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer a = new SpanishAnalyzer();
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
        a.Dispose();
    }
}