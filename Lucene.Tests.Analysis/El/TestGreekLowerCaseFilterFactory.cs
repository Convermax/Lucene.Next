using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.El;

public class TestGreekLowerCaseFilterFactory : BaseTokenStreamFactoryTestCase
{
    /// <summary>
    /// Ensure the filter actually lowercases (and a bit more) greek text.
    /// </summary>
    public virtual void TestNormalization()
    {
        System.IO.TextReader reader = new System.IO.StringReader("Μάϊος ΜΆΪΟΣ");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("GreekLowerCase").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "μαιοσ", "μαιοσ" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("GreekLowerCase", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
