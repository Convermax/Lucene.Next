using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Bn;

public class TestBengaliFilters : BaseTokenStreamFactoryTestCase
{
    /// <summary>
    /// Test IndicNormalizationFilterFactory
    /// </summary>
    public virtual void TestIndicNormalizer()
    {
        TextReader reader = new StringReader("ত্‍ আমি");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("IndicNormalization").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "ৎ", "আমি" });
    }

    /// <summary>
    /// Test BengaliNormalizationFilterFactory
    /// </summary>
    public virtual void TestBengaliNormalizer()
    {
        TextReader reader = new StringReader("বাড়ী");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("IndicNormalization").Create(stream);
        stream = TokenFilterFactory("BengaliNormalization").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "বারি" });
    }

    /// <summary>
    /// Test BengaliStemFilterFactory
    /// </summary>
    public virtual void TestStemmer()
    {
        TextReader reader = new StringReader("বাড়ী");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("IndicNormalization").Create(stream);
        stream = TokenFilterFactory("BengaliNormalization").Create(stream);
        stream = TokenFilterFactory("BengaliStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "বার" });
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
            TokenFilterFactory("BengaliNormalization", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("BengaliStem", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
