using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Sv;

public class TestSwedishLightStemFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestStemming()
    {
        System.IO.TextReader reader = new System.IO.StringReader("äpplen äpple");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("SwedishLightStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "äppl", "äppl" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("SwedishLightStem", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
