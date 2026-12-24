using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Cz;

public class TestCzechStemFilterFactory : BaseTokenStreamFactoryTestCase
{
    /// <summary>
    /// Ensure the filter actually stems text.
    /// </summary>
    public virtual void TestStemming()
    {
        System.IO.TextReader reader = new System.IO.StringReader("angličtí");
        TokenStream stream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(stream)).SetReader(reader);
        stream = TokenFilterFactory("CzechStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "anglick" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("CzechStem", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
