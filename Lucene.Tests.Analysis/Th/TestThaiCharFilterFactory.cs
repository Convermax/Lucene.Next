using J2N;
using Lucene.Analysis;
using Lucene.Tests.Analysis;
using System;

namespace Lucene.Analysis.Th;

/// <summary>
/// Simple tests to ensure the Thai char filter factory is working.
/// </summary>
public class TestThaiCharFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestCharFilter()
    {
        System.IO.TextReader reader = CharFilterFactory("Thai").Create(new System.IO.StringReader("เเมว"));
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
