using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Tr;

public class TestTurkishLowerCaseFilterFactory : BaseTokenStreamFactoryTestCase
{
    /// <summary>
    /// Ensure the filter actually lowercases text.
    /// </summary>
    public virtual void TestCasing()
    {
        System.IO.TextReader reader = new System.IO.StringReader("AĞACI");
        TokenStream stream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(stream)).SetReader(reader);
        stream = TokenFilterFactory("TurkishLowerCase").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "ağacı" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("TurkishLowerCase", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
