using Lucene.Tests.Analysis;

namespace Lucene.Analysis.En;

public class TestEnglishAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new EnglishAnalyzer().Dispose();
    }

    /// <summary>
    /// test stopwords and stemming
    /// </summary>
    public virtual void TestBasics()
    {
        Analyzer a = new EnglishAnalyzer();
        // stemming
        CheckOneTerm(a, "books", "book");
        CheckOneTerm(a, "book", "book");
        // stopword
        AssertAnalyzesTo(a, "the", new string[] { });
        // possessive removal
        CheckOneTerm(a, "steven's", "steven");
        CheckOneTerm(a, "steven’s", "steven");
        CheckOneTerm(a, "steven＇s", "steven");
        a.Dispose();
    }

    /// <summary>
    /// test use of exclusion set
    /// </summary>
    public virtual void TestExclude()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("books"), false);
        Analyzer a = new EnglishAnalyzer(EnglishAnalyzer.GetDefaultStopSet(), exclusionSet);
        CheckOneTerm(a, "books", "books");
        CheckOneTerm(a, "book", "book");
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer a = new EnglishAnalyzer();
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
        a.Dispose();
    }
}
