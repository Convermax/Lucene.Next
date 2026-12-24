using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Reverse;

public class TestReverseStringFilterFactory : BaseTokenStreamFactoryTestCase
{
    /// <summary>
    /// Ensure the filter actually reverses text.
    /// </summary>
    public virtual void TestReversing()
    {
        System.IO.TextReader reader = new System.IO.StringReader("simple test");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("ReverseString").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "elpmis", "tset" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("ReverseString", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
