using Lucene.Analysis.Core;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Miscellaneous;

public class TestHyphenatedWordsFilter : BaseTokenStreamTestCase
{
    public virtual void TestHyphenatedWords()
    {
        string input = "ecologi-\r\ncal devel-\r\n\r\nop compre-\thensive-hands-on and ecologi-\ncal";
        // first test
        TokenStream ts = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(ts)).SetReader(new System.IO.StringReader(input));
        ts = new HyphenatedWordsFilter(ts);
        AssertTokenStreamContents(ts, new string[] { "ecological", "develop", "comprehensive-hands-on", "and", "ecological" });
    }

    /// <summary>
    /// Test that HyphenatedWordsFilter behaves correctly with a final hyphen
    /// </summary>
    public virtual void TestHyphenAtEnd()
    {
        string input = "ecologi-\r\ncal devel-\r\n\r\nop compre-\thensive-hands-on and ecology-";
        // first test
        TokenStream ts = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(ts)).SetReader(new System.IO.StringReader(input));
        ts = new HyphenatedWordsFilter(ts);
        AssertTokenStreamContents(ts, new string[] { "ecological", "develop", "comprehensive-hands-on", "and", "ecology-" });
    }

    public virtual void TestOffsets()
    {
        string input = "abc- def geh 1234- 5678-";
        TokenStream ts = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(ts)).SetReader(new System.IO.StringReader(input));
        ts = new HyphenatedWordsFilter(ts);
        AssertTokenStreamContents(ts, new string[] { "abcdef", "geh", "12345678-" }, new int[] { 0, 9, 13 }, new int[] { 8, 12, 24 });
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomString()
    {
        Analyzer a = new AnonymousAnalyzer();
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new HyphenatedWordsFilter(tokenizer));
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
            return new TokenStreamComponents(tokenizer, new HyphenatedWordsFilter(tokenizer));
        }
    }
}
