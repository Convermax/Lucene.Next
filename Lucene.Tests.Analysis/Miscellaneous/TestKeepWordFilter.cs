using Lucene.Analysis;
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

namespace Lucene.Analysis.Miscellaneous;
public class TestKeepWordFilter : BaseTokenStreamTestCase
{
    public virtual void TestStopAndGo()
    {
        HashSet<string> words = new HashSet<string>();
        words.Add("aaa");
        words.Add("bbb");
        string input = "xxx yyy aaa zzz BBB ccc ddd EEE";
        // Test Stopwords
        TokenStream stream = WhitespaceMockTokenizer(input);
        stream = new KeepWordFilter(stream, new CharArraySet(words, true));
        AssertTokenStreamContents(stream, new string[] { "aaa", "BBB" }, new int[] { 3, 2 });
        // Now force case
        stream = WhitespaceMockTokenizer(input);
        stream = new KeepWordFilter(stream, new CharArraySet(words, false));
        AssertTokenStreamContents(stream, new string[] { "aaa" }, new int[] { 3 });
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        HashSet<string> words = new HashSet<string>();
        words.Add("a");
        words.Add("b");
        Analyzer a = new AnonymousAnalyzer(words);
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            TokenStream stream = new KeepWordFilter(tokenizer, new CharArraySet(words, true));
            return new TokenStreamComponents(tokenizer, stream);
        }

        private readonly HashSet<string> words;
        public AnonymousAnalyzer(HashSet<string> words)
        {
            this.words = words;
        }
    }
}