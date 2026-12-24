using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Ckb;

public class TestSoraniNormalizationFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestNormalization()
    {
        TextReader reader = new StringReader("پیــــاوەکان");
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
