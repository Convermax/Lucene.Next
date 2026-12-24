using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Th;

/// <summary>
/// Simple tests to ensure the Thai char filter factory is working.
/// </summary>
public class TestThaiCharFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestCharFilter()
    {
        TextReader reader = CharFilterFactory("Thai").Create(new StringReader("เเมว"));
        TokenStream ts = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(ts, new string[] { "แมว" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            CharFilterFactory("Thai", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
