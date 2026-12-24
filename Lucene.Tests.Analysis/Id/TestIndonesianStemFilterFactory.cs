using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Id;

public class TestIndonesianStemFilterFactory : BaseTokenStreamFactoryTestCase
{
    /// <summary>
    /// Ensure the filter actually stems text.
    /// </summary>
    public virtual void TestStemming()
    {
        System.IO.TextReader reader = new System.IO.StringReader("dibukukannya");
        TokenStream stream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(stream)).SetReader(reader);
        stream = TokenFilterFactory("IndonesianStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "buku" });
    }

    /// <summary>
    /// Test inflectional-only mode
    /// </summary>
    public virtual void TestStemmingInflectional()
    {
        System.IO.TextReader reader = new System.IO.StringReader("dibukukannya");
        TokenStream stream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(stream)).SetReader(reader);
        stream = TokenFilterFactory("IndonesianStem", "stemDerivational", "false").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "dibukukan" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("IndonesianStem", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
