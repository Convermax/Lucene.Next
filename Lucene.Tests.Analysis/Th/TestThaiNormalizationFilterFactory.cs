using J2N;
using Lucene.Analysis;
using Lucene.Tests.Analysis;
using System;

namespace Lucene.Analysis.Th;

/// <summary>
/// Simple tests to ensure the Thai normalization factory is working.
/// </summary>
public class TestThaiNormalizationFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestNormalization()
    {
        System.IO.TextReader reader = new System.IO.StringReader("\u0E40\u0E40\u0E1B\u0E25\u0E01 \u0E17\u0E4D\u0E32\u0E07\u0E32\u0E19");
        TokenStream stream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)stream).SetReader(reader);
        stream = TokenFilterFactory("ThaiNormalization").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "\u0E41\u0E1B\u0E25\u0E01", "\u0E17\u0E33\u0E07\u0E32\u0E19" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("ThaiNormalization", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
