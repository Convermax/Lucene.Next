using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Compound;

public class TestHyphenationCompoundWordTokenFilterFactory : BaseTokenStreamFactoryTestCase
{
    /// <summary>
    /// Ensure the factory works with hyphenation grammar+dictionary: using default options.
    /// </summary>
    public virtual void TestHyphenationWithDictionary()
    {
        System.IO.TextReader reader = new System.IO.StringReader("min veninde som er lidt af en læsehest");
        TokenStream stream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(stream)).SetReader(reader);
        stream = TokenFilterFactory("HyphenationCompoundWord", "hyphenator", "da_UTF8.xml", "dictionary", "da_compoundDictionary.txt").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "min", "veninde", "som", "er", "lidt", "af", "en", "læsehest", "læse", "hest" }, new int[] { 1, 1, 1, 1, 1, 1, 1, 1, 0, 0 });
    }

    /// <summary>
    /// just tests that the two no configuration options are correctly processed tests for the
    /// functionality are part of {@link TestCompoundWordTokenFilter}
    /// </summary>
    public virtual void TestLucene8183()
    {
        System.IO.TextReader reader = new System.IO.StringReader("basketballkurv");
        TokenStream stream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(stream)).SetReader(reader);
        stream = TokenFilterFactory("HyphenationCompoundWord", "hyphenator", "da_UTF8.xml", "dictionary", "compoundDictionary_lucene8183.txt", "onlyLongestMatch", "false", "noSubMatches", "true", "noOverlappingMatches", "false").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "basketballkurv", "basketball", "kurv" }, new int[] { 1, 0, 0 });
    }

    /// <summary>
    /// Ensure the factory works with no dictionary: using hyphenation grammar only. Also change the
    /// min/max subword sizes from the default. When using no dictionary, it's generally necessary to
    /// tweak these, or you get lots of expansions.
    /// </summary>
    public virtual void TestHyphenationOnly()
    {
        System.IO.TextReader reader = new System.IO.StringReader("basketballkurv");
        TokenStream stream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(stream)).SetReader(reader);
        stream = TokenFilterFactory("HyphenationCompoundWord", "hyphenator", "da_UTF8.xml", "minSubwordSize", "2", "maxSubwordSize", "4").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "basketballkurv", "ba", "sket", "ball", "bal", "kurv" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("HyphenationCompoundWord", "hyphenator", "da_UTF8.xml", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
