using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Ru;

public class TestRussianAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// Check that RussianAnalyzer doesnt discard any numbers
    /// </summary>
    public virtual void TestDigitsInRussianCharset()
    {
        RussianAnalyzer ra = new RussianAnalyzer();
        AssertAnalyzesTo(ra, "text 1000", new string[] { "text", "1000" });
        ra.Dispose();
    }

    public virtual void TestReusableTokenStream()
    {
        Analyzer a = new RussianAnalyzer();
        AssertAnalyzesTo(a, "Вместе с тем о силе электромагнитной энергии имели представление еще", new string[] { "вмест", "сил", "электромагнитн", "энерг", "имел", "представлен" });
        AssertAnalyzesTo(a, "Но знание это хранилось в тайне", new string[] { "знан", "эт", "хран", "тайн" });
        a.Dispose();
    }

    public virtual void TestWithStemExclusionSet()
    {
        CharArraySet set = new CharArraySet(1, true);
        set.Add("представление");
        Analyzer a = new RussianAnalyzer(RussianAnalyzer.GetDefaultStopSet(), set);
        AssertAnalyzesTo(a, "Вместе с тем о силе электромагнитной энергии имели представление еще", new string[] { "вмест", "сил", "электромагнитн", "энерг", "имел", "представление" });
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer analyzer = new RussianAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }
}
