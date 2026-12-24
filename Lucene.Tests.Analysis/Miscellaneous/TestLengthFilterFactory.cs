using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Miscellaneous;

public class TestLengthFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestPositionIncrements()
    {
        System.IO.TextReader reader = new System.IO.StringReader("foo foobar super-duper-trooper");
        TokenStream stream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(stream)).SetReader(reader);
        stream = TokenFilterFactory("Length", LengthFilterFactory.MIN_KEY, "4", LengthFilterFactory.MAX_KEY, "10").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "foobar" }, new int[] { 2 });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("Length", LengthFilterFactory.MIN_KEY, "4", LengthFilterFactory.MAX_KEY, "5", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }

    /// <summary>
    /// Test that invalid arguments result in exception
    /// </summary>
    public virtual void TestInvalidArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            System.IO.TextReader reader = new System.IO.StringReader("foo foobar super-duper-trooper");
            TokenStream stream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            ((Tokenizer)(stream)).SetReader(reader);
            TokenFilterFactory("Length", LengthFilterFactory.MIN_KEY, "5", LengthFilterFactory.MAX_KEY, "4").Create(stream);
        }));
        AssertTrue(expected.GetMessage().Contains("maximum length must not be greater than minimum length"));
    }
}
