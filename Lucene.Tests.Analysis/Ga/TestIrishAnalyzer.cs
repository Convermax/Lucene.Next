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

namespace Lucene.Analysis.Ga;
public class TestIrishAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new IrishAnalyzer().Dispose();
    }

    /// <summary>
    /// test stopwords and stemming
    /// </summary>
    public virtual void TestBasics()
    {
        Analyzer a = new IrishAnalyzer();
        // stemming
        CheckOneTerm(a, "siopadóireacht", "siopadóir");
        CheckOneTerm(a, "síceapatacha", "síceapaite");
        // stopword
        AssertAnalyzesTo(a, "le", new string[] { });
        a.Dispose();
    }

    /// <summary>
    /// test use of elisionfilter
    /// </summary>
    public virtual void TestContractions()
    {
        Analyzer a = new IrishAnalyzer();
        AssertAnalyzesTo(a, "b'fhearr m'athair", new string[] { "fearr", "athair" });
        a.Dispose();
    }

    /// <summary>
    /// test use of exclusion set
    /// </summary>
    public virtual void TestExclude()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("feirmeoireacht"), false);
        Analyzer a = new IrishAnalyzer(IrishAnalyzer.GetDefaultStopSet(), exclusionSet);
        CheckOneTerm(a, "feirmeoireacht", "feirmeoireacht");
        CheckOneTerm(a, "siopadóireacht", "siopadóir");
        a.Dispose();
    }

    /// <summary>
    /// test special hyphen handling
    /// </summary>
    public virtual void TestHyphens()
    {
        Analyzer a = new IrishAnalyzer();
        AssertAnalyzesTo(a, "n-athair", new string[] { "athair" }, new int[] { 2 });
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer a = new IrishAnalyzer();
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
        a.Dispose();
    }
}