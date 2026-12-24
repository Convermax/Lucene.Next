using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Pattern;

public class TestPatternReplaceFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestReplaceAll()
    {
        System.IO.TextReader reader = new System.IO.StringReader("aabfooaabfooabfoob ab caaaaaaaaab");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("PatternReplace", "pattern", "a*b", "replacement", "-").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "-foo-foo-foo-", "-", "c-" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("PatternReplace", "pattern", "something", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
