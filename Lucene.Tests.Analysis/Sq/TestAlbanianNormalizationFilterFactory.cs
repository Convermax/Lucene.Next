using Lucene.Analysis;
using Lucene.Tests.Analysis;
using J2N;
using System;
using System.IO;

namespace Lucene.Analysis.Sq;

/// <summary>Simple tests to ensure the Albanian normalization factory is working.</summary>
public class TestAlbanianNormalizationFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestNormalization()
    {
        TextReader reader = new StringReader("Kur'ani është");
        Tokenizer tokenizer = TokenizerFactory("Standard").Create(NewAttributeFactory());
        tokenizer.SetReader(reader);
        TokenStream stream = TokenFilterFactory("AlbanianNormalization").Create(tokenizer);
        AssertTokenStreamContents(stream, new string[] { "Kurani", "eshte" });
    }

    /// <summary>Test that bogus arguments result in exception</summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("AlbanianNormalization", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
