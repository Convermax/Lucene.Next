using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Te;

public class TestTeluguFilters : BaseTokenStreamFactoryTestCase
{
    /// <summary>
    /// Test IndicNormalizationFilterFactory
    /// </summary>
    public virtual void TestIndicNormalizer()
    {
        System.IO.TextReader reader = new System.IO.StringReader("ప్  अाैर");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("IndicNormalization").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "ప్", "और" });
    }

    /// <summary>
    /// Test TeluguNormalizationFilterFactory
    /// </summary>
    public virtual void TestTeluguNormalizer()
    {
        System.IO.TextReader reader = new System.IO.StringReader("వస్తువులు");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("IndicNormalization").Create(stream);
        stream = TokenFilterFactory("TeluguNormalization").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "వస్తుమలు" });
    }

    /// <summary>
    /// Test TeluguStemFilterFactory
    /// </summary>
    public virtual void TestStemmer()
    {
        System.IO.TextReader reader = new System.IO.StringReader("వస్తువులు");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("IndicNormalization").Create(stream);
        stream = TokenFilterFactory("TeluguNormalization").Create(stream);
        stream = TokenFilterFactory("TeluguStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "వస్తుమ" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("IndicNormalization", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("TeluguNormalization", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("TeluguStem", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
