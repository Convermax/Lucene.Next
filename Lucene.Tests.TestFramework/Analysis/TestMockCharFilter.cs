using Lucene.Analysis;

namespace Lucene.Tests.Analysis;

public class TestMockCharFilter : BaseTokenStreamTestCase
{
    public virtual void Test()
    {
        Analyzer analyzer = new AnonymousAnalyzer();
        AssertAnalyzesTo(analyzer, "ab", new string[] { "aab" }, new int[] { 0 }, new int[] { 2 });
        AssertAnalyzesTo(analyzer, "aba", new string[] { "aabaa" }, new int[] { 0 }, new int[] { 3 });
        AssertAnalyzesTo(analyzer, "abcdefga", new string[] { "aabcdefgaa" }, new int[] { 0 }, new int[] { 8 });
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, tokenizer);
        }

        public override System.IO.TextReader InitReader(string fieldName, System.IO.TextReader reader)
        {
            return new MockCharFilter(reader, 7);
        }
    }
}
