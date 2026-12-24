using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Miscellaneous;

public class TestMiscellaneousFactories : BaseTokenStreamFactoryTestCase
{
    /// <summary>
    /// Ensure the ASCIIFoldingFilterFactory works
    /// </summary>
    public virtual void TestASCIIFolding()
    {
        System.IO.TextReader reader = new System.IO.StringReader("Česká");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("ASCIIFolding").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "Ceska" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("ASCIIFolding", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
