using Lucene.Analysis.Core;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Ckb;

public class TestSoraniNormalizationFilter : BaseTokenStreamTestCase
{
    internal Analyzer a;
    public override void SetUp()
    {
        base.SetUp();
        a = new AnonymousAnalyzer();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.Keyword, false);
            return new TokenStreamComponents(tokenizer, new SoraniNormalizationFilter(tokenizer));
        }
    }

    public override void Dispose()
    {
        a.Dispose();
        base.Dispose();
    }

    public virtual void TestY()
    {
        CheckOneTerm(a, "ي", "ی");
        CheckOneTerm(a, "ى", "ی");
        CheckOneTerm(a, "ی", "ی");
    }

    public virtual void TestK()
    {
        CheckOneTerm(a, "ك", "ک");
        CheckOneTerm(a, "ک", "ک");
    }

    public virtual void TestH()
    {
        // initial
        CheckOneTerm(a, "ه‌", "ە");
        // medial
        CheckOneTerm(a, "ه‌ک", "ەک");
        CheckOneTerm(a, "ھ", "ه");
        CheckOneTerm(a, "ة", "ە");
    }

    public virtual void TestFinalH()
    {
        // always (and in final form by def), so frequently omitted
        CheckOneTerm(a, "ههه", "ههە");
    }

    public virtual void TestRR()
    {
        CheckOneTerm(a, "ڒ", "ڕ");
    }

    public virtual void TestInitialRR()
    {
        // always, so frequently omitted
        CheckOneTerm(a, "ررر", "ڕرر");
    }

    public virtual void TestRemove()
    {
        CheckOneTerm(a, "ـ", "");
        CheckOneTerm(a, "ً", "");
        CheckOneTerm(a, "ٌ", "");
        CheckOneTerm(a, "ٍ", "");
        CheckOneTerm(a, "َ", "");
        CheckOneTerm(a, "ُ", "");
        CheckOneTerm(a, "ِ", "");
        CheckOneTerm(a, "ّ", "");
        CheckOneTerm(a, "ْ", "");
        // we peek backwards in this case to look for h+200C, ensure this works
        CheckOneTerm(a, "‌", "");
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
            return new TokenStreamComponents(tokenizer, new SoraniNormalizationFilter(tokenizer));
        }
    }
}
