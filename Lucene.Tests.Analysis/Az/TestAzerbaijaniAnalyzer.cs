using Lucene.Tests.Analysis;
using Lucene.Util;

namespace Lucene.Analysis.Az;

public class TestAzerbaijaniAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new AzerbaijaniAnalyzer().Dispose();
    }

    /// <summary>
    /// test stopwords and stemming
    /// </summary>
    public virtual void TestBasics()
    {
        Analyzer a = new AzerbaijaniAnalyzer();
        // stemming
        CheckOneTerm(a, "kitablarda", "kitab");
        CheckOneTerm(a, "şəhərlərində", "şəhər");
        // a final k or q that became y or ğ before a vowel is written back
        CheckOneTerm(a, "dəstəyi", "dəstək");
        CheckOneTerm(a, "avadanlığı", "avadanlıq");
        // stopword
        AssertAnalyzesTo(a, "və", new string[] { });
        a.Dispose();
    }

    /// <summary>
    /// test lower-casing of dotted and dotless i
    /// </summary>
    public virtual void TestLowerCase()
    {
        Analyzer a = new AzerbaijaniAnalyzer();
        // I is the capital of ı: lower-cased as i, qizlar would not be stemmed
        CheckOneTerm(a, "QIZLAR", "qız");
        CheckOneTerm(a, "İnsanlar", "insan");
        CheckOneTerm(a, "İSTİQAMƏTİNDƏ", "istiqamət");
        AssertEquals(new BytesRef("qızlar"), a.Normalize("dummy", "QIZLAR"));
        a.Dispose();
    }

    /// <summary>
    /// test that an apostrophe inside a word is kept
    /// </summary>
    public virtual void TestApostrophe()
    {
        Analyzer a = new AzerbaijaniAnalyzer();
        CheckOneTerm(a, "mə'lum", "mə'lum");
        a.Dispose();
    }

    /// <summary>
    /// test use of exclusion set
    /// </summary>
    public virtual void TestExclude()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("kitablarda"), false);
        Analyzer a = new AzerbaijaniAnalyzer(AzerbaijaniAnalyzer.GetDefaultStopSet(), exclusionSet);
        CheckOneTerm(a, "kitablarda", "kitablarda");
        CheckOneTerm(a, "kitablar", "kitab");
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer analyzer = new AzerbaijaniAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }
}
