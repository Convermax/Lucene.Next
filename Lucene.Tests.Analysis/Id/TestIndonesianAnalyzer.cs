using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Id;

public class TestIndonesianAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new IndonesianAnalyzer().Dispose();
    }

    /// <summary>
    /// test stopwords and stemming
    /// </summary>
    public virtual void TestBasics()
    {
        Analyzer a = new IndonesianAnalyzer();
        // stemming
        CheckOneTerm(a, "peledakan", "ledak");
        CheckOneTerm(a, "pembunuhan", "bunuh");
        // stopword
        AssertAnalyzesTo(a, "bahwa", new string[] { });
        a.Dispose();
    }

    /// <summary>
    /// test use of exclusion set
    /// </summary>
    public virtual void TestExclude()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("peledakan"), false);
        Analyzer a = new IndonesianAnalyzer(IndonesianAnalyzer.GetDefaultStopSet(), exclusionSet);
        CheckOneTerm(a, "peledakan", "peledakan");
        CheckOneTerm(a, "pembunuhan", "bunuh");
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer analyzer = new IndonesianAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }
}
