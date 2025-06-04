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

namespace Lucene.Analysis.Lt;
public class TestLithuanianAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new LithuanianAnalyzer().Dispose();
    }

    /// <summary>
    /// Test stopword removal
    /// </summary>
    public virtual void TestStopWord()
    {
        Analyzer a = new LithuanianAnalyzer();
        AssertAnalyzesTo(a, "man", new string[] { });
    }

    /// <summary>
    /// Test stemmer exceptions
    /// </summary>
    public virtual void TestStemExclusion()
    {
        CharArraySet set = new CharArraySet(1, true);
        set.Add("vaikų");
        Analyzer a = new LithuanianAnalyzer(CharArraySet.EMPTY_SET, set);
        AssertAnalyzesTo(a, "vaikų", new string[] { "vaikų" });
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        CheckRandomData(Random(), new LithuanianAnalyzer(), 200 * RANDOM_MULTIPLIER);
    }
}