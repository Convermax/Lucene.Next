using Lucene.Analysis.Core;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Tr;

public class TestTurkishLowerCaseFilter : BaseTokenStreamTestCase
{
    /// <summary>
    /// Test composed forms
    /// </summary>
    public virtual void DoTestTurkishLowerCaseFilter()
    {
        TokenStream stream = WhitespaceMockTokenizer("İSTANBUL İZMİR ISPARTA");
        TurkishLowerCaseFilter filter = new TurkishLowerCaseFilter(stream);
        AssertTokenStreamContents(filter, new string[] { "istanbul", "izmir", "ısparta" });
    }

    /// <summary>
    /// Test decomposed forms
    /// </summary>
    public virtual void TestDecomposed()
    {
        TokenStream stream = WhitespaceMockTokenizer("İSTANBUL İZMİR ISPARTA");
        TurkishLowerCaseFilter filter = new TurkishLowerCaseFilter(stream);
        AssertTokenStreamContents(filter, new string[] { "istanbul", "izmir", "ısparta" });
    }

    /// <summary>
    /// Test decomposed forms with additional accents In this example, U+0049 + U+0316 + U+0307 is
    /// canonically equivalent to U+0130 + U+0316, and is lowercased the same way.
    /// </summary>
    public virtual void TestDecomposed2()
    {
        TokenStream stream = WhitespaceMockTokenizer("İ̖STANBUL İZMİR I̖SPARTA");
        TurkishLowerCaseFilter filter = new TurkishLowerCaseFilter(stream);
        AssertTokenStreamContents(filter, new string[] { "i̖stanbul", "izmir", "ı̖sparta" });
    }

    public virtual void TestDecomposed3()
    {
        TokenStream stream = WhitespaceMockTokenizer("İ");
        TurkishLowerCaseFilter filter = new TurkishLowerCaseFilter(stream);
        AssertTokenStreamContents(filter, new string[] { "i" });
    }

    public virtual void TestEmptyTerm()
    {
        Analyzer a = new AnonymousAnalyzer();
        CheckOneTerm(a, "", "");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new TurkishLowerCaseFilter(tokenizer));
        }
    }
}
