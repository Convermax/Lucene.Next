using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Miscellaneous;

public class TestTrimFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestTrimming()
    {
        System.IO.TextReader reader = new System.IO.StringReader("trim me    ");
        TokenStream stream = KeywordMockTokenizer(reader);
        stream = TokenFilterFactory("Trim").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "trim me" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("Trim", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
