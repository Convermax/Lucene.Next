using Lucene.Analysis.Core;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Hi;

public class TestHindiNormalizer : BaseTokenStreamTestCase
{
    /// <summary>
    /// Test some basic normalization, with an example from the paper.
    /// </summary>
    public virtual void TestBasics()
    {
        Check("अँगरेज़ी", "अंगरेजि");
        Check("अँगरेजी", "अंगरेजि");
        Check("अँग्रेज़ी", "अंगरेजि");
        Check("अँग्रेजी", "अंगरेजि");
        Check("अंगरेज़ी", "अंगरेजि");
        Check("अंगरेजी", "अंगरेजि");
        Check("अंग्रेज़ी", "अंगरेजि");
        Check("अंग्रेजी", "अंगरेजि");
    }

    public virtual void TestDecompositions()
    {
        // removing nukta dot
        Check("क़िताब", "किताब");
        Check("फ़र्ज़", "फरज");
        Check("क़र्ज़", "करज");
        // some other composed nukta forms
        Check("ऱऴख़ग़ड़ढ़य़", "रळखगडढय");
        // removal of format (ZWJ/ZWNJ)
        Check("शार्‍मा", "शारमा");
        Check("शार्‌मा", "शारमा");
        // removal of chandra
        Check("ॅॆॉॊऍऎऑऒॲ", "ेेोोएएओओअ");
        // vowel shortening
        Check("आईऊॠॡऐऔीूॄॣैौ", "अइउऋऌएओिुृॢेो");
    }

    private void Check(string input, string output)
    {
        Tokenizer tokenizer = WhitespaceMockTokenizer(input);
        TokenFilter tf = new HindiNormalizationFilter(tokenizer);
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
            return new TokenStreamComponents(tokenizer, new HindiNormalizationFilter(tokenizer));
        }
    }
}
