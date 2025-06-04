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

namespace Lucene.Analysis.Cz;
public class TestCzechAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new CzechAnalyzer().Dispose();
    }

    public virtual void TestStopWord()
    {
        Analyzer analyzer = new CzechAnalyzer();
        AssertAnalyzesTo(analyzer, "Pokud mluvime o volnem", new string[] { "mluvim", "voln" });
        analyzer.Dispose();
    }

    public virtual void TestReusableTokenStream()
    {
        Analyzer analyzer = new CzechAnalyzer();
        AssertAnalyzesTo(analyzer, "Pokud mluvime o volnem", new string[] { "mluvim", "voln" });
        AssertAnalyzesTo(analyzer, "Česká Republika", new string[] { "česk", "republik" });
        analyzer.Dispose();
    }

    public virtual void TestWithStemExclusionSet()
    {
        CharArraySet set = new CharArraySet(1, true);
        set.Add("hole");
        CzechAnalyzer cz = new CzechAnalyzer(CharArraySet.EMPTY_SET, set);
        AssertAnalyzesTo(cz, "hole desek", new string[] { "hole", "desk" });
        cz.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer analyzer = new CzechAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }
}