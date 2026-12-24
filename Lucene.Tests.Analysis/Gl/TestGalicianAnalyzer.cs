using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Gl;

public class TestGalicianAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new GalicianAnalyzer().Dispose();
    }

    /// <summary>
    /// test stopwords and stemming
    /// </summary>
    public virtual void TestBasics()
    {
        Analyzer a = new GalicianAnalyzer();
        // stemming
        CheckOneTerm(a, "correspondente", "correspond");
        CheckOneTerm(a, "corresponderá", "correspond");
        // stopword
        AssertAnalyzesTo(a, "e", new string[] { });
        a.Dispose();
    }

    /// <summary>
    /// test use of exclusion set
    /// </summary>
    public virtual void TestExclude()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("correspondente"), false);
        Analyzer a = new GalicianAnalyzer(GalicianAnalyzer.GetDefaultStopSet(), exclusionSet);
        CheckOneTerm(a, "correspondente", "correspondente");
        CheckOneTerm(a, "corresponderá", "correspond");
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer analyzer = new GalicianAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }
}
