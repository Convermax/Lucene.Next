using Lucene.Analysis.Core;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Te;

public class TestTeluguNormalizer : BaseTokenStreamTestCase
{
    /// <summary>
    /// Long matras should be shortened.
    /// </summary>
    public virtual void TestMatra()
    {
        Check("పదాలూ", "పదాలు");
        Check("అబ్బాయీ", "అబ్బాయి");
    }

    public virtual void TestVowels()
    {
        // removal of visarga (ః)
        Check("ఃౌైాిు", "ౌైాిు");
        // vowel shortening
        Check("ఔఐఆఈఊ", "ఓఏఅఇఉ");
    }

    private void Check(string input, string output)
    {
        Tokenizer tokenizer = WhitespaceMockTokenizer(input);
        TokenFilter tf = new TeluguNormalizationFilter(tokenizer);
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
            return new TokenStreamComponents(tokenizer, new TeluguNormalizationFilter(tokenizer));
        }
    }
}
