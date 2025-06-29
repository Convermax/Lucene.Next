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

namespace Lucene.Analysis.Fi;
public class TestFinnishLightStemFilter : BaseTokenStreamTestCase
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
            return new TokenStreamComponents(source, new FinnishLightStemFilter(source));
        }
    }

    public override void Dispose()
    {
        analyzer.Dispose();
        base.Dispose();
    }

    /// <summary>
    /// Test against a vocabulary from the reference impl
    /// </summary>
    public virtual void TestVocabulary()
    {
        AssertVocabulary(analyzer, GetDataPath("filighttestdata.zip"), "filight.txt");
    }

    public virtual void TestKeyword()
    {
        CharArraySet exclusionSet = new CharArraySet(AsSet("edeltäjistään"), false);
        Analyzer a = new AnonymousAnalyzer1(exclusionSet);
        CheckOneTerm(a, "edeltäjistään", "edeltäjistään");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer source = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            TokenStream sink = new SetKeywordMarkerFilter(source, exclusionSet);
            return new TokenStreamComponents(source, new FinnishLightStemFilter(sink));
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
            return new TokenStreamComponents(tokenizer, new FinnishLightStemFilter(tokenizer));
        }
    }
}