using static Lucene.Tests.Analysis.VocabularyAssert;
using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Analysis.Miscellaneous;
using Lucene.Tests.Analysis;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;
using static Lucene.Tests.Analysis.VocabularyAssert;

namespace Lucene.Analysis.Pt;
public class TestPortugueseLightStemFilter : BaseTokenStreamTestCase
{
    private Analyzer analyzer;
    public override void SetUp()
    {
        base.SetUp();
        analyzer = new AnonymousAnalyzer();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer source = new MockTokenizer(MockTokenizer.SIMPLE, true);
            return new TokenStreamComponents(source, new PortugueseLightStemFilter(source));
        }
    }

    public override void Dispose()
    {
        analyzer.Dispose();
        base.Dispose();
    }

    /// <summary>
    /// Test the example from the paper "Assessing the impact of stemming accuracy on information
    /// retrieval"
    /// </summary>
    public virtual void TestExamples()
    {
        AssertAnalyzesTo(analyzer, "O debate político, pelo menos o que vem a público, parece, de modo nada " + "surpreendente, restrito a temas menores. Mas há, evidentemente, " + "grandes questões em jogo nas eleições que se aproximam.", new string[] { "o", "debat", "politic", "pelo", "meno", "o", "que", "vem", "a", "public", "parec", "de", "modo", "nada", "surpreendent", "restrit", "a", "tema", "menor", "mas", "há", "evident", "grand", "questa", "em", "jogo", "nas", "eleica", "que", "se", "aproximam" });
    }

    /// <summary>
    /// Test examples from the c implementation
    /// </summary>
    public virtual void TestMoreExamples()
    {
        CheckOneTerm(analyzer, "doutores", "doutor");
        CheckOneTerm(analyzer, "doutor", "doutor");
        CheckOneTerm(analyzer, "homens", "homem");
        CheckOneTerm(analyzer, "homem", "homem");
        CheckOneTerm(analyzer, "papéis", "papel");
        CheckOneTerm(analyzer, "papel", "papel");
        CheckOneTerm(analyzer, "normais", "normal");
        CheckOneTerm(analyzer, "normal", "normal");
        CheckOneTerm(analyzer, "lencóis", "lencol");
        CheckOneTerm(analyzer, "lencol", "lencol");
        CheckOneTerm(analyzer, "barris", "barril");
        CheckOneTerm(analyzer, "barril", "barril");
        CheckOneTerm(analyzer, "botões", "bota");
        CheckOneTerm(analyzer, "botão", "bota");
    }

    /// <summary>
    /// Test against a vocabulary from the reference impl
    /// </summary>
    public virtual void TestVocabulary()
    {
        AssertVocabulary(analyzer, GetDataPath("ptlighttestdata.zip"), "ptlight.txt");
    }

    public virtual void TestKeyword()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("quilométricas"), false);
        Analyzer a = new AnonymousAnalyzer1(exclusionSet);
        CheckOneTerm(a, "quilométricas", "quilométricas");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer source = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            TokenStream sink = new SetKeywordMarkerFilter(source, exclusionSet);
            return new TokenStreamComponents(source, new PortugueseLightStemFilter(sink));
        }

        private readonly CharArraySet exclusionSet;
        public AnonymousAnalyzer1(CharArraySet exclusionSet)
        {
            this.exclusionSet = exclusionSet;
        }
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
    }

    public virtual void TestEmptyTerm()
    {
        Analyzer a = new AnonymousAnalyzer2();
        CheckOneTerm(a, "", "");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new PortugueseLightStemFilter(tokenizer));
        }
    }
}