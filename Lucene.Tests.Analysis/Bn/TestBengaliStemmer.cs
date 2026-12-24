using Lucene.Analysis.Core;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Bn;

public class TestBengaliStemmer : BaseTokenStreamTestCase
{
    /// <summary>
    /// Testing few verbal words
    /// </summary>
    public virtual void TestVerbsInShadhuForm()
    {
        Check("করেছিলাম", "কর");
        Check("করিতেছিলে", "কর");
        Check("খাইতাম", "খাই");
        Check("যাইবে", "যা");
    }

    public virtual void TestVerbsInCholitoForm()
    {
        Check("করছিলাম", "কর");
        Check("করছিলে", "কর");
        Check("করতাম", "কর");
        Check("যাব", "যা");
        Check("যাবে", "যা");
        Check("করি", "কর");
        Check("করো", "কর");
    }

    public virtual void TestNouns()
    {
        Check("মেয়েরা", "মে");
        Check("মেয়েদেরকে", "মে");
        Check("মেয়েদের", "মে");
        Check("একটি", "এক");
        Check("মানুষগুলি", "মানুষ");
    }

    private void Check(string input, string output)
    {
        Tokenizer tokenizer = WhitespaceMockTokenizer(input);
        TokenFilter tf = new BengaliStemFilter(tokenizer);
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
            return new TokenStreamComponents(tokenizer, new BengaliStemFilter(tokenizer));
        }
    }
}
