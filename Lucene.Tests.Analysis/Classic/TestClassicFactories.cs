using System.Text;
using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Classic;

public class TestClassicFactories : BaseTokenStreamFactoryTestCase
{
    /// <summary>
    /// Test ClassicTokenizerFactory
    /// </summary>
    public virtual void TestClassicTokenizer()
    {
        System.IO.TextReader reader = new System.IO.StringReader("What's this thing do?");
        Tokenizer stream = TokenizerFactory("Classic").Create(NewAttributeFactory());
        stream.SetReader(reader);
        AssertTokenStreamContents(stream, new string[] { "What's", "this", "thing", "do" });
    }

    public virtual void TestClassicTokenizerMaxTokenLength()
    {
        StringBuilder builder = new StringBuilder();
        for (int i = 0; i < 100; ++i)
        {
            // 7 * 100 = 700 char "word"
            builder.Append("abcdefg");
        }

        string longWord = builder.ToString();
        string content = "one two three " + longWord + " four five six";
        System.IO.TextReader reader = new System.IO.StringReader(content);
        Tokenizer stream = TokenizerFactory("Classic", "maxTokenLength", "1000").Create(NewAttributeFactory());
        stream.SetReader(reader);
        AssertTokenStreamContents(stream, new string[] { "one", "two", "three", longWord, "four", "five", "six" });
    }

    /// <summary>
    /// Test ClassicFilterFactory
    /// </summary>
    public virtual void TestClassicFilter()
    {
        System.IO.TextReader reader = new System.IO.StringReader("What's this thing do?");
        Tokenizer tokenizer = TokenizerFactory("Classic").Create(NewAttributeFactory());
        tokenizer.SetReader(reader);
        TokenStream stream = TokenFilterFactory("Classic").Create(tokenizer);
        AssertTokenStreamContents(stream, new string[] { "What", "this", "thing", "do" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenizerFactory("Classic", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("Classic", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
