using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Miscellaneous;

public class TestLengthFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestPositionIncrements()
    {
        TextReader reader = new StringReader("foo foobar super-duper-trooper");
        TokenStream stream = new MockTokenizer(MockTokenizer.Whitespace, false);
        ((Tokenizer)stream).SetReader(reader);
        stream = TokenFilterFactory("Length", LengthFilterFactory.MinKey, "4", LengthFilterFactory.MaxKey, "10").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "foobar" }, new int[] { 2 });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            TokenFilterFactory("Length", LengthFilterFactory.MinKey, "4", LengthFilterFactory.MaxKey, "5", "bogusArg", "bogusValue");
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
            TokenFilterFactory("Length", LengthFilterFactory.MinKey, "5", LengthFilterFactory.MaxKey, "4").Create(stream);
        });
        AssertTrue(expected.GetMessage().Contains("maximum length must not be greater than minimum length"));
    }
}
