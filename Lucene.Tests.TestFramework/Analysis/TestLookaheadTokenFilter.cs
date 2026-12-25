using Lucene.Analysis;
using Lucene.Index;

namespace Lucene.Tests.Analysis;

public class TestLookaheadTokenFilter : BaseTokenStreamTestCase
{
    public virtual void TestRandomStrings()
    {
        Analyzer a = new AnonymousAnalyzer();
        int maxLength = TestNightly ? 8192 : 1024;
        CheckRandomData(Random(), a, 50 * RandomMultiplier, maxLength);
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Random random = Random();
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, random.NextBoolean(), IndexWriter.MaxTermLength / 2);
            TokenStream output = new MockRandomLookaheadTokenFilter(random, tokenizer);
            return new TokenStreamComponents(tokenizer, output);
        }
    }

    private class NeverPeeksLookaheadTokenFilter : LookaheadTokenFilter<LookaheadTokenFilter.Position>
    {
        public NeverPeeksLookaheadTokenFilter(TokenStream input) : base(input)
        {
        }

        protected override LookaheadTokenFilter.Position NewPosition()
        {
            return new LookaheadTokenFilter.Position();
        }

        public override bool IncrementToken()
        {
            return NextToken();
        }
    }

    public virtual void TestNeverCallingPeek()
    {
        Analyzer a = new AnonymousAnalyzer1();
        int maxLength = TestNightly ? 8192 : 1024;
        CheckRandomData(Random(), a, 50 * RandomMultiplier, maxLength);
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, Random().NextBoolean(), IndexWriter.MaxTermLength / 2);
            TokenStream output = new NeverPeeksLookaheadTokenFilter(tokenizer);
            return new TokenStreamComponents(tokenizer, output);
        }
    }

    public virtual void TestMissedFirstToken()
    {
        Analyzer analyzer = new AnonymousAnalyzer2();
        AssertAnalyzesTo(analyzer, "Only he who is running knows .", new string[] { "Only", "Only-huh?", "he", "he-huh?", "who", "who-huh?", "is", "is-huh?", "running", "running-huh?", "knows", "knows-huh?", ".", ".-huh?" });
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer source = new MockTokenizer(MockTokenizer.Whitespace, false);
            TrivialLookaheadFilter filter = new TrivialLookaheadFilter(source);
            return new TokenStreamComponents(source, filter);
        }
    }
}
