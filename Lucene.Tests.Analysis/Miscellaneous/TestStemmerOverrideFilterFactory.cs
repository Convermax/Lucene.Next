using J2N;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Version = Lucene.Util.Version;

namespace Lucene.Analysis.Miscellaneous;

public class TestStemmerOverrideFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestKeywords()
    {
        // our stemdict stems dogs to 'cat'
        System.IO.TextReader reader = new System.IO.StringReader("testing dogs");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("StemmerOverride", Version.LATEST, new StringMockResourceLoader("dogs\tcat"), "dictionary", "stemdict.txt").Create(stream);
        stream = TokenFilterFactory("PorterStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "test", "cat" });
    }

    public virtual void TestKeywordsCaseInsensitive()
    {
        System.IO.TextReader reader = new System.IO.StringReader("testing DoGs");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("StemmerOverride", Version.LATEST, new StringMockResourceLoader("dogs\tcat"), "dictionary", "stemdict.txt", "ignoreCase", "true").Create(stream);
        stream = TokenFilterFactory("PorterStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "test", "cat" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("StemmerOverride", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
