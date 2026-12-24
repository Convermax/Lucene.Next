using Lucene.Analysis.Core;
using Lucene.Analysis.Miscellaneous;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Gl;

public class TestGalicianMinimalStemFilter : BaseTokenStreamTestCase
{
    private Analyzer a;
    public override void SetUp()
    {
        base.SetUp();
        a = new AnonymousAnalyzer();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new GalicianMinimalStemFilter(tokenizer));
        }
    }

    public override void Dispose()
    {
        a.Dispose();
        base.Dispose();
    }

    public virtual void TestPlural()
    {
        CheckOneTerm(a, "elefantes", "elefante");
        CheckOneTerm(a, "elefante", "elefante");
        CheckOneTerm(a, "kalóres", "kalór");
        CheckOneTerm(a, "kalór", "kalór");
    }

    public virtual void TestExceptions()
    {
        CheckOneTerm(a, "mas", "mas");
        CheckOneTerm(a, "barcelonês", "barcelonês");
    }

    public virtual void TestKeyword()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("elefantes"), false);
        Analyzer a = new AnonymousAnalyzer1(exclusionSet);
        CheckOneTerm(a, "elefantes", "elefantes");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer source = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            TokenStream sink = new SetKeywordMarkerFilter(source, exclusionSet);
            return new TokenStreamComponents(source, new GalicianMinimalStemFilter(sink));
        }

        private readonly CharArraySet exclusionSet;
        public AnonymousAnalyzer1(CharArraySet exclusionSet)
        {
            this.exclusionSet = exclusionSet;
        }
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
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
            return new TokenStreamComponents(tokenizer, new GalicianMinimalStemFilter(tokenizer));
        }
    }
}
