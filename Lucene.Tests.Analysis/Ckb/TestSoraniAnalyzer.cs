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

namespace Lucene.Analysis.Ckb;
public class TestSoraniAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new SoraniAnalyzer().Dispose();
    }

    public virtual void TestStopwords()
    {
        Analyzer a = new SoraniAnalyzer();
        AssertAnalyzesTo(a, "ئەم پیاوە", new string[] { "پیاو" });
        a.Dispose();
    }

    public virtual void TestCustomStopwords()
    {
        Analyzer a = new SoraniAnalyzer(CharArraySet.EMPTY_SET);
        AssertAnalyzesTo(a, "ئەم پیاوە", new string[] { "ئەم", "پیاو" });
        a.Dispose();
    }

    public virtual void TestReusableTokenStream()
    {
        Analyzer a = new SoraniAnalyzer();
        AssertAnalyzesTo(a, "پیاوە", new string[] { "پیاو" });
        AssertAnalyzesTo(a, "پیاو", new string[] { "پیاو" });
        a.Dispose();
    }

    public virtual void TestWithStemExclusionSet()
    {
        CharArraySet set = new CharArraySet(1, true);
        set.Add("پیاوە");
        Analyzer a = new SoraniAnalyzer(CharArraySet.EMPTY_SET, set);
        AssertAnalyzesTo(a, "پیاوە", new string[] { "پیاوە" });
        a.Dispose();
    }

    /// <summary>
    /// test we fold digits to latin-1 (these are somewhat rare, but generally a few % of digits still)
    /// </summary>
    public virtual void TestDigits()
    {
        SoraniAnalyzer a = new SoraniAnalyzer();
        CheckOneTerm(a, "١٢٣٤", "1234");
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer a = new SoraniAnalyzer();
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
        a.Dispose();
    }
}