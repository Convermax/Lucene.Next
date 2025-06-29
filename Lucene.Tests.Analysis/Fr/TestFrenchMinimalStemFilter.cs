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
public class TestFrenchMinimalStemFilter : BaseTokenStreamTestCase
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
            return new TokenStreamComponents(source, new FrenchMinimalStemFilter(source));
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
        CheckOneTerm(analyzer, "hiboux", "hibou");
        CheckOneTerm(analyzer, "chantés", "chant");
        CheckOneTerm(analyzer, "chanter", "chant");
        CheckOneTerm(analyzer, "chante", "chant");
        CheckOneTerm(analyzer, "baronnes", "baron");
        CheckOneTerm(analyzer, "barons", "baron");
        CheckOneTerm(analyzer, "baron", "baron");
    }

    public virtual void TestIntegerWithLastCharactersEqual()
    {
        // Trailing repeated char elision :
        CheckOneTerm(analyzer, "1234555", "1234555");
        // Repeated char within numbers with more than 6 characters :
        CheckOneTerm(analyzer, "12333345", "12333345");
        // Short numbers weren't affected already:
        CheckOneTerm(analyzer, "1234", "1234");
        // Ensure behaviour is preserved for words!
        // Trailing repeated char elision :
        CheckOneTerm(analyzer, "abcdeff", "abcdef");
        // Repeated char within words with more than 6 characters :
        CheckOneTerm(analyzer, "abcccddeef", "abcccddeef");
        CheckOneTerm(analyzer, "créées", "cré");
        // Combined letter and digit repetition
        // 10:00pm
        CheckOneTerm(analyzer, "22hh00", "22hh00");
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
            return new TokenStreamComponents(source, new FrenchMinimalStemFilter(sink));
        }

        private readonly CharArraySet exclusionSet;
        public AnonymousAnalyzer1(CharArraySet exclusionSet)
        {
            this.exclusionSet = exclusionSet;
        }
    }

    /// <summary>
    /// Test against a vocabulary from the reference impl
    /// </summary>
    public virtual void TestVocabulary()
    {
        AssertVocabulary(analyzer, GetDataPath("frminimaltestdata.zip"), "frminimal.txt");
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
            return new TokenStreamComponents(tokenizer, new FrenchMinimalStemFilter(tokenizer));
        }
    }
}