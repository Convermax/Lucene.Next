using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Miscellaneous;

public class TestKeepWordFilter : BaseTokenStreamTestCase
{
    public virtual void TestStopAndGo()
    {
        HashSet<string> words = new HashSet<string>();
        words.Add("aaa");
        words.Add("bbb");
        string input = "xxx yyy aaa zzz BBB ccc ddd EEE";
        // Test Stopwords
        TokenStream stream = WhitespaceMockTokenizer(input);
        stream = new KeepWordFilter(stream, new CharArraySet(words, true));
        AssertTokenStreamContents(stream, new string[] { "aaa", "BBB" }, new int[] { 3, 2 });
        // Now force case
        stream = WhitespaceMockTokenizer(input);
        stream = new KeepWordFilter(stream, new CharArraySet(words, false));
        AssertTokenStreamContents(stream, new string[] { "aaa" }, new int[] { 3 });
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        HashSet<string> words = new HashSet<string>();
        words.Add("a");
        words.Add("b");
        Analyzer a = new AnonymousAnalyzer(words);
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            TokenStream stream = new KeepWordFilter(tokenizer, new CharArraySet(words, true));
            return new TokenStreamComponents(tokenizer, stream);
        }

        private readonly HashSet<string> words;
        public AnonymousAnalyzer(HashSet<string> words)
        {
            this.words = words;
        }
    }
}
