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

namespace Lucene.Analysis.Ta;
public class TestTamilAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new TamilAnalyzer().Dispose();
    }

    /// <summary>
    /// test that snowball stemmer is hooked in
    /// </summary>
    public virtual void TestStemming()
    {
        Analyzer a = new TamilAnalyzer();
        // friend
        CheckOneTerm(a, "நண்பன்", "நண்");
        // friends
        CheckOneTerm(a, "நண்பர்கள்", "நண்");
        a.Dispose();
    }

    public virtual void TestExclusionSet()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("நண்பர்கள்"), false);
        Analyzer a = new TamilAnalyzer(TamilAnalyzer.GetDefaultStopSet(), exclusionSet);
        CheckOneTerm(a, "நண்பர்கள்", "நண்பர்கள்");
        a.Dispose();
    }

    /// <summary>
    /// test we fold digits to latin-1
    /// </summary>
    public virtual void TestDigits()
    {
        TamilAnalyzer a = new TamilAnalyzer();
        CheckOneTerm(a, "௧௨௩௪", "1234");
        a.Dispose();
    }

    /// <summary>
    /// tamil doesn't have case, but test we case-fold any latin-1 etc
    /// </summary>
    public virtual void TestLowerCase()
    {
        TamilAnalyzer a = new TamilAnalyzer();
        CheckOneTerm(a, "FIFA", "fifa");
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer analyzer = new TamilAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }
}