using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Miscellaneous;

public class TestDropIfFlaggedFilter : BaseTokenStreamTestCase
{
    /// <summary>
    /// Test the straight forward cases. When all flags match the token should be dropped
    /// </summary>
    public virtual void TestDropped()
    {
        Token token = new Token("foo", 0, 2);
        Token token2 = new Token("bar", 4, 6);
        Token token3 = new Token("baz", 8, 10);
        Token token4 = new Token("bam", 12, 14);
        // 000 no flags match
        token.SetFlags(0);
        // 001 one flag matches
        token2.SetFlags(1);
        // 010 no flags match
        token3.SetFlags(2);
        // 111 both flags match (drop)
        token4.SetFlags(7);
        TokenStream ts = new CannedTokenStream(token, token2, token3, token4);
        // 101
        ts = new DropIfFlaggedFilter(ts, 5);
        AssertTokenStreamContents(ts, new string[] { "foo", "bar", "baz" }, new int[] { 0, 4, 8 }, new int[] { 2, 6, 10 }, new int[] { 1, 1, 1 });
    }

    /// <summary>
    /// Test where the first and last token are dropped.
    /// </summary>
    public virtual void TestDroppedFirst()
    {
        Token token = new Token("foo", 0, 2);
        Token token2 = new Token("bar", 4, 6);
        Token token3 = new Token("baz", 8, 10);
        Token token4 = new Token("bam", 12, 14);
        // 100 flag matches (drop)
        token.SetFlags(4);
        // 001 no flags match
        token2.SetFlags(1);
        // 010 no flags match
        token3.SetFlags(2);
        // 111 flag matches (drop)
        token4.SetFlags(7);
        TokenStream ts = new CannedTokenStream(token, token2, token3, token4);
        ts = new DropIfFlaggedFilter(ts, 4);
        AssertTokenStreamContents(ts, new string[] { "bar", "baz" }, new int[] { 4, 8 }, new int[] { 6, 10 }, new int[] { 2, 1 });
    }
}
