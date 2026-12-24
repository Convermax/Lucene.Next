using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Cjk;

public class TestCJKWidthCharFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void Test()
    {
        System.IO.TextReader reader = CharFilterFactory("cjkWidth").Create(new System.IO.StringReader("Ｔｅｓｔ １２３４"));
        TokenStream stream = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(stream, new string[] { "Test", "1234" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            CharFilterFactory("cjkWidth", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
