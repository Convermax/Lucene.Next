using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Miscellaneous;

using Version = Lucene.Util.Version;

public class TestTruncateTokenFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestCharTruncating()
    {
        TestCharTruncating(TruncateTokenFilterFactory.TRUNCATE_AFTER_CHARS_KEY);
        TestCharTruncating(null);
    }

    private void TestCharTruncating(string param)
    {
        System.IO.TextReader reader = new System.IO.StringReader("abcdefg 1234567 ABCDEFG abcde abc 12345 123 1234567 1234😃5");
        var tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        tokenizer.SetReader(reader);
        TokenStream stream = (param == null ? TokenFilterFactory("truncate", Version.LUCENE_10_0_0) : TokenFilterFactory("Truncate", Version.LUCENE_10_0_0, param, "5")).Create(tokenizer);
        AssertTokenStreamContents(stream, new string[] { "abcde", "12345", "ABCDE", "abcde", "abc", "12345", "123", "12345", "1234" + "😃".CharAt(0) });
    }

    public virtual void TestCodePointTruncating()
    {
        TestCodePointTruncating(TruncateTokenFilterFactory.TRUNCATE_AFTER_CODEPOINTS_KEY);
        TestCodePointTruncating(null);
    }

    public virtual void TestCodePointTruncating(string param)
    {
        System.IO.TextReader reader = new System.IO.StringReader("abcdefg 1234567 ABCDEFG abcde abc 12345 123 1234😃5 1 😃 😃12345 😃😃 😃😃😃 😃😃😃😃 😃😃😃😃😃 😃😃😃😃😃😃");
        var tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        tokenizer.SetReader(reader);
        TokenStream stream = (param == null ? TokenFilterFactory("truncate", Version.LATEST) : TokenFilterFactory("Truncate", Version.LATEST, param, "5")).Create(tokenizer);
        AssertTokenStreamContents(stream, new string[] { "abcde", "12345", "ABCDE", "abcde", "abc", "12345", "123", "1234😃", "1", "😃", "😃1234", "😃😃", "😃😃😃", "😃😃😃😃", "😃😃😃😃😃", "😃😃😃😃😃" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("Truncate", TruncateTokenFilterFactory.TRUNCATE_AFTER_CODEPOINTS_KEY, "5", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameter(s):"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("Truncate", TruncateTokenFilterFactory.TRUNCATE_AFTER_CODEPOINTS_KEY, "5", TruncateTokenFilterFactory.TRUNCATE_AFTER_CHARS_KEY, "6");
        }));
        AssertTrue(expected.GetMessage().Contains("Can only give one of the following parameters:"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("Truncate", "prefixLength", "3");
        }));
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
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("Truncate", TruncateTokenFilterFactory.TRUNCATE_AFTER_CODEPOINTS_KEY, "-5");
        }));
        AssertTrue(expected.GetMessage().Contains(TruncateTokenFilterFactory.TRUNCATE_AFTER_CODEPOINTS_KEY + " parameter must be a positive number: -5"));
    }
}
