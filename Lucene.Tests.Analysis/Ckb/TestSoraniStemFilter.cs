using Lucene.Analysis.Core;
using Lucene.Tests.Analysis;
using static Lucene.Tests.Analysis.VocabularyAssert;

namespace Lucene.Analysis.Ckb;

public class TestSoraniStemFilter : BaseTokenStreamTestCase
{
    internal Analyzer a;
    public override void SetUp()
    {
        base.SetUp();
        a = new SoraniAnalyzer();
    }

    public override void Dispose()
    {
        a.Dispose();
        base.Dispose();
    }

    public virtual void TestIndefiniteSingular()
    {
        // -ek
        CheckOneTerm(a, "پیاوێک", "پیاو");
        // -yek
        CheckOneTerm(a, "دەرگایەک", "دەرگا");
    }

    public virtual void TestDefiniteSingular()
    {
        // -aka
        CheckOneTerm(a, "پیاوەكە", "پیاو");
        // -ka
        CheckOneTerm(a, "دەرگاكە", "دەرگا");
    }

    public virtual void TestDemonstrativeSingular()
    {
        // -a
        CheckOneTerm(a, "کتاویە", "کتاوی");
        // -ya
        CheckOneTerm(a, "دەرگایە", "دەرگا");
    }

    public virtual void TestIndefinitePlural()
    {
        // -An
        CheckOneTerm(a, "پیاوان", "پیاو");
        // -yAn
        CheckOneTerm(a, "دەرگایان", "دەرگا");
    }

    public virtual void TestDefinitePlural()
    {
        // -akAn
        CheckOneTerm(a, "پیاوەکان", "پیاو");
        // -kAn
        CheckOneTerm(a, "دەرگاکان", "دەرگا");
    }

    public virtual void TestDemonstrativePlural()
    {
        // -Ana
        CheckOneTerm(a, "پیاوانە", "پیاو");
        // -yAna
        CheckOneTerm(a, "دەرگایانە", "دەرگا");
    }

    public virtual void TestEzafe()
    {
        // singular
        CheckOneTerm(a, "هۆتیلی", "هۆتیل");
        // indefinite
        CheckOneTerm(a, "هۆتیلێکی", "هۆتیل");
        // plural
        CheckOneTerm(a, "هۆتیلانی", "هۆتیل");
    }

    public virtual void TestPostpositions()
    {
        // -awa
        CheckOneTerm(a, "دوورەوە", "دوور");
        // -dA
        CheckOneTerm(a, "نیوەشەودا", "نیوەشەو");
        // -A
        CheckOneTerm(a, "سۆرانا", "سۆران");
    }

    public virtual void TestPossessives()
    {
        // -mAn
        CheckOneTerm(a, "پارەمان", "پارە");
        // -tAn
        CheckOneTerm(a, "پارەتان", "پارە");
        // -yAn
        CheckOneTerm(a, "پارەیان", "پارە");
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
            return new TokenStreamComponents(tokenizer, new SoraniStemFilter(tokenizer));
        }
    }

    /// <summary>
    /// test against a basic vocabulary file
    /// </summary>
    public virtual void TestVocabulary()
    {
        // top 8k words or so: freq > 1000
        // just normalization+stem, we are testing that the stemming doesn't break.
        Analyzer a = new AnonymousAnalyzer1();
        AssertVocabulary(a, GetDataPath("ckbtestdata.zip"), "testdata.txt");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, true);
            TokenStream stream = new SoraniNormalizationFilter(tokenizer);
            stream = new SoraniStemFilter(stream);
            return new TokenStreamComponents(tokenizer, stream);
        }
    }
}
