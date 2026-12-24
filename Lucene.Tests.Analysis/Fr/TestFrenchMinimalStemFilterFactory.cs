using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Fr;

public class TestFrenchMinimalStemFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestStemming()
    {
        System.IO.TextReader reader = new System.IO.StringReader("chevaux");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("FrenchMinimalStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "cheval" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("FrenchMinimalStem", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
