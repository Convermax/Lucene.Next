using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Eu;

public class TestBasqueAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new BasqueAnalyzer().Dispose();
    }

    /// <summary>
    /// test stopwords and stemming
    /// </summary>
    public virtual void TestBasics()
    {
        Analyzer a = new BasqueAnalyzer();
        // stemming
        CheckOneTerm(a, "zaldi", "zaldi");
        CheckOneTerm(a, "zaldiak", "zaldi");
        // stopword
        AssertAnalyzesTo(a, "izan", new string[] { });
        a.Dispose();
    }

    /// <summary>
    /// test use of exclusion set
    /// </summary>
    public virtual void TestExclude()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("zaldiak"), false);
        Analyzer a = new BasqueAnalyzer(BasqueAnalyzer.GetDefaultStopSet(), exclusionSet);
        CheckOneTerm(a, "zaldiak", "zaldiak");
        CheckOneTerm(a, "mendiari", "mendi");
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer a = new BasqueAnalyzer();
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
        a.Dispose();
    }
}
