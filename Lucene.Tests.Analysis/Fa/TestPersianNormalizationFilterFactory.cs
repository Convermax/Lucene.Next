using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Fa;

public class TestPersianNormalizationFilterFactory : BaseTokenStreamFactoryTestCase
{
    /// <summary>
    /// Ensure the filter actually normalizes persian text.
    /// </summary>
    public virtual void TestNormalization()
    {
        System.IO.TextReader reader = new System.IO.StringReader("های");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("PersianNormalization").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "هاي" });
    }

    /// <summary>
    /// Test PersianStemFilterFactory
    /// </summary>
    public virtual void TestStemmer()
    {
        System.IO.TextReader reader = new System.IO.StringReader("کتابها بهترین دوستان");
        Tokenizer tokenizer = WhitespaceMockTokenizer(reader);
        TokenStream stream = TokenFilterFactory("PersianNormalization").Create(tokenizer);
        stream = TokenFilterFactory("PersianStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "كتاب", "به", "دوست" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("PersianNormalization", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("PersianStem", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
