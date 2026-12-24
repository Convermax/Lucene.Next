using Lucene.Tests.Analysis;

namespace Lucene.Analysis.No;

public class TestNorwegianAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new NorwegianAnalyzer().Dispose();
    }

    /// <summary>
    /// test stopwords and stemming
    /// </summary>
    public virtual void TestBasics()
    {
        Analyzer a = new NorwegianAnalyzer();
        // stemming
        CheckOneTerm(a, "havnedistriktene", "havnedistrikt");
        CheckOneTerm(a, "havnedistrikter", "havnedistrikt");
        // stopword
        AssertAnalyzesTo(a, "det", new string[] { });
        a.Dispose();
    }

    /// <summary>
    /// test use of exclusion set
    /// </summary>
    public virtual void TestExclude()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("havnedistriktene"), false);
        Analyzer a = new NorwegianAnalyzer(NorwegianAnalyzer.GetDefaultStopSet(), exclusionSet);
        CheckOneTerm(a, "havnedistriktene", "havnedistriktene");
        CheckOneTerm(a, "havnedistrikter", "havnedistrikt");
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer analyzer = new NorwegianAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }
}
