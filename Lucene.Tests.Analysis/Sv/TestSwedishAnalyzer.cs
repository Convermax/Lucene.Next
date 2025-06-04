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

namespace Lucene.Analysis.Sv;
public class TestSwedishAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new SwedishAnalyzer().Dispose();
    }

    /// <summary>
    /// test stopwords and stemming
    /// </summary>
    public virtual void TestBasics()
    {
        Analyzer a = new SwedishAnalyzer();
        // stemming
        CheckOneTerm(a, "jaktkarlarne", "jaktkarl");
        CheckOneTerm(a, "jaktkarlens", "jaktkarl");
        // stopword
        AssertAnalyzesTo(a, "och", new string[] { });
        a.Dispose();
    }

    /// <summary>
    /// test use of exclusion set
    /// </summary>
    public virtual void TestExclude()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("jaktkarlarne"), false);
        Analyzer a = new SwedishAnalyzer(SwedishAnalyzer.GetDefaultStopSet(), exclusionSet);
        CheckOneTerm(a, "jaktkarlarne", "jaktkarlarne");
        CheckOneTerm(a, "jaktkarlens", "jaktkarl");
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer analyzer = new SwedishAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }
}