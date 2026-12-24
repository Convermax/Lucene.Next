using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Gl;

public class TestGalicianStemFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestStemming()
    {
        System.IO.TextReader reader = new System.IO.StringReader("cariñosa");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("GalicianStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "cariñ" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("GalicianStem", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
