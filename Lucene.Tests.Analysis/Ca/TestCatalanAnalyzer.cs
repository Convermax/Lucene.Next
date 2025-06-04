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

namespace Lucene.Analysis.Ca;
public class TestCatalanAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new CatalanAnalyzer().Dispose();
    }

    /// <summary>
    /// test stopwords and stemming
    /// </summary>
    public virtual void TestBasics()
    {
        Analyzer a = new CatalanAnalyzer();
        // stemming
        CheckOneTerm(a, "llengües", "llengu");
        CheckOneTerm(a, "llengua", "llengu");
        // stopword
        AssertAnalyzesTo(a, "un", new string[] { });
        a.Dispose();
    }

    /// <summary>
    /// test use of elisionfilter
    /// </summary>
    public virtual void TestContractions()
    {
        Analyzer a = new CatalanAnalyzer();
        AssertAnalyzesTo(a, "Diccionari de l'Institut d'Estudis Catalans", new string[] { "diccion", "inst", "estud", "catalan" });
        a.Dispose();
    }

    /// <summary>
    /// test use of exclusion set
    /// </summary>
    public virtual void TestExclude()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("llengües"), false);
        Analyzer a = new CatalanAnalyzer(CatalanAnalyzer.GetDefaultStopSet(), exclusionSet);
        CheckOneTerm(a, "llengües", "llengües");
        CheckOneTerm(a, "llengua", "llengu");
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        CatalanAnalyzer a = new CatalanAnalyzer();
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
        a.Dispose();
    }
}