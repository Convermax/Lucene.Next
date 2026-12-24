using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.No;

public class TestNorwegianLightStemFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestStemming()
    {
        System.IO.TextReader reader = new System.IO.StringReader("epler eple");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("NorwegianLightStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "epl", "epl" });
    }

    /// <summary>
    /// Test stemming with variant set explicitly to Bokmål
    /// </summary>
    public virtual void TestBokmaalStemming()
    {
        System.IO.TextReader reader = new System.IO.StringReader("epler eple");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("NorwegianLightStem", "variant", "nb").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "epl", "epl" });
    }

    /// <summary>
    /// Test stemming with variant set explicitly to Nynorsk
    /// </summary>
    public virtual void TestNynorskStemming()
    {
        System.IO.TextReader reader = new System.IO.StringReader("gutar gutane");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("NorwegianLightStem", "variant", "nn").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "gut", "gut" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("NorwegianLightStem", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
