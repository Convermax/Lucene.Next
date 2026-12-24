using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Ro;

public class TestRomanianAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new RomanianAnalyzer().Dispose();
    }

    /// <summary>
    /// test stopwords, normalization and stemming
    /// </summary>
    public virtual void TestBasics()
    {
        Analyzer a = new RomanianAnalyzer();
        // stemming
        CheckOneTerm(a, "absența", "absenț");
        CheckOneTerm(a, "absenți", "absenț");
        // normalization
        CheckOneTerm(a, "absenţ", "absenț");
        // stopword
        AssertAnalyzesTo(a, "îl", new string[] { });
        a.Dispose();
    }

    /// <summary>
    /// test use of exclusion set
    /// </summary>
    public virtual void TestExclude()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("absența"), false);
        Analyzer a = new RomanianAnalyzer(RomanianAnalyzer.GetDefaultStopSet(), exclusionSet);
        CheckOneTerm(a, "absența", "absența");
        CheckOneTerm(a, "absenți", "absenț");
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer analyzer = new RomanianAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }
}
