using Lucene.Analysis.Core;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Miscellaneous;

public class TestLengthFilter : BaseTokenStreamTestCase
{
    public virtual void TestFilterWithPosIncr()
    {
        TokenStream stream = WhitespaceMockTokenizer("short toolong evenmuchlongertext a ab toolong foo");
        LengthFilter filter = new LengthFilter(stream, 2, 6);
        AssertTokenStreamContents(filter, new string[] { "short", "ab", "foo" }, new int[] { 1, 4, 2 });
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
            return new TokenStreamComponents(tokenizer, new LengthFilter(tokenizer, 0, 5));
        }
    }

    /// <summary>
    /// checking the validity of constructor arguments
    /// </summary>
    public virtual void TestIllegalArguments()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new LengthFilter(WhitespaceMockTokenizer("accept only valid arguments"), -4, -1);
        }));
    }
}
