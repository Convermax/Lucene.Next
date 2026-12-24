using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Miscellaneous;

public class TestFingerprintFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void Test()
    {
        foreach (bool consumeAll in new bool[]
        {
            true,
            false
        }

        )
        {
            System.IO.TextReader reader = new System.IO.StringReader("A1 B2 A1 D4 C3");
            MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            tokenizer.SetReader(reader);
            tokenizer.SetEnableChecks(consumeAll);
            TokenStream stream = tokenizer;
            stream = TokenFilterFactory("Fingerprint", FingerprintFilterFactory.MAX_OUTPUT_TOKEN_SIZE_KEY, "256", FingerprintFilterFactory.SEPARATOR_KEY, "_").Create(stream);
            AssertTokenStreamContents(stream, new string[] { "A1_B2_C3_D4" });
        }
    }

    public virtual void TestRequired()
    {
        // no params are required
        TokenFilterFactory("Fingerprint");
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("Fingerprint", FingerprintFilterFactory.MAX_OUTPUT_TOKEN_SIZE_KEY, "3", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
