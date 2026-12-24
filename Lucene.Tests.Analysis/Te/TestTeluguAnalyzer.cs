using Lucene.Tests.Analysis;
using Lucene.Util;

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
