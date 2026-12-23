using J2N;
using Lucene.Analysis;
using Lucene.Tests.Analysis;
using System;

namespace Lucene.Analysis.Th;

/// <summary>
/// Simple tests to ensure the Thai repeat factory is working.
/// </summary>
public class TestThaiRepeatFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestRepeat()
    {
        System.IO.TextReader reader = new System.IO.StringReader("เร็ว ๆ");
        TokenStream stream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)stream).SetReader(reader);
        stream = TokenFilterFactory("ThaiRepeat").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "เร็ว", "เร็ว" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("ThaiRepeat", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
