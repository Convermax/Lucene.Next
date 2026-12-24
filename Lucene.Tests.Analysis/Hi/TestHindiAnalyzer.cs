using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Hi;

public class TestHindiAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new HindiAnalyzer().Dispose();
    }

    public virtual void TestBasics()
    {
        Analyzer a = new HindiAnalyzer();
        // two ways to write 'hindi' itself.
        CheckOneTerm(a, "हिन्दी", "हिंद");
        CheckOneTerm(a, "हिंदी", "हिंद");
        a.Dispose();
    }

    public virtual void TestExclusionSet()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("हिंदी"), false);
        Analyzer a = new HindiAnalyzer(HindiAnalyzer.GetDefaultStopSet(), exclusionSet);
        CheckOneTerm(a, "हिंदी", "हिंदी");
        a.Dispose();
    }

    /// <summary>
    /// test we fold digits to latin-1
    /// </summary>
    public virtual void TestDigits()
    {
        HindiAnalyzer a = new HindiAnalyzer();
        CheckOneTerm(a, "१२३४", "1234");
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer analyzer = new HindiAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }
}
