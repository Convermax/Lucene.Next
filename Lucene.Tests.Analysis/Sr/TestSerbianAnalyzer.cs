using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Sr;

public class TestSerbianAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new SerbianAnalyzer().Dispose();
    }

    /// <summary>
    /// test stopwords and stemming
    /// </summary>
    public virtual void TestBasics()
    {
        Analyzer a = new SerbianAnalyzer();
        // stemming
        CheckOneTerm(a, "abdiciraće", "abdicirac");
        CheckOneTerm(a, "decimalnim", "decimaln");
        CheckOneTerm(a, "đubrište", "djubrist");
        // stopword
        AssertAnalyzesTo(a, "ili", new string[] { });
        a.Dispose();
    }

    /// <summary>
    /// test use of exclusion set
    /// </summary>
    public virtual void TestExclude()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("decimalnim"), false);
        Analyzer a = new SerbianAnalyzer(SerbianAnalyzer.GetDefaultStopSet(), exclusionSet);
        CheckOneTerm(a, "decimalnim", "decimalnim");
        CheckOneTerm(a, "decimalni", "decimaln");
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer analyzer = new SerbianAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }
}
