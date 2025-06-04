using Lucene.Analysis;
using Lucene.Tests.Analysis;
using Lucene.Util;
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

namespace Lucene.Analysis.Te;
public class TestTeluguAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new TeluguAnalyzer().Dispose();
    }

    public virtual void TestBasics()
    {
        Analyzer a = new TeluguAnalyzer();
        // two ways to write oo letter.
        CheckOneTerm(a, "ఒౕనమాల", "ఓనమాల");
        a.Dispose();
    }

    public virtual void TestExclusionSet()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("వస్తువులు"), false);
        Analyzer a = new TeluguAnalyzer(TeluguAnalyzer.GetDefaultStopSet(), exclusionSet);
        CheckOneTerm(a, "వస్తువులు", "వస్తుమలు");
        a.Dispose();
    }

    /// <summary>
    /// test we fold digits to latin-1
    /// </summary>
    public virtual void TestDigits()
    {
        TeluguAnalyzer a = new TeluguAnalyzer();
        CheckOneTerm(a, "౧౨౩౪", "1234");
        a.Dispose();
    }

    public virtual void TestNormalization()
    {
        TeluguAnalyzer a = new TeluguAnalyzer();
        // DecimalDigitsFilter
        AssertEquals(new BytesRef("1234"), a.Normalize("dummy", "౧౨౩౪"));
        // IndicNormalizationFilter
        AssertEquals(new BytesRef("ऑऑ"), a.Normalize("dummy", "अाॅअाॅ"));
        // TeluguNormalizationFilter
        AssertEquals(new BytesRef("ఓనమాల"), a.Normalize("dummy", "ఒౕనమాల"));
        a.Dispose();
    }

    /// <summary>
    /// Send some random strings to the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        TeluguAnalyzer analyzer = new TeluguAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }
}