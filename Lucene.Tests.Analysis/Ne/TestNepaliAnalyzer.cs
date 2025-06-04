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

namespace Lucene.Analysis.Ne;
public class TestNepaliAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new NepaliAnalyzer().Dispose();
    }

    /// <summary>
    /// test that snowball stemmer is hooked in correctly
    /// </summary>
    public virtual void TestStemming()
    {
        Analyzer a = new NepaliAnalyzer();
        // friend
        CheckOneTerm(a, "मित्र", "मित्र");
        // friends
        CheckOneTerm(a, "मित्रहरु", "मित्र");
        a.Dispose();
    }

    public virtual void TestStopwords()
    {
        Analyzer a = new NepaliAnalyzer();
        AssertAnalyzesTo(a, "सबै व्यक्तिहरू जन्मजात स्वतन्त्र हुन् ती सबैको समान अधिकार र महत्व", new string[] { "व्यक्ति", "जन्मजात", "स्वतन्त्र", "सबै", "समान", "अधिकार", "महत्व" });
        a.Dispose();
    }

    /// <summary>
    /// nepali has no case, but any latin-1 etc should be casefolded
    /// </summary>
    public virtual void TestLowerCase()
    {
        Analyzer a = new NepaliAnalyzer();
        CheckOneTerm(a, "FIFA", "fifa");
        a.Dispose();
    }

    public virtual void TestExclusionSet()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("मित्रहरु"), false);
        Analyzer a = new NepaliAnalyzer(NepaliAnalyzer.GetDefaultStopSet(), exclusionSet);
        CheckOneTerm(a, "मित्रहरु", "मित्रहरु");
        a.Dispose();
    }

    /// <summary>
    /// test we fold digits to latin-1
    /// </summary>
    public virtual void TestDigits()
    {
        NepaliAnalyzer a = new NepaliAnalyzer();
        CheckOneTerm(a, "१२३४", "1234");
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer analyzer = new NepaliAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }
}