using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Ru;

public class TestRussianLightStemFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestStemming()
    {
        System.IO.TextReader reader = new System.IO.StringReader("журналы");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("RussianLightStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "журнал" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("RussianLightStem", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
