using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Util;

public class TestElisionFilterFactory : BaseTokenStreamFactoryTestCase
{
    /// <summary>
    /// Ensure the filter actually normalizes text.
    /// </summary>
    public virtual void TestElision()
    {
        TextReader reader = new StringReader("l'avion");
        TokenStream stream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(stream)).SetReader(reader);
        stream = TokenFilterFactory("Elision", "articles", "frenchArticles.txt").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "avion" });
    }

    /// <summary>
    /// Test creating an elision filter without specifying any articles
    /// </summary>
    public virtual void TestDefaultArticles()
    {
        TextReader reader = new StringReader("l'avion");
        TokenStream stream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(stream)).SetReader(reader);
        stream = TokenFilterFactory("Elision").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "avion" });
    }

    /// <summary>
    /// Test setting ignoreCase=true
    /// </summary>
    public virtual void TestCaseInsensitive()
    {
        TextReader reader = new StringReader("L'avion");
        TokenStream stream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(stream)).SetReader(reader);
        stream = TokenFilterFactory("Elision", "articles", "frenchArticles.txt", "ignoreCase", "true").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "avion" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("Elision", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
