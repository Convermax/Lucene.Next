using Lucene.Analysis.Core;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Ro;

public class TestRomanianNormalizationFilter : BaseTokenStreamTestCase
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
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
            return new TokenStreamComponents(tokenizer, new RomanianNormalizationFilter(tokenizer));
        }
    }

    public override void Dispose()
    {
        a.Dispose();
        base.Dispose();
    }

    public virtual void TestSmallSCedilla()
    {
        CheckOneTerm(a, "aceşti", "acești");
    }

    public virtual void TestCapitalSCedilla()
    {
        CheckOneTerm(a, "ACEŞTI", "ACEȘTI");
    }

    public virtual void TestSmallTCedilla()
    {
        CheckOneTerm(a, "câţi", "câți");
    }

    public virtual void TestCapitalTCedilla()
    {
        CheckOneTerm(a, "CÂŢI", "CÂȚI");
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
            return new TokenStreamComponents(tokenizer, new RomanianNormalizationFilter(tokenizer));
        }
    }
}
