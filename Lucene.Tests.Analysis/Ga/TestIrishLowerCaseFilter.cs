using Lucene.Analysis.Core;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Ga;

public class TestIrishLowerCaseFilter : BaseTokenStreamTestCase
{
    /// <summary>
    /// Test lowercase
    /// </summary>
    public virtual void DoTestIrishLowerCaseFilter()
    {
        TokenStream stream = WhitespaceMockTokenizer("nAthair tUISCE hARD");
        IrishLowerCaseFilter filter = new IrishLowerCaseFilter(stream);
        AssertTokenStreamContents(filter, new string[] { "n-athair", "t-uisce", "hard" });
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
            return new TokenStreamComponents(tokenizer, new IrishLowerCaseFilter(tokenizer));
        }
    }
}
