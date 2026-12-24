using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Lv;

public class TestLatvianAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new LatvianAnalyzer().Dispose();
    }

    /// <summary>
    /// test stopwords and stemming
    /// </summary>
    public virtual void TestBasics()
    {
        Analyzer a = new LatvianAnalyzer();
        // stemming
        CheckOneTerm(a, "tirgiem", "tirg");
        CheckOneTerm(a, "tirgus", "tirg");
        // stopword
        AssertAnalyzesTo(a, "un", new string[] { });
        a.Dispose();
    }

    /// <summary>
    /// test use of exclusion set
    /// </summary>
    public virtual void TestExclude()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("tirgiem"), false);
        Analyzer a = new LatvianAnalyzer(LatvianAnalyzer.GetDefaultStopSet(), exclusionSet);
        CheckOneTerm(a, "tirgiem", "tirgiem");
        CheckOneTerm(a, "tirgus", "tirg");
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer analyzer = new LatvianAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }
}
