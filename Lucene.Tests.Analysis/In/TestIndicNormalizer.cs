using Lucene.Analysis.Core;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.In;

public class TestIndicNormalizer : BaseTokenStreamTestCase
{
    /// <summary>
    /// Test some basic normalization
    /// </summary>
    public virtual void TestBasics()
    {
        Check("अाॅअाॅ", "ऑऑ");
        Check("अाॆअाॆ", "ऒऒ");
        Check("अाेअाे", "ओओ");
        Check("अाैअाै", "औऔ");
        Check("अाअा", "आआ");
        Check("अाैर", "और");
        // khanda-ta
        Check("ত্‍", "ৎ");
    }

    private void Check(string input, string output)
    {
        Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        tokenizer.SetReader(new System.IO.StringReader(input));
        TokenFilter tf = new IndicNormalizationFilter(tokenizer);
        AssertTokenStreamContents(tf, new string[] { output });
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
            return new TokenStreamComponents(tokenizer, new IndicNormalizationFilter(tokenizer));
        }
    }
}
