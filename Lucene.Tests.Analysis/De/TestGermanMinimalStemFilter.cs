using Lucene.Analysis.Core;
using Lucene.Analysis.Miscellaneous;
using Lucene.Tests.Analysis;
using static Lucene.Tests.Analysis.VocabularyAssert;

namespace Lucene.Analysis.De;

public class TestGermanMinimalStemFilter : BaseTokenStreamTestCase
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
            return new TokenStreamComponents(source, new GermanMinimalStemFilter(source));
        }
    }

    public override void Dispose()
    {
        analyzer.Dispose();
        base.Dispose();
    }

    /// <summary>
    /// Test some examples from the paper
    /// </summary>
    public virtual void TestExamples()
    {
        CheckOneTerm(analyzer, "sängerinnen", "sangerin");
        CheckOneTerm(analyzer, "frauen", "frau");
        CheckOneTerm(analyzer, "kenntnisse", "kenntnis");
        CheckOneTerm(analyzer, "staates", "staat");
        CheckOneTerm(analyzer, "bilder", "bild");
        CheckOneTerm(analyzer, "boote", "boot");
        CheckOneTerm(analyzer, "götter", "gott");
        CheckOneTerm(analyzer, "äpfel", "apfel");
    }

    public virtual void TestKeyword()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("sängerinnen"), false);
        Analyzer a = new AnonymousAnalyzer1(exclusionSet);
        CheckOneTerm(a, "sängerinnen", "sängerinnen");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer source = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            TokenStream sink = new SetKeywordMarkerFilter(source, exclusionSet);
            return new TokenStreamComponents(source, new GermanMinimalStemFilter(sink));
        }

        private readonly CharArraySet exclusionSet;
        public AnonymousAnalyzer1(CharArraySet exclusionSet)
        {
            this.exclusionSet = exclusionSet;
        }
    }

    /// <summary>
    /// Test against a vocabulary from the reference impl
    /// </summary>
    public virtual void TestVocabulary()
    {
        AssertVocabulary(analyzer, GetDataPath("deminimaltestdata.zip"), "deminimal.txt");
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
        Analyzer a = new AnonymousAnalyzer2();
        CheckOneTerm(a, "", "");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new GermanMinimalStemFilter(tokenizer));
        }
    }
}
