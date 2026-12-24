using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Pt;

public class TestPortugueseStemFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestStemming()
    {
        System.IO.TextReader reader = new System.IO.StringReader("maluquice");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("PortugueseStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "maluc" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("PortugueseStem", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
