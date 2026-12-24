using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Ar;

public class TestArabicFilters : BaseTokenStreamFactoryTestCase
{
    /// <summary>
    /// Test ArabicNormalizationFilterFactory
    /// </summary>
    public virtual void TestNormalizer()
    {
        System.IO.TextReader reader = new System.IO.StringReader("الذين مَلكت أيمانكم");
        Tokenizer tokenizer = WhitespaceMockTokenizer(reader);
        TokenStream stream = TokenFilterFactory("ArabicNormalization").Create(tokenizer);
        AssertTokenStreamContents(stream, new string[] { "الذين", "ملكت", "ايمانكم" });
    }

    /// <summary>
    /// Test ArabicStemFilterFactory
    /// </summary>
    public virtual void TestStemmer()
    {
        System.IO.TextReader reader = new System.IO.StringReader("الذين مَلكت أيمانكم");
        Tokenizer tokenizer = WhitespaceMockTokenizer(reader);
        TokenStream stream = TokenFilterFactory("ArabicNormalization").Create(tokenizer);
        stream = TokenFilterFactory("ArabicStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "ذين", "ملكت", "ايمانكم" });
    }

    /// <summary>
    /// Test PersianCharFilterFactory
    /// </summary>
    public virtual void TestPersianCharFilter()
    {
        System.IO.TextReader reader = CharFilterFactory("Persian").Create(new System.IO.StringReader("می‌خورد"));
        Tokenizer tokenizer = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(tokenizer, new string[] { "می", "خورد" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("ArabicNormalization", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("Arabicstem", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            CharFilterFactory("Persian", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
