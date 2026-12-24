using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Cjk;

public class TestCJKWidthFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void Test()
    {
        TextReader reader = new StringReader("Ｔｅｓｔ １２３４");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("CJKWidth").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "Test", "1234" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("CJKWidth", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
