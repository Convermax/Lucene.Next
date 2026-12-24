using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Sr;

public class TestSerbianNormalizationFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestStemming()
    {
        TextReader reader = new StringReader("đura");
        TokenStream stream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(stream)).SetReader(reader);
        stream = TokenFilterFactory("SerbianNormalization").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "djura" });
    }

    public virtual void TestRegularStemming()
    {
        TextReader reader = new StringReader("ђура");
        TokenStream stream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(stream)).SetReader(reader);
        stream = TokenFilterFactory("SerbianNormalization", "haircut", "regular").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "đura" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("SerbianNormalization", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
