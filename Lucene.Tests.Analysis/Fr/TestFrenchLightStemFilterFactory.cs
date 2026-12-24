using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Fr;

public class TestFrenchLightStemFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestStemming()
    {
        System.IO.TextReader reader = new System.IO.StringReader("administrativement");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("FrenchLightStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "administratif" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("FrenchLightStem", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
