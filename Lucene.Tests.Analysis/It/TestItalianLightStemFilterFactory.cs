using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.It;

public class TestItalianLightStemFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestStemming()
    {
        System.IO.TextReader reader = new System.IO.StringReader("ragazzo ragazzi");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("ItalianLightStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "ragazz", "ragazz" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("ItalianLightStem", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
