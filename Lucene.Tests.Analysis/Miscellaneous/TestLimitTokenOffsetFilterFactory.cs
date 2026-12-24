using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Miscellaneous;

public class TestLimitTokenOffsetFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void Test()
    {
        foreach (bool consumeAll in new bool[]
        {
            true,
            false
        }

        )
        {
            System.IO.TextReader reader = new System.IO.StringReader("A1 B2 C3 D4 E5 F6");
            MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            tokenizer.SetReader(reader);
            tokenizer.SetEnableChecks(consumeAll);
            TokenStream stream = tokenizer;
            stream = TokenFilterFactory("LimitTokenOffset", LimitTokenOffsetFilterFactory.MAX_START_OFFSET, "3", LimitTokenOffsetFilterFactory.CONSUME_ALL_TOKENS_KEY, Convert.ToString(consumeAll)).Create(stream);
            AssertTokenStreamContents(stream, new string[] { "A1", "B2" });
        }
    }

    public virtual void TestRequired()
    {
        // param is required
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("LimitTokenOffset");
        }));
        AssertTrue("exception doesn't mention param: " + expected.GetMessage(), 0 < expected.GetMessage().IndexOf(LimitTokenOffsetFilterFactory.MAX_START_OFFSET));
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("LimitTokenOffset", LimitTokenOffsetFilterFactory.MAX_START_OFFSET, "3", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
