using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Fi;

public class TestFinnishAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new FinnishAnalyzer().Dispose();
    }

    /// <summary>
    /// test stopwords and stemming
    /// </summary>
    public virtual void TestBasics()
    {
        Analyzer a = new FinnishAnalyzer();
        // stemming
        CheckOneTerm(a, "edeltäjiinsä", "edeltäj");
        CheckOneTerm(a, "edeltäjistään", "edeltäj");
        // stopword
        AssertAnalyzesTo(a, "olla", new string[] { });
        a.Dispose();
    }

    /// <summary>
    /// test use of exclusion set
    /// </summary>
    public virtual void TestExclude()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("edeltäjistään"), false);
        Analyzer a = new FinnishAnalyzer(FinnishAnalyzer.GetDefaultStopSet(), exclusionSet);
        CheckOneTerm(a, "edeltäjiinsä", "edeltäj");
        CheckOneTerm(a, "edeltäjistään", "edeltäjistään");
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer a = new FinnishAnalyzer();
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
        a.Dispose();
    }
}
