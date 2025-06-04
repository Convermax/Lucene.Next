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

namespace Lucene.Analysis.Bg;
public class TestBulgarianAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new BulgarianAnalyzer().Dispose();
    }

    public virtual void TestStopwords()
    {
        Analyzer a = new BulgarianAnalyzer();
        AssertAnalyzesTo(a, "Как се казваш?", new string[] { "казваш" });
        a.Dispose();
    }

    public virtual void TestCustomStopwords()
    {
        Analyzer a = new BulgarianAnalyzer(CharArraySet.EMPTY_SET);
        AssertAnalyzesTo(a, "Как се казваш?", new string[] { "как", "се", "казваш" });
        a.Dispose();
    }

    public virtual void TestReusableTokenStream()
    {
        Analyzer a = new BulgarianAnalyzer();
        AssertAnalyzesTo(a, "документи", new string[] { "документ" });
        AssertAnalyzesTo(a, "документ", new string[] { "документ" });
        a.Dispose();
    }

    /// <summary>
    /// Test some examples from the paper
    /// </summary>
    public virtual void TestBasicExamples()
    {
        Analyzer a = new BulgarianAnalyzer();
        AssertAnalyzesTo(a, "енергийни кризи", new string[] { "енергийн", "криз" });
        AssertAnalyzesTo(a, "Атомната енергия", new string[] { "атомн", "енерг" });
        AssertAnalyzesTo(a, "компютри", new string[] { "компютр" });
        AssertAnalyzesTo(a, "компютър", new string[] { "компютр" });
        AssertAnalyzesTo(a, "градове", new string[] { "град" });
        a.Dispose();
    }

    public virtual void TestWithStemExclusionSet()
    {
        CharArraySet set = new CharArraySet(1, true);
        set.Add("строеве");
        Analyzer a = new BulgarianAnalyzer(CharArraySet.EMPTY_SET, set);
        AssertAnalyzesTo(a, "строевете строеве", new string[] { "строй", "строеве" });
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        BulgarianAnalyzer a = new BulgarianAnalyzer();
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
        a.Dispose();
    }
}