using J2N;
using Lucene.Analysis.Core;
using Lucene.Analysis.Miscellaneous;
using Lucene.Tests.Analysis;
using static Lucene.Analysis.No.NorwegianLightStemmer;
using static Lucene.Tests.Analysis.VocabularyAssert;

namespace Lucene.Analysis.No;

public class TestNorwegianMinimalStemFilter : BaseTokenStreamTestCase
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
            return new TokenStreamComponents(source, new NorwegianMinimalStemFilter(source, BOKMAAL));
        }
    }

    public override void Dispose()
    {
        analyzer.Dispose();
        base.Dispose();
    }

    /// <summary>
    /// Test against a Bokmål vocabulary file
    /// </summary>
    public virtual void TestVocabulary()
    {
        AssertVocabulary(analyzer, Files.NewInputStream(GetDataPath("nb_minimal.txt")));
    }

    /// <summary>
    /// Test against a Nynorsk vocabulary file
    /// </summary>
    public virtual void TestNynorskVocabulary()
    {
        Analyzer analyzer = new AnonymousAnalyzer1();
        AssertVocabulary(analyzer, Files.NewInputStream(GetDataPath("nn_minimal.txt")));
        analyzer.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer source = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(source, new NorwegianMinimalStemFilter(source, NYNORSK));
        }
    }

    public virtual void TestKeyword()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("sekretæren"), false);
        Analyzer a = new AnonymousAnalyzer2(exclusionSet);
        CheckOneTerm(a, "sekretæren", "sekretæren");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer source = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            TokenStream sink = new SetKeywordMarkerFilter(source, exclusionSet);
            return new TokenStreamComponents(source, new NorwegianMinimalStemFilter(sink));
        }

        private readonly CharArraySet exclusionSet;
        public AnonymousAnalyzer2(CharArraySet exclusionSet)
        {
            this.exclusionSet = exclusionSet;
        }
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Random random = Random();
        CheckRandomData(random, analyzer, 200 * RANDOM_MULTIPLIER);
    }

    public virtual void TestEmptyTerm()
    {
        Analyzer a = new AnonymousAnalyzer3();
        CheckOneTerm(a, "", "");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer3 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new NorwegianMinimalStemFilter(tokenizer));
        }
    }
}
