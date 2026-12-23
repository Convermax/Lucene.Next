using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Analysis.Miscellaneous;
using Lucene.Analysis.Tokenattributes;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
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

namespace Lucene.Analysis.Ngram;
public class TestNGramTokenFilter : BaseTokenStreamTestCase
{
    private TokenStream input;
    public override void SetUp()
    {
        base.SetUp();
        input = WhitespaceMockTokenizer("abcde");
    }

    public virtual void TestInvalidInput()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new NGramTokenFilter(input, 2, 1, false);
        }));
    }

    public virtual void TestInvalidInput2()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new NGramTokenFilter(input, 0, 1, false);
        }));
    }

    public virtual void TestUnigrams()
    {
        NGramTokenFilter filter = new NGramTokenFilter(input, 1, 1, false);
        AssertTokenStreamContents(filter, new string[] { "a", "b", "c", "d", "e" }, new int[] { 0, 0, 0, 0, 0 }, new int[] { 5, 5, 5, 5, 5 }, new int[] { 1, 0, 0, 0, 0 });
    }

    public virtual void TestBigrams()
    {
        NGramTokenFilter filter = new NGramTokenFilter(input, 2, 2, false);
        AssertTokenStreamContents(filter, new string[] { "ab", "bc", "cd", "de" }, new int[] { 0, 0, 0, 0 }, new int[] { 5, 5, 5, 5 }, new int[] { 1, 0, 0, 0 });
    }

    public virtual void TestNgrams()
    {
        NGramTokenFilter filter = new NGramTokenFilter(input, 1, 3, false);
        AssertTokenStreamContents(filter, new string[] { "a", "ab", "abc", "b", "bc", "bcd", "c", "cd", "cde", "d", "de", "e" }, new int[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, new int[] { 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5 }, null, new int[] { 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, null, null, false);
    }

    public virtual void TestNgramsNoIncrement()
    {
        NGramTokenFilter filter = new NGramTokenFilter(input, 1, 3, false);
        AssertTokenStreamContents(filter, new string[] { "a", "ab", "abc", "b", "bc", "bcd", "c", "cd", "cde", "d", "de", "e" }, new int[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, new int[] { 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5 }, null, new int[] { 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, null, null, false);
    }

    public virtual void TestOversizedNgrams()
    {
        NGramTokenFilter filter = new NGramTokenFilter(input, 6, 7, false);
        AssertTokenStreamContents(filter, new string[0], new int[0], new int[0]);
    }

    public virtual void TestOversizedNgramsPreserveOriginal()
    {
        NGramTokenFilter tokenizer = new NGramTokenFilter(input, 6, 6, true);
        AssertTokenStreamContents(tokenizer, new string[] { "abcde" }, new int[] { 0 }, new int[] { 5 });
    }

    public virtual void TestSmallTokenInStream()
    {
        input = WhitespaceMockTokenizer("abc de fgh");
        NGramTokenFilter tokenizer = new NGramTokenFilter(input, 3, 3, false);
        AssertTokenStreamContents(tokenizer, new string[] { "abc", "fgh" }, new int[] { 0, 7 }, new int[] { 3, 10 }, new int[] { 1, 2 });
    }

    public virtual void TestSmallTokenInStreamPreserveOriginal()
    {
        input = WhitespaceMockTokenizer("abc de fgh");
        NGramTokenFilter tokenizer = new NGramTokenFilter(input, 3, 3, true);
        AssertTokenStreamContents(tokenizer, new string[] { "abc", "de", "fgh" }, new int[] { 0, 4, 7 }, new int[] { 3, 6, 10 }, new int[] { 1, 1, 1 });
    }

    public virtual void TestReset()
    {
        WhitespaceTokenizer tokenizer = new WhitespaceTokenizer();
        tokenizer.SetReader(new System.IO.StringReader("abcde"));
        NGramTokenFilter filter = new NGramTokenFilter(tokenizer, 1, 1, false);
        AssertTokenStreamContents(filter, new string[] { "a", "b", "c", "d", "e" }, new int[] { 0, 0, 0, 0, 0 }, new int[] { 5, 5, 5, 5, 5 }, new int[] { 1, 0, 0, 0, 0 });
        tokenizer.SetReader(new System.IO.StringReader("abcde"));
        AssertTokenStreamContents(filter, new string[] { "a", "b", "c", "d", "e" }, new int[] { 0, 0, 0, 0, 0 }, new int[] { 5, 5, 5, 5, 5 }, new int[] { 1, 0, 0, 0, 0 });
    }

    public virtual void TestKeepShortTermKeepLongTerm()
    {
        string inputString = "a bcd efghi jk";
        {
            // preserveOriginal = false
            TokenStream ts = WhitespaceMockTokenizer(inputString);
            NGramTokenFilter filter = new NGramTokenFilter(ts, 2, 3, false);
            AssertTokenStreamContents(filter, new string[] { "bc", "bcd", "cd", "ef", "efg", "fg", "fgh", "gh", "ghi", "hi", "jk" }, new int[] { 2, 2, 2, 6, 6, 6, 6, 6, 6, 6, 12 }, new int[] { 5, 5, 5, 11, 11, 11, 11, 11, 11, 11, 14 }, new int[] { 2, 0, 0, 1, 0, 0, 0, 0, 0, 0, 1 });
        }

        {
            // preserveOriginal = true
            TokenStream ts = WhitespaceMockTokenizer(inputString);
            NGramTokenFilter filter = new NGramTokenFilter(ts, 2, 3, true);
            AssertTokenStreamContents(filter, new string[] { "a", "bc", "bcd", "cd", "ef", "efg", "fg", "fgh", "gh", "ghi", "hi", "efghi", "jk" }, new int[] { 0, 2, 2, 2, 6, 6, 6, 6, 6, 6, 6, 6, 12 }, new int[] { 1, 5, 5, 5, 11, 11, 11, 11, 11, 11, 11, 11, 14 }, new int[] { 1, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 1 });
        }
    }

    // LUCENE-3642
    // EdgeNgram blindly adds term length to offset, but this can take things out of bounds
    // wrt original text if a previous filter increases the length of the word (in this case æ -> ae)
    // so in this case we behave like WDF, and preserve any modified offsets
    public virtual void TestInvalidOffsets()
    {
        Analyzer analyzer = new AnonymousAnalyzer();
        AssertAnalyzesTo(analyzer, "mosfellsbær", new string[] { "mo", "os", "sf", "fe", "el", "ll", "ls", "sb", "ba", "ae", "er" }, new int[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, new int[] { 11, 11, 11, 11, 11, 11, 11, 11, 11, 11, 11 }, new int[] { 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 });
        analyzer.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            TokenFilter filters = new ASCIIFoldingFilter(tokenizer);
            filters = new NGramTokenFilter(filters, 2, 2, false);
            return new TokenStreamComponents(tokenizer, filters);
        }
    }

    public virtual void TestEndPositionIncrement()
    {
        TokenStream source = WhitespaceMockTokenizer("seventeen one two three four");
        TokenStream input = new NGramTokenFilter(source, 8, 8, false);
        PositionIncrementAttribute posIncAtt = input.AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        input.Reset();
        while (input.IncrementToken())
        {
        }

        input.End();
        AssertEquals(4, posIncAtt.GetPositionIncrement());
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        for (int i = 0; i < 10; i++)
        {
            int min = TestUtil.NextInt(Random(), 2, 10);
            int max = TestUtil.NextInt(Random(), min, 20);
            bool preserveOriginal = TestUtil.NextInt(Random(), 0, 1) % 2 == 0;
            Analyzer a = new AnonymousAnalyzer1(min, max, preserveOriginal);
            CheckRandomData(Random(), a, 10 * RANDOM_MULTIPLIER, 20);
            a.Dispose();
        }
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new NGramTokenFilter(tokenizer, min, max, preserveOriginal));
        }

        private readonly int min;
        private readonly int max;
        private readonly bool preserveOriginal;
        public AnonymousAnalyzer1(int min, int max, bool preserveOriginal)
        {
            this.min = min;
            this.max = max;
            this.preserveOriginal = preserveOriginal;
        }
    }

    public virtual void TestEmptyTerm()
    {
        Random random = Random();
        Analyzer a = new AnonymousAnalyzer2();
        CheckAnalysisConsistency(random, a, random.NextBoolean(), "");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new NGramTokenFilter(tokenizer, 2, 15, false));
        }
    }

    public virtual void TestSupplementaryCharacters()
    {
        for (int i = 0; i < 20; i++)
        {
            string s = TestUtil.RandomUnicodeString(Random(), 10);
            int codePointCount = s.CodePointCount(0, s.Length);
            int minGram = TestUtil.NextInt(Random(), 1, 3);
            int maxGram = TestUtil.NextInt(Random(), minGram, 10);
            bool preserveOriginal = TestUtil.NextInt(Random(), 0, 1) % 2 == 0;
            TokenStream tk = new KeywordTokenizer();
            ((Tokenizer)(tk)).SetReader(new System.IO.StringReader(s));
            tk = new NGramTokenFilter(tk, minGram, maxGram, preserveOriginal);
            CharTermAttribute termAtt = tk.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            OffsetAttribute offsetAtt = tk.AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
            tk.Reset();
            if (codePointCount < minGram && preserveOriginal)
            {
                AssertTrue(tk.IncrementToken());
                AssertEquals(0, offsetAtt.StartOffset());
                AssertEquals(s.Length, offsetAtt.EndOffset());
                AssertEquals(s, termAtt.ToString());
            }

            for (int start = 0; start < codePointCount; ++start)
            {
                for (int end = start + minGram; end <= Math.Min(codePointCount, start + maxGram); ++end)
                {
                    AssertTrue(tk.IncrementToken());
                    AssertEquals(0, offsetAtt.StartOffset());
                    AssertEquals(s.Length, offsetAtt.EndOffset());
                    int startIndex = Character.OffsetByCodePoints(s, 0, start);
                    int endIndex = Character.OffsetByCodePoints(s, 0, end);
                    AssertEquals(s.Substring(startIndex, endIndex - startIndex), termAtt.ToString());
                }
            }

            if (codePointCount > maxGram && preserveOriginal)
            {
                AssertTrue(tk.IncrementToken());
                AssertEquals(0, offsetAtt.StartOffset());
                AssertEquals(s.Length, offsetAtt.EndOffset());
                AssertEquals(s, termAtt.ToString());
            }

            AssertFalse(tk.IncrementToken());
            tk.Dispose();
        }
    }
}