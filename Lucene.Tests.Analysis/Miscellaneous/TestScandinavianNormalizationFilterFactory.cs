using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Miscellaneous;

public class TestScandinavianNormalizationFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestDefault()
    {
        TokenStream stream = WhitespaceMockTokenizer("räksmörgås_ae_oe_aa_oo_ao_AE_OE_AA_OO_AO");
        stream = TokenFilterFactory("ScandinavianNormalization").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "ræksmørgås_æ_ø_å_ø_å_Æ_Ø_Å_Ø_Å" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("ScandinavianNormalization", "bogusArg", "bogusValue");
        }));
        AssertTrue("Got " + expected.GetMessage(), expected.GetMessage().Contains("Unknown parameters"));
    }
}
