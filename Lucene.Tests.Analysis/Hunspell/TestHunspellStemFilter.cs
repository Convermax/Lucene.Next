using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Analysis.Miscellaneous;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Util;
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

namespace Lucene.Analysis.Hunspell;
public class TestHunspellStemFilter : BaseTokenStreamTestCase
{
    private static Dictionary dictionary;
    [BeforeClass]
    public static void BeforeClass()
    {
        // no multiple try-with to workaround bogus VerifyError
        System.IO.Stream affixStream = typeof(TestStemmer).GetResourceAsStream("simple.aff");
        System.IO.Stream dictStream = typeof(TestStemmer).GetResourceAsStream("simple.dic");
        Lucene.Store.Directory tempDir = GetDirectory();
        try
        {
            dictionary = new Dictionary(tempDir, "dictionary", affixStream, dictStream);
        }
        finally
        {
            IOUtils.CloseWhileHandlingException(affixStream, dictStream);
        }

        tempDir.Dispose();
    }

    [AfterClass]
    public static void AfterClass()
    {
        dictionary = null;
    }

    /// <summary>
    /// Simple test for KeywordAttribute
    /// </summary>
    public virtual void TestKeywordAttribute()
    {
        MockTokenizer tokenizer = WhitespaceMockTokenizer("lucene is awesome");
        tokenizer.SetEnableChecks(true);
        HunspellStemFilter filter = new HunspellStemFilter(tokenizer, dictionary);
        AssertTokenStreamContents(filter, new string[] { "lucene", "lucen", "is", "awesome" }, new int[] { 1, 0, 1, 1 });
        // assert with keyword marker
        tokenizer = WhitespaceMockTokenizer("lucene is awesome");
        CharArraySet set = new CharArraySet(DummyArrays.AsList("Lucene"), true);
        filter = new HunspellStemFilter(new SetKeywordMarkerFilter(tokenizer, set), dictionary);
        AssertTokenStreamContents(filter, new string[] { "lucene", "is", "awesome" }, new int[] { 1, 1, 1 });
    }

    /// <summary>
    /// simple test for longestOnly option
    /// </summary>
    public virtual void TestLongestOnly()
    {
        MockTokenizer tokenizer = WhitespaceMockTokenizer("lucene is awesome");
        tokenizer.SetEnableChecks(true);
        HunspellStemFilter filter = new HunspellStemFilter(tokenizer, dictionary, true, true);
        AssertTokenStreamContents(filter, new string[] { "lucene", "is", "awesome" }, new int[] { 1, 1, 1 });
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer analyzer = new AnonymousAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new HunspellStemFilter(tokenizer, dictionary));
        }
    }

    public virtual void TestEmptyTerm()
    {
        Analyzer a = new AnonymousAnalyzer1();
        CheckOneTerm(a, "", "");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new HunspellStemFilter(tokenizer, dictionary));
        }
    }

    public virtual void TestIgnoreCaseNoSideEffects()
    {
        Dictionary d;
        // no multiple try-with to workaround bogus VerifyError
        System.IO.Stream affixStream = typeof(TestStemmer).GetResourceAsStream("simple.aff");
        System.IO.Stream dictStream = typeof(TestStemmer).GetResourceAsStream("simple.dic");
        Lucene.Store.Directory tempDir = GetDirectory();
        try
        {
            d = new Dictionary(tempDir, "dictionary", affixStream, Collections.SingletonList(dictStream), true);
        }
        finally
        {
            IOUtils.CloseWhileHandlingException(affixStream, dictStream);
        }

        Analyzer a = new AnonymousAnalyzer2(d);
        CheckOneTerm(a, "NoChAnGy", "NoChAnGy");
        a.Dispose();
        tempDir.Dispose();
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new HunspellStemFilter(tokenizer, d));
        }

        private readonly Dictionary d;
        public AnonymousAnalyzer2(Dictionary d)
        {
            this.d = d;
        }
    }

    private static Lucene.Store.Directory GetDirectory()
    {
        return NewDirectory();
    }
}