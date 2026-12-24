using Lucene.Tests.Analysis;
using Lucene.Tests.Util;

namespace Lucene.Analysis.Miscellaneous;

public class TestKeywordMarkerFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestKeywords()
    {
        TextReader reader = new StringReader("dogs cats");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("KeywordMarker", Version.LATEST, new StringMockResourceLoader("cats"), "protected", "protwords.txt").Create(stream);
        stream = TokenFilterFactory("PorterStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "dog", "cats" });
    }

    public virtual void TestKeywords2()
    {
        TextReader reader = new StringReader("dogs cats");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("KeywordMarker", "pattern", "cats|Dogs").Create(stream);
        stream = TokenFilterFactory("PorterStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "dog", "cats" });
    }

    public virtual void TestKeywordsMixed()
    {
        TextReader reader = new StringReader("dogs cats birds");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("KeywordMarker", Version.LATEST, new StringMockResourceLoader("cats"), "protected", "protwords.txt", "pattern", "birds|Dogs").Create(stream);
        stream = TokenFilterFactory("PorterStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "dog", "cats", "birds" });
    }

    public virtual void TestKeywordsCaseInsensitive()
    {
        TextReader reader = new StringReader("dogs cats Cats");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("KeywordMarker", Version.LATEST, new StringMockResourceLoader("cats"), "protected", "protwords.txt", "ignoreCase", "true").Create(stream);
        stream = TokenFilterFactory("PorterStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "dog", "cats", "Cats" });
    }

    public virtual void TestKeywordsCaseInsensitive2()
    {
        TextReader reader = new StringReader("dogs cats Cats");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("KeywordMarker", "pattern", "Cats", "ignoreCase", "true").Create(stream);
        stream = TokenFilterFactory("PorterStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "dog", "cats", "Cats" });
    }

    public virtual void TestKeywordsCaseInsensitiveMixed()
    {
        TextReader reader = new StringReader("dogs cats Cats Birds birds");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("KeywordMarker", Version.LATEST, new StringMockResourceLoader("cats"), "protected", "protwords.txt", "pattern", "birds", "ignoreCase", "true").Create(stream);
        stream = TokenFilterFactory("PorterStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "dog", "cats", "Cats", "Birds", "birds" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("KeywordMarker", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
