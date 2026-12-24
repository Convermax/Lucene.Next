using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Cz;

public class TestCzechAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new CzechAnalyzer().Dispose();
    }

    public virtual void TestStopWord()
    {
        Analyzer analyzer = new CzechAnalyzer();
        AssertAnalyzesTo(analyzer, "Pokud mluvime o volnem", new string[] { "mluvim", "voln" });
        analyzer.Dispose();
    }

    public virtual void TestReusableTokenStream()
    {
        Analyzer analyzer = new CzechAnalyzer();
        AssertAnalyzesTo(analyzer, "Pokud mluvime o volnem", new string[] { "mluvim", "voln" });
        AssertAnalyzesTo(analyzer, "Česká Republika", new string[] { "česk", "republik" });
        analyzer.Dispose();
    }

    public virtual void TestWithStemExclusionSet()
    {
        CharArraySet set = new CharArraySet(1, true);
        set.Add("hole");
        CzechAnalyzer cz = new CzechAnalyzer(CharArraySet.EMPTY_SET, set);
        AssertAnalyzesTo(cz, "hole desek", new string[] { "hole", "desk" });
        cz.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer analyzer = new CzechAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }
}
