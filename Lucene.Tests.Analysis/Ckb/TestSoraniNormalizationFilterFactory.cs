using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Ckb;

public class TestSoraniNormalizationFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestNormalization()
    {
        System.IO.TextReader reader = new System.IO.StringReader("پیــــاوەکان");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("SoraniNormalization").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "پیاوەکان" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("SoraniNormalization", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
