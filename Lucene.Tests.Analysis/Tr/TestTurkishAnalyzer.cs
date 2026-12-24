using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Tr;

public class TestTurkishAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new TurkishAnalyzer().Dispose();
    }

    /// <summary>
    /// test stopwords and stemming
    /// </summary>
    public virtual void TestBasics()
    {
        Analyzer a = new TurkishAnalyzer();
        // stemming
        CheckOneTerm(a, "ağacı", "ağaç");
        CheckOneTerm(a, "ağaç", "ağaç");
        // stopword
        AssertAnalyzesTo(a, "dolayı", new string[] { });
        // apostrophes
        CheckOneTerm(a, "Kıbrıs'ta", "kıbrıs");
        AssertAnalyzesTo(a, "Van Gölü'ne", new string[] { "van", "göl" });
        a.Dispose();
    }

    /// <summary>
    /// test use of exclusion set
    /// </summary>
    public virtual void TestExclude()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("ağacı"), false);
        Analyzer a = new TurkishAnalyzer(TurkishAnalyzer.GetDefaultStopSet(), exclusionSet);
        CheckOneTerm(a, "ağacı", "ağacı");
        CheckOneTerm(a, "ağaç", "ağaç");
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer analyzer = new TurkishAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }
}
