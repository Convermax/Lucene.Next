using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.En;

public class TestPorterStemFilterFactory : BaseTokenStreamFactoryTestCase
{
    /// <summary>
    /// Ensure the filter actually stems text.
    /// </summary>
    public virtual void TestStemming()
    {
        System.IO.TextReader reader = new System.IO.StringReader("dogs");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("PorterStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "dog" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("PorterStem", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
