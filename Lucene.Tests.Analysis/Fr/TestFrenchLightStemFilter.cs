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

namespace Lucene.Analysis.Fr;
public class TestFrenchLightStemFilter : BaseTokenStreamTestCase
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
            Tokenizer source = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(source, new FrenchLightStemFilter(source));
        }
    }

    public override void Dispose()
    {
        analyzer.Dispose();
        base.Dispose();
    }

    /// <summary>
    /// Test some examples from the paper
    /// </summary>
    public virtual void TestExamples()
    {
        CheckOneTerm(analyzer, "chevaux", "cheval");
        CheckOneTerm(analyzer, "cheval", "cheval");
        CheckOneTerm(analyzer, "hiboux", "hibou");
        CheckOneTerm(analyzer, "hibou", "hibou");
        CheckOneTerm(analyzer, "chantés", "chant");
        CheckOneTerm(analyzer, "chanter", "chant");
        CheckOneTerm(analyzer, "chante", "chant");
        CheckOneTerm(analyzer, "chant", "chant");
        CheckOneTerm(analyzer, "baronnes", "baron");
        CheckOneTerm(analyzer, "barons", "baron");
        CheckOneTerm(analyzer, "baron", "baron");
        CheckOneTerm(analyzer, "peaux", "peau");
        CheckOneTerm(analyzer, "peau", "peau");
        CheckOneTerm(analyzer, "anneaux", "aneau");
        CheckOneTerm(analyzer, "anneau", "aneau");
        CheckOneTerm(analyzer, "neveux", "neveu");
        CheckOneTerm(analyzer, "neveu", "neveu");
        CheckOneTerm(analyzer, "affreux", "afreu");
        CheckOneTerm(analyzer, "affreuse", "afreu");
        CheckOneTerm(analyzer, "investissement", "investi");
        CheckOneTerm(analyzer, "investir", "investi");
        CheckOneTerm(analyzer, "assourdissant", "asourdi");
        CheckOneTerm(analyzer, "assourdir", "asourdi");
        CheckOneTerm(analyzer, "pratiquement", "pratiqu");
        CheckOneTerm(analyzer, "pratique", "pratiqu");
        CheckOneTerm(analyzer, "administrativement", "administratif");
        CheckOneTerm(analyzer, "administratif", "administratif");
        CheckOneTerm(analyzer, "justificatrice", "justifi");
        CheckOneTerm(analyzer, "justificateur", "justifi");
        CheckOneTerm(analyzer, "justifier", "justifi");
        CheckOneTerm(analyzer, "educatrice", "eduqu");
        CheckOneTerm(analyzer, "eduquer", "eduqu");
        CheckOneTerm(analyzer, "communicateur", "comuniqu");
        CheckOneTerm(analyzer, "communiquer", "comuniqu");
        CheckOneTerm(analyzer, "accompagnatrice", "acompagn");
        CheckOneTerm(analyzer, "accompagnateur", "acompagn");
        CheckOneTerm(analyzer, "administrateur", "administr");
        CheckOneTerm(analyzer, "administrer", "administr");
        CheckOneTerm(analyzer, "productrice", "product");
        CheckOneTerm(analyzer, "producteur", "product");
        CheckOneTerm(analyzer, "acheteuse", "achet");
        CheckOneTerm(analyzer, "acheteur", "achet");
        CheckOneTerm(analyzer, "planteur", "plant");
        CheckOneTerm(analyzer, "plante", "plant");
        CheckOneTerm(analyzer, "poreuse", "poreu");
        CheckOneTerm(analyzer, "poreux", "poreu");
        CheckOneTerm(analyzer, "plieuse", "plieu");
        CheckOneTerm(analyzer, "bijoutière", "bijouti");
        CheckOneTerm(analyzer, "bijoutier", "bijouti");
        CheckOneTerm(analyzer, "caissière", "caisi");
        CheckOneTerm(analyzer, "caissier", "caisi");
        CheckOneTerm(analyzer, "abrasive", "abrasif");
        CheckOneTerm(analyzer, "abrasif", "abrasif");
        CheckOneTerm(analyzer, "folle", "fou");
        CheckOneTerm(analyzer, "fou", "fou");
        CheckOneTerm(analyzer, "personnelle", "person");
        CheckOneTerm(analyzer, "personne", "person");
        CheckOneTerm(analyzer, "complète", "complet");
        CheckOneTerm(analyzer, "complet", "complet");
        CheckOneTerm(analyzer, "aromatique", "aromat");
        CheckOneTerm(analyzer, "faiblesse", "faibl");
        CheckOneTerm(analyzer, "faible", "faibl");
        CheckOneTerm(analyzer, "patinage", "patin");
        CheckOneTerm(analyzer, "patin", "patin");
        CheckOneTerm(analyzer, "sonorisation", "sono");
        CheckOneTerm(analyzer, "ritualisation", "rituel");
        CheckOneTerm(analyzer, "rituel", "rituel");
        CheckOneTerm(analyzer, "nomination", "nomin");
        CheckOneTerm(analyzer, "disposition", "dispos");
        CheckOneTerm(analyzer, "dispose", "dispos");
        // SOLR-3463 : abusive compression of repeated characters in numbers
        // Trailing repeated char elision :
        CheckOneTerm(analyzer, "1234555", "1234555");
        // Repeated char within numbers with more than 4 characters :
        CheckOneTerm(analyzer, "12333345", "12333345");
        // Short numbers weren't affected already:
        CheckOneTerm(analyzer, "1234", "1234");
        // Ensure behaviour is preserved for words!
        // Trailing repeated char elision :
        CheckOneTerm(analyzer, "abcdeff", "abcdef");
        // Repeated char within words with more than 4 characters :
        CheckOneTerm(analyzer, "abcccddeef", "abcdef");
        CheckOneTerm(analyzer, "créées", "cre");
        // Combined letter and digit repetition
        // 10:00pm
        CheckOneTerm(analyzer, "22hh00", "22h00");
    }

    /// <summary>
    /// Test against a vocabulary from the reference impl
    /// </summary>
    public virtual void TestVocabulary()
    {
        AssertVocabulary(analyzer, GetDataPath("frlighttestdata.zip"), "frlight.txt");
    }

    public virtual void TestKeyword()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("chevaux"), false);
        Analyzer a = new AnonymousAnalyzer1(exclusionSet);
        CheckOneTerm(a, "chevaux", "chevaux");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer source = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            TokenStream sink = new SetKeywordMarkerFilter(source, exclusionSet);
            return new TokenStreamComponents(source, new FrenchLightStemFilter(sink));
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
            return new TokenStreamComponents(tokenizer, new FrenchLightStemFilter(tokenizer));
        }
    }
}