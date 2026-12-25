using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Miscellaneous;

public class TestCodepointCountFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestPositionIncrements()
    {
        TextReader reader = new StringReader("foo foobar super-duper-trooper");
        TokenStream stream = new MockTokenizer(MockTokenizer.Whitespace, false);
        ((Tokenizer)stream).SetReader(reader);
        stream = TokenFilterFactory("CodepointCount", "min", "4", "max", "10").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "foobar" }, new int[] { 2 });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            TokenFilterFactory("CodepointCount", "min", "4", "max", "5", "bogusArg", "bogusValue");
        });
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }

    /// <summary>
    /// Test that invalid arguments result in exception
    /// </summary>
    public virtual void TestInvalidArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            TextReader reader = new StringReader("foo foobar super-duper-trooper");
            TokenStream stream = new MockTokenizer(MockTokenizer.Whitespace, false);
            ((Tokenizer)stream).SetReader(reader);
            TokenFilterFactory("CodepointCount", CodepointCountFilterFactory.MinKey, "5", CodepointCountFilterFactory.MaxKey, "4").Create(stream);
        });
        AssertTrue(expected.GetMessage().Contains("maximum length must not be greater than minimum length"));
    }
}
