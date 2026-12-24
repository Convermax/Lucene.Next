using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Hy;

public class TestArmenianAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new ArmenianAnalyzer().Dispose();
    }

    /// <summary>
    /// test stopwords and stemming
    /// </summary>
    public virtual void TestBasics()
    {
        Analyzer a = new ArmenianAnalyzer();
        // stemming
        CheckOneTerm(a, "արծիվ", "արծ");
        CheckOneTerm(a, "արծիվներ", "արծ");
        // stopword
        AssertAnalyzesTo(a, "է", new string[] { });
        a.Dispose();
    }

    /// <summary>
    /// test use of exclusion set
    /// </summary>
    public virtual void TestExclude()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("արծիվներ"), false);
        Analyzer a = new ArmenianAnalyzer(ArmenianAnalyzer.GetDefaultStopSet(), exclusionSet);
        CheckOneTerm(a, "արծիվներ", "արծիվներ");
        CheckOneTerm(a, "արծիվ", "արծ");
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer analyzer = new ArmenianAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }
}
