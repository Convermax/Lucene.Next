using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Core;

public class TestDecimalDigitFilterFactory : BaseTokenStreamFactoryTestCase
{
    /// <summary>
    /// Ensure the filter actually normalizes digits.
    /// </summary>
    public virtual void TestNormalization()
    {
        System.IO.TextReader reader = new System.IO.StringReader("١٢٣٤");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("DecimalDigit").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "1234" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("DecimalDigit", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
