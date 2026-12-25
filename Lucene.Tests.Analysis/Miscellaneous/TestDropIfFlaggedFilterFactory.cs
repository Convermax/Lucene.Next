using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Miscellaneous;

public class TestDropIfFlaggedFilterFactory : BaseTokenStreamFactoryTestCase
{
    private static readonly Token[] Tokens = new[]
    {
        Token("foo", 1, 0, 2),
        Token("bar", 3, 4, 6)
    };
    public virtual void TestFactory()
    {
        TokenStream stream = new CannedTokenStream(Tokens);
        TokenFilterFactory tokenFilterFactory = TokenFilterFactory("dropIfFlagged", "flags", "2");
        stream = tokenFilterFactory.Create(stream);
        AssertTokenStreamContents(stream, new string[] { "foo" }, null, null, new string[] { "word" }, new int[] { 1 });
    }

    private static Token Token(string term, int flags, int soff, int eoff)
    {
        Token token = new Token();
        token.SetEmpty();
        token.Append(term);
        token.SetFlags(flags);
        token.SetOffset(soff, eoff);
        return token;
    }
}
