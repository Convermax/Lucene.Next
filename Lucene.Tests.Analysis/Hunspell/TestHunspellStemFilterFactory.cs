using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Hunspell;

public class TestHunspellStemFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestStemming()
    {
        System.IO.TextReader reader = new System.IO.StringReader("abc");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("HunspellStem", "dictionary", "simple.dic", "affix", "simple.aff").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "ab" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("HunspellStem", "dictionary", "simple.dic", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
