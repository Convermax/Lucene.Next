using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Tr;

public class TestApostropheFilterFactory : BaseTokenStreamFactoryTestCase
{
    /// <summary>
    /// Ensure the filter actually removes characters after an apostrophe.
    /// </summary>
    public virtual void TestApostrophes()
    {
        System.IO.TextReader reader = new System.IO.StringReader("Türkiye'de 2003'te Van Gölü'nü gördüm");
        TokenStream stream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(stream)).SetReader(reader);
        stream = TokenFilterFactory("Apostrophe").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "Türkiye", "2003", "Van", "Gölü", "gördüm" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("Apostrophe", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameter(s):"));
    }
}
