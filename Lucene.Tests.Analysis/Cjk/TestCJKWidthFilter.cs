using Lucene.Analysis.Core;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Cjk;

public class TestCJKWidthFilter : BaseTokenStreamTestCase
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
            return new TokenStreamComponents(source, new CJKWidthFilter(source));
        }
    }

    public override void Dispose()
    {
        analyzer.Dispose();
        base.Dispose();
    }

    /// <summary>
    /// Full-width ASCII forms normalized to half-width (basic latin)
    /// </summary>
    public virtual void TestFullWidthASCII()
    {
        AssertAnalyzesTo(analyzer, "Ｔｅｓｔ １２３４", new string[] { "Test", "1234" }, new int[] { 0, 5 }, new int[] { 4, 9 });
    }

    /// <summary>
    /// Half-width katakana forms normalized to standard katakana. A bit trickier in some cases, since
    /// half-width forms are decomposed and voice marks need to be recombined with a preceding base
    /// form.
    /// </summary>
    public virtual void TestHalfWidthKana()
    {
        AssertAnalyzesTo(analyzer, "ｶﾀｶﾅ", new string[] { "カタカナ" });
        AssertAnalyzesTo(analyzer, "ｳﾞｨｯﾂ", new string[] { "ヴィッツ" });
        AssertAnalyzesTo(analyzer, "ﾊﾟﾅｿﾆｯｸ", new string[] { "パナソニック" });
    }

    public virtual void TestRandomData()
    {
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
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
            return new TokenStreamComponents(tokenizer, new CJKWidthFilter(tokenizer));
        }
    }
}
