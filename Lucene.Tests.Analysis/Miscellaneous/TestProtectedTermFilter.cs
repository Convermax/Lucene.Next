using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Miscellaneous;

public class TestProtectedTermFilter : BaseTokenStreamTestCase
{
    public virtual void TestBasic()
    {
        CannedTokenStream cts = new CannedTokenStream(new Token("Alice", 1, 0, 5), new Token("Bob", 1, 6, 9), new Token("Clara", 1, 10, 15), new Token("David", 1, 16, 21));
        CharArraySet protectedTerms = new CharArraySet(5, true);
        protectedTerms.Add("bob");
        TokenStream ts = new ProtectedTermFilter(protectedTerms, cts, s => new LowerCaseFilter(s));
        AssertTokenStreamContents(ts, new string[] { "alice", "Bob", "clara", "david" });
    }
}
