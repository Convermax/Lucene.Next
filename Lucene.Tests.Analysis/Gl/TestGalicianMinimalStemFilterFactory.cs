using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Gl;

public class TestGalicianMinimalStemFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestStemming()
    {
        System.IO.TextReader reader = new System.IO.StringReader("elefantes");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("GalicianMinimalStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "elefante" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("GalicianMinimalStem", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
