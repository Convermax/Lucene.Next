using Lucene.Analysis.Core;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Hi;

public class TestHindiStemmer : BaseTokenStreamTestCase
{
    /// <summary>
    /// Test masc noun inflections
    /// </summary>
    public virtual void TestMasculineNouns()
    {
        Check("लडका", "लडक");
        Check("लडके", "लडक");
        Check("लडकों", "लडक");
        Check("गुरु", "गुर");
        Check("गुरुओं", "गुर");
        Check("दोस्त", "दोस्त");
        Check("दोस्तों", "दोस्त");
    }

    /// <summary>
    /// Test feminine noun inflections
    /// </summary>
    public virtual void TestFeminineNouns()
    {
        Check("लडकी", "लडक");
        Check("लडकियों", "लडक");
        Check("किताब", "किताब");
        Check("किताबें", "किताब");
        Check("किताबों", "किताब");
        Check("आध्यापीका", "आध्यापीक");
        Check("आध्यापीकाएं", "आध्यापीक");
        Check("आध्यापीकाओं", "आध्यापीक");
    }

    /// <summary>
    /// Test some verb forms
    /// </summary>
    public virtual void TestVerbs()
    {
        Check("खाना", "खा");
        Check("खाता", "खा");
        Check("खाती", "खा");
        Check("खा", "खा");
    }

    /// <summary>
    /// From the paper: since the suffix list for verbs includes AI, awA and anI, additional suffixes
    /// had to be added to the list for noun/adjectives ending with these endings.
    /// </summary>
    public virtual void TestExceptions()
    {
        Check("कठिनाइयां", "कठिन");
        Check("कठिन", "कठिन");
    }

    private void Check(string input, string output)
    {
        Tokenizer tokenizer = WhitespaceMockTokenizer(input);
        TokenFilter tf = new HindiStemFilter(tokenizer);
        AssertTokenStreamContents(tf, new string[] { output });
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
            return new TokenStreamComponents(tokenizer, new HindiStemFilter(tokenizer));
        }
    }
}
