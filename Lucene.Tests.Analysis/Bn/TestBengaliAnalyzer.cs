using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Bn;

public class TestBengaliAnalyzer : BaseTokenStreamTestCase
{
    public virtual void TestResourcesAvailable()
    {
        new BengaliAnalyzer().Dispose();
    }

    public virtual void TestBasics()
    {
        Analyzer a = new BengaliAnalyzer();
        CheckOneTerm(a, "বাড়ী", "বার");
        CheckOneTerm(a, "বারী", "বার");
        a.Dispose();
    }

    /// <summary>
    /// test Digits
    /// </summary>
    public virtual void TestDigits()
    {
        BengaliAnalyzer a = new BengaliAnalyzer();
        CheckOneTerm(a, "১২৩৪৫৬৭৮৯০", "1234567890");
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer analyzer = new BengaliAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }
}
