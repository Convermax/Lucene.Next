using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Miscellaneous;

public class TestTypeAsSynonymFilterFactory : BaseTokenStreamFactoryTestCase
{
    private static readonly Token[] Tokens = new[]
    {
        Token("Visit", "<ALPHANUM>"),
        Token("example.com", "<URL>")
    };
    public virtual void TestBasic()
    {
        TokenStream stream = new CannedTokenStream(Tokens);
        stream = TokenFilterFactory("TypeAsSynonym").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "Visit", "<ALPHANUM>", "example.com", "<URL>" }, null, null, new string[] { "<ALPHANUM>", "<ALPHANUM>", "<URL>", "<URL>" }, new int[] { 1, 0, 1, 0 });
    }

    public virtual void TestPrefix()
    {
        TokenStream stream = new CannedTokenStream(Tokens);
        stream = TokenFilterFactory("TypeAsSynonym", "prefix", "_type_").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "Visit", "_type_<ALPHANUM>", "example.com", "_type_<URL>" }, null, null, new string[] { "<ALPHANUM>", "<ALPHANUM>", "<URL>", "<URL>" }, new int[] { 1, 0, 1, 0 });
    }

    public virtual void TestIgnore()
    {
        TokenStream stream = new CannedTokenStream(Tokens);
        stream = TokenFilterFactory("typeAsSynonym", "prefix", "_type_", "ignore", "<ALPHANUM>").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "Visit", "example.com", "_type_<URL>" }, null, null, new string[] { "<ALPHANUM>", "<URL>", "<URL>" }, new int[] { 1, 1, 0 });
    }

    private static Token Token(string term, string type)
    {
        Token token = new Token();
        token.SetEmpty();
        token.Append(term);
        token.SetType(type);
        return token;
    }
}
