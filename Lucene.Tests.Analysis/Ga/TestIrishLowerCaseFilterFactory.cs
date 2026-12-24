using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Ga;

public class TestIrishLowerCaseFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestCasing()
    {
        System.IO.TextReader reader = new System.IO.StringReader("nAthair tUISCE hARD");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("IrishLowerCase").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "n-athair", "t-uisce", "hard" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("IrishLowerCase", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
