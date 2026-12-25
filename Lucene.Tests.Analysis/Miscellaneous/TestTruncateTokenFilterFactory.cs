using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Miscellaneous;

public class TestTruncateTokenFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestCharTruncating()
    {
        TestCharTruncating(TruncateTokenFilterFactory.TruncateAfterCharsKey);
        TestCharTruncating(null);
    }

    private void TestCharTruncating(string param)
    {
        TextReader reader = new StringReader("abcdefg 1234567 ABCDEFG abcde abc 12345 123 1234567 1234😃5");
        var tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
        tokenizer.SetReader(reader);
        TokenStream stream = (param == null ? TokenFilterFactory("truncate", Version.Lucene10_0_0) : TokenFilterFactory("Truncate", Version.Lucene10_0_0, param, "5")).Create(tokenizer);
        AssertTokenStreamContents(stream, new string[] { "abcde", "12345", "ABCDE", "abcde", "abc", "12345", "123", "12345", "1234" + "😃".CharAt(0) });
    }

    public virtual void TestCodePointTruncating()
    {
        TestCodePointTruncating(TruncateTokenFilterFactory.TruncateAfterCodepointsKey);
        TestCodePointTruncating(null);
    }

    public virtual void TestCodePointTruncating(string param)
    {
        TextReader reader = new StringReader("abcdefg 1234567 ABCDEFG abcde abc 12345 123 1234😃5 1 😃 😃12345 😃😃 😃😃😃 😃😃😃😃 😃😃😃😃😃 😃😃😃😃😃😃");
        var tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
        tokenizer.SetReader(reader);
        TokenStream stream = (param == null ? TokenFilterFactory("truncate", Version.Latest) : TokenFilterFactory("Truncate", Version.Latest, param, "5")).Create(tokenizer);
        AssertTokenStreamContents(stream, new string[] { "abcde", "12345", "ABCDE", "abcde", "abc", "12345", "123", "1234😃", "1", "😃", "😃1234", "😃😃", "😃😃😃", "😃😃😃😃", "😃😃😃😃😃", "😃😃😃😃😃" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            TokenFilterFactory("Truncate", TruncateTokenFilterFactory.TruncateAfterCodepointsKey, "5", "bogusArg", "bogusValue");
        });
        AssertTrue(expected.GetMessage().Contains("Unknown parameter(s):"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            TokenFilterFactory("Truncate", TruncateTokenFilterFactory.TruncateAfterCodepointsKey, "5", TruncateTokenFilterFactory.TruncateAfterCharsKey, "6");
        });
        AssertTrue(expected.GetMessage().Contains("Can only give one of the following parameters:"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            TokenFilterFactory("Truncate", "prefixLength", "3");
        });
        string msg = expected.GetMessage();
        int idx1 = msg.IndexOf("Unknown parameter(s):", StringComparison.Ordinal);
        int idx2 = msg.IndexOf("prefixLength", StringComparison.Ordinal);
        AssertTrue(idx1 >= 0 && idx2 > idx1);
    }

    /// <summary>
    /// Test that negative prefix length result in exception
    /// </summary>
    public virtual void TestNonPositivePrefixLengthArgument()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            TokenFilterFactory("Truncate", TruncateTokenFilterFactory.TruncateAfterCodepointsKey, "-5");
        });
        AssertTrue(expected.GetMessage().Contains(TruncateTokenFilterFactory.TruncateAfterCodepointsKey + " parameter must be a positive number: -5"));
    }
}
