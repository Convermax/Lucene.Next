using Lucene.Analysis.Core;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Miscellaneous;

public class TestTrimFilter : BaseTokenStreamTestCase
{
    public virtual void TestTrim()
    {
        TokenStream ts = new CannedTokenStream(new Token(" a ", 1, 5), new Token("b   ", 6, 10), new Token("cCc", 11, 15), new Token("   ", 16, 20), new Token("", 21, 21));
        ts = new TrimFilter(ts);
        AssertTokenStreamContents(ts, new string[] { "a", "b", "cCc", "", "" });
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer a = new AnonymousAnalyzer();
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.KEYWORD, false);
            return new TokenStreamComponents(tokenizer, new TrimFilter(tokenizer));
        }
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
            return new TokenStreamComponents(tokenizer, new TrimFilter(tokenizer));
        }
    }
}
