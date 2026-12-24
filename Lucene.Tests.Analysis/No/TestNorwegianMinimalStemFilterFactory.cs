using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.No;

public class TestNorwegianMinimalStemFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestStemming()
    {
        System.IO.TextReader reader = new System.IO.StringReader("eple eplet epler eplene eplets eplenes");
        TokenStream stream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(stream)).SetReader(reader);
        stream = TokenFilterFactory("NorwegianMinimalStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "epl", "epl", "epl", "epl", "epl", "epl" });
    }

    /// <summary>
    /// Test stemming with variant set explicitly to Bokmål
    /// </summary>
    public virtual void TestBokmaalStemming()
    {
        System.IO.TextReader reader = new System.IO.StringReader("eple eplet epler eplene eplets eplenes");
        TokenStream stream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(stream)).SetReader(reader);
        stream = TokenFilterFactory("NorwegianMinimalStem", "variant", "nb").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "epl", "epl", "epl", "epl", "epl", "epl" });
    }

    /// <summary>
    /// Test stemming with variant set explicitly to Nynorsk
    /// </summary>
    public virtual void TestNynorskStemming()
    {
        System.IO.TextReader reader = new System.IO.StringReader("gut guten gutar gutane gutens gutanes");
        TokenStream stream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(stream)).SetReader(reader);
        stream = TokenFilterFactory("NorwegianMinimalStem", "variant", "nn").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "gut", "gut", "gut", "gut", "gut", "gut" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("NorwegianMinimalStem", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
