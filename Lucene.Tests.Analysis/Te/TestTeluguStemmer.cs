using Lucene.Analysis.Core;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Te;

public class TestTeluguStemmer : BaseTokenStreamTestCase
{
    /// <summary>
    /// Test plural forms
    /// </summary>
    public virtual void TestPlurals()
    {
        Check("వస్తువులు", "వస్తువు");
        Check("పన్నులు", "పన్ను");
    }

    /// <summary>
    /// Test some verb forms
    /// </summary>
    public virtual void TestVerbs()
    {
        Check("చేపిస్తున్నది", "చేపిస్తున్న");
        Check("చేపిస్తున్నడు", "చేపిస్తున్న");
    }

    private void Check(string input, string output)
    {
        Tokenizer tokenizer = WhitespaceMockTokenizer(input);
        TokenFilter tf = new TeluguStemFilter(tokenizer);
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
            return new TokenStreamComponents(tokenizer, new TeluguStemFilter(tokenizer));
        }
    }
}
