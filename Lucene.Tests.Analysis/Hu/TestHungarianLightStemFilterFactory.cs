using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Hu;

public class TestHungarianLightStemFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestStemming()
    {
        System.IO.TextReader reader = new System.IO.StringReader("házakat");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("HungarianLightStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "haz" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("HungarianLightStem", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
