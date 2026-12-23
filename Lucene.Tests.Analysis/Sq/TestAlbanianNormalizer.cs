using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Tests.Analysis;
using System.IO;

namespace Lucene.Analysis.Sq;

/// <summary>Test <see cref="AlbanianNormalizer"/></summary>
public class TestAlbanianNormalizer : BaseTokenStreamTestCase
{
    public virtual void TestDiacritics()
    {
        Check("është", "eshte");
        Check("çfarë", "qfare");
        Check("mëshirëbërës", "meshireberes");
        Check("ÇËSHTJE", "QESHTJE");
    }

    public virtual void TestCombiningMarks()
    {
        Check("e\u0308shte\u0308", "eshte");
        Check("c\u0327fare\u0308", "qfare");
        Check("a\u0302sht", "asht");
    }

    public virtual void TestGhegVowels()
    {
        Check("âsht", "asht");
        Check("nânë", "nane");
        Check("shqypnîs", "shqypnis");
        Check("kênë", "kene");
        Check("hûni", "huni");
        Check("ÂSHT", "ASHT");
        // acute accents mark long vowels in the same tradition (Lahuta e Malcís)
        Check("malcís", "malqis");
        Check("lirís", "liris");
        Check("kángë", "kange");
    }

    public virtual void TestKeyboardSpellings()
    {
        Check("çdo", "qdo");
        Check("cdo", "qdo");
        Check("qdo", "qdo");
        Check("kryeneç", "kryeneq");
        Check("kryenec", "kryeneq");
        Check("kryeneq", "kryeneq");
        Check("çështje", "qeshtje");
        Check("ceshtje", "qeshtje");
        Check("qeshtje", "qeshtje");
        Check("mençur", "menqur");
    }

    public virtual void TestRealCIsKept()
    {
        Check("kec", "kec");
        Check("kecat", "kecat");
        Check("Kec", "Kec");
        Check("cili", "cili");
        Check("cilët", "cilet");
        Check("secili", "secili");
        Check("copë", "cope");
        Check("forcë", "force");
        Check("caktuar", "caktuar");
        Check("shumica", "shumica");
        Check("ca", "ca");
        Check("care", "qare");
        Check("cdo", "qdo");
        Check("kryenec", "kryeneq");
        // xh is not folded to gj: xhenet (paradise) would stem into gjen (to find)
        Check("xhenet", "xhenet");
        Check("gjenet", "gjenet");
    }

    public virtual void TestApostrophes()
    {
        Check("kur'an", "kuran");
        Check("kur\u2019an", "kuran");
        Check("kur\u02BCan", "kuran");
        Check("pa'pa'pa", "papapa");
    }

    public virtual void TestElidedClitics()
    {
        Check("ç'është", "eshte");
        Check("s'ka", "ka");
        Check("t'i", "i");
        Check("m'u", "u");
        Check("q'u", "u");
        Check("n'atë", "ate");
        Check("s'a", "a");
        // nothing after the apostrophe: just drop it
        Check("s'", "s");
    }

    public virtual void TestUnchanged()
    {
        Check("durim", "durim");
        Check("shqiperi", "shqiperi");
    }

    private void Check(string input, string expected)
    {
        Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        tokenizer.SetReader(new StringReader(input));
        TokenFilter tf = new AlbanianNormalizationFilter(tokenizer);
        AssertTokenStreamContents(tf, new string[] { expected });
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
            return new TokenStreamComponents(tokenizer, new AlbanianNormalizationFilter(tokenizer));
        }
    }
}
