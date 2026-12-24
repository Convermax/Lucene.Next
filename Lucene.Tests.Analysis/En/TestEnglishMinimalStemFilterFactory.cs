using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.En;

public class TestEnglishMinimalStemFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestStemming()
    {
        System.IO.TextReader reader = new System.IO.StringReader("bricks");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("EnglishMinimalStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "brick" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("EnglishMinimalStem", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
