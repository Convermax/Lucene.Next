using Lucene.Analysis.Core;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Ar;

public class TestArabicNormalizationFilter : BaseTokenStreamTestCase
{
    public virtual void TestAlifMadda()
    {
        Check("آجن", "اجن");
    }

    public virtual void TestAlifHamzaAbove()
    {
        Check("أحمد", "احمد");
    }

    public virtual void TestAlifHamzaBelow()
    {
        Check("إعاذ", "اعاذ");
    }

    public virtual void TestAlifMaksura()
    {
        Check("بنى", "بني");
    }

    public virtual void TestTehMarbuta()
    {
        Check("فاطمة", "فاطمه");
    }

    public virtual void TestTatweel()
    {
        Check("روبرـــــت", "روبرت");
    }

    public virtual void TestFatha()
    {
        Check("مَبنا", "مبنا");
    }

    public virtual void TestKasra()
    {
        Check("علِي", "علي");
    }

    public virtual void TestDamma()
    {
        Check("بُوات", "بوات");
    }

    public virtual void TestFathatan()
    {
        Check("ولداً", "ولدا");
    }

    public virtual void TestKasratan()
    {
        Check("ولدٍ", "ولد");
    }

    public virtual void TestDammatan()
    {
        Check("ولدٌ", "ولد");
    }

    public virtual void TestSukun()
    {
        Check("نلْسون", "نلسون");
    }

    public virtual void TestShaddah()
    {
        Check("هتميّ", "هتمي");
    }

    private void Check(string input, string expected)
    {
        MockTokenizer tokenStream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        tokenStream.SetReader(new System.IO.StringReader(input));
        ArabicNormalizationFilter filter = new ArabicNormalizationFilter(tokenStream);
        AssertTokenStreamContents(filter, new string[] { expected });
    }

    public virtual void TestEmptyTerm()
    {
        Analyzer a = new AnonymousAnalyzer();
        CheckOneTerm(a, "", "");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new ArabicNormalizationFilter(tokenizer));
        }
    }
}
