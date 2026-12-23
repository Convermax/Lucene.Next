using Lucene.Analysis;
using Lucene.Tests.Analysis;
using J2N;
using System;
using System.IO;

namespace Lucene.Analysis.Sq;

/// <summary>Simple tests to ensure the Albanian light stem factory is working.</summary>
public class TestAlbanianLightStemFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestStemming()
    {
        TextReader reader = new StringReader("durimtaret");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("AlbanianLightStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "dur" });
    }

    /// <summary>Test that bogus arguments result in exception</summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("AlbanianLightStem", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
