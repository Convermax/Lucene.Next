using Lucene.Analysis.Core;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.En;

public class TestEnglishMinimalStemFilter : BaseTokenStreamTestCase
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
            Tokenizer source = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(source, new EnglishMinimalStemFilter(source));
        }
    }

    public override void Dispose()
    {
        analyzer.Dispose();
        base.Dispose();
    }

    /// <summary>
    /// Test some examples from various papers about this technique
    /// </summary>
    public virtual void TestExamples()
    {
        CheckOneTerm(analyzer, "queries", "query");
        CheckOneTerm(analyzer, "phrases", "phrase");
        CheckOneTerm(analyzer, "corpus", "corpus");
        CheckOneTerm(analyzer, "stress", "stress");
        CheckOneTerm(analyzer, "kings", "king");
        CheckOneTerm(analyzer, "panels", "panel");
        CheckOneTerm(analyzer, "aerodynamics", "aerodynamic");
        CheckOneTerm(analyzer, "congress", "congress");
        CheckOneTerm(analyzer, "serious", "serious");
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
    }

    public virtual void TestEmptyTerm()
    {
        Analyzer a = new AnonymousAnalyzer1();
        CheckOneTerm(a, "", "");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new EnglishMinimalStemFilter(tokenizer));
        }
    }
}
