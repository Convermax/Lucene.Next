using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.De;

public class TestGermanLightStemFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestStemming()
    {
        System.IO.TextReader reader = new System.IO.StringReader("häuser");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("GermanLightStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "haus" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("GermanLightStem", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
