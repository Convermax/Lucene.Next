using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.El;

public class TestGreekStemFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestStemming()
    {
        System.IO.TextReader reader = new System.IO.StringReader("άνθρωπος");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("GreekLowerCase").Create(stream);
        stream = TokenFilterFactory("GreekStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "ανθρωπ" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("GreekStem", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
