using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Fa;

public class TestPersianCharFilter : BaseTokenStreamTestCase
{
    private Analyzer analyzer;
    public override void SetUp()
    {
        base.SetUp();
        analyzer = new AnonymousAnalyzer();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new MockTokenizer());
        }

        protected override TextReader InitReader(string fieldName, TextReader reader)
        {
            return new PersianCharFilter(reader);
        }
    }

    public override void Dispose()
    {
        analyzer.Dispose();
        base.Dispose();
    }

    public virtual void TestBasics()
    {
        AssertAnalyzesTo(analyzer, "this is a‌test", new string[] { "this", "is", "a", "test" });
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
    }
}
