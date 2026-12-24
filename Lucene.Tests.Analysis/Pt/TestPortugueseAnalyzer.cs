using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Pt;

public class TestPortugueseAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new PortugueseAnalyzer().Dispose();
    }

    /// <summary>
    /// test stopwords and stemming
    /// </summary>
    public virtual void TestBasics()
    {
        Analyzer a = new PortugueseAnalyzer();
        // stemming
        CheckOneTerm(a, "quilométricas", "quilometric");
        CheckOneTerm(a, "quilométricos", "quilometric");
        // stopword
        AssertAnalyzesTo(a, "não", new string[] { });
        a.Dispose();
    }

    /// <summary>
    /// test use of exclusion set
    /// </summary>
    public virtual void TestExclude()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("quilométricas"), false);
        Analyzer a = new PortugueseAnalyzer(PortugueseAnalyzer.GetDefaultStopSet(), exclusionSet);
        CheckOneTerm(a, "quilométricas", "quilométricas");
        CheckOneTerm(a, "quilométricos", "quilometric");
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer analyzer = new PortugueseAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }
}
