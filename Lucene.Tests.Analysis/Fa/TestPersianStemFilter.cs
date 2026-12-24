using Lucene.Analysis.Core;
using Lucene.Analysis.Miscellaneous;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Fa;

public class TestPersianStemFilter : BaseTokenStreamTestCase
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
            Tokenizer source = new MockTokenizer();
            return new TokenStreamComponents(source, new PersianStemFilter(source));
        }
    }

    public override void Dispose()
    {
        a.Dispose();
        base.Dispose();
    }

    public virtual void TestAnSuffix()
    {
        CheckOneTerm(a, "دوستان", "دوست");
    }

    public virtual void TestHaSuffix()
    {
        CheckOneTerm(a, "كتابها", "كتاب");
    }

    public virtual void TestAtSuffix()
    {
        CheckOneTerm(a, "جامدات", "جامد");
    }

    public virtual void TestYeeSuffix()
    {
        CheckOneTerm(a, "عليرضايي", "عليرضا");
    }

    public virtual void TestYeSuffix()
    {
        CheckOneTerm(a, "شادماني", "شادمان");
    }

    public virtual void TestTarSuffix()
    {
        CheckOneTerm(a, "باحالتر", "باحال");
    }

    public virtual void TestTarinSuffix()
    {
        CheckOneTerm(a, "خوبترين", "خوب");
    }

    public virtual void TestShouldntStem()
    {
        CheckOneTerm(a, "كباب", "كباب");
    }

    public virtual void TestNonArabic()
    {
        CheckOneTerm(a, "English", "english");
    }

    public virtual void TestWithKeywordAttribute()
    {
        CharArraySet set = new CharArraySet(1, true);
        set.Add("ساهدهات");
        MockTokenizer tokenStream = WhitespaceMockTokenizer("ساهدهات");
        PersianStemFilter filter = new PersianStemFilter(new SetKeywordMarkerFilter(tokenStream, set));
        AssertTokenStreamContents(filter, new string[] { "ساهدهات" });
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
            return new TokenStreamComponents(tokenizer, new PersianStemFilter(tokenizer));
        }
    }
}
