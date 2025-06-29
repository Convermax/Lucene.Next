using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Analysis.Shingle;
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
public class TestEdgeNGramTokenFilter : BaseTokenStreamTestCase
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
            new EdgeNGramTokenFilter(input, 0, 0, false);
        }));
    }

    public virtual void TestInvalidInput2()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new EdgeNGramTokenFilter(input, 2, 1, false);
        }));
    }

    public virtual void TestInvalidInput3()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new EdgeNGramTokenFilter(input, -1, 2, false);
        }));
    }

    public virtual void TestFrontUnigram()
    {
        EdgeNGramTokenFilter tokenizer = new EdgeNGramTokenFilter(input, 1, 1, false);
        AssertTokenStreamContents(tokenizer, new string[] { "a" }, new int[] { 0 }, new int[] { 5 });
    }

    public virtual void TestOversizedNgrams()
    {
        EdgeNGramTokenFilter tokenizer = new EdgeNGramTokenFilter(input, 6, 6, false);
        AssertTokenStreamContents(tokenizer, new string[0], new int[0], new int[0]);
    }

    public virtual void TestOversizedNgramsPreserveOriginal()
    {
        EdgeNGramTokenFilter tokenizer = new EdgeNGramTokenFilter(input, 6, 6, true);
        AssertTokenStreamContents(tokenizer, new string[] { "abcde" }, new int[] { 0 }, new int[] { 5 });
    }

    public virtual void TestPreserveOriginal()
    {
        string inputString = "a bcd efghi jk";
        {
            // preserveOriginal = false
            TokenStream ts = WhitespaceMockTokenizer(inputString);
            EdgeNGramTokenFilter filter = new EdgeNGramTokenFilter(ts, 2, 3, false);
            AssertTokenStreamContents(filter, new string[] { "bc", "bcd", "ef", "efg", "jk" }, new int[] { 2, 2, 6, 6, 12 }, new int[] { 5, 5, 11, 11, 14 }, new int[] { 2, 0, 1, 0, 1 });
        }

        {
            // preserveOriginal = true
            TokenStream ts = WhitespaceMockTokenizer(inputString);
            EdgeNGramTokenFilter filter = new EdgeNGramTokenFilter(ts, 2, 3, true);
            AssertTokenStreamContents(filter, new string[] { "a", "bc", "bcd", "ef", "efg", "efghi", "jk" }, new int[] { 0, 2, 2, 6, 6, 6, 12 }, new int[] { 1, 5, 5, 11, 11, 11, 14 }, new int[] { 1, 1, 0, 1, 0, 0, 1 });
        }
    }

    public virtual void TestFrontRangeOfNgrams()
    {
        EdgeNGramTokenFilter tokenizer = new EdgeNGramTokenFilter(input, 1, 3, false);
        AssertTokenStreamContents(tokenizer, new string[] { "a", "ab", "abc" }, new int[] { 0, 0, 0 }, new int[] { 5, 5, 5 });
    }

    public virtual void TestFilterPositions()
    {
        TokenStream ts = WhitespaceMockTokenizer("abcde vwxyz");
        EdgeNGramTokenFilter tokenizer = new EdgeNGramTokenFilter(ts, 1, 3, false);
        AssertTokenStreamContents(tokenizer, new string[] { "a", "ab", "abc", "v", "vw", "vwx" }, new int[] { 0, 0, 0, 6, 6, 6 }, new int[] { 5, 5, 5, 11, 11, 11 });
    }

    private class PositionFilter : TokenFilter
    {
        private readonly PositionIncrementAttribute posIncrAtt;
        private bool started;
        internal PositionFilter(TokenStream input) : base(input)
        {
			posIncrAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
		}

        public override bool IncrementToken()
        {
            if (input.IncrementToken())
            {
                if (started)
                {
                    posIncrAtt.SetPositionIncrement(0);
                }
                else
                {
                    started = true;
                }

                return true;
            }
            else
            {
                return false;
            }
        }

        public override void Reset()
        {
            base.Reset();
            started = false;
        }
    }

    public virtual void TestFirstTokenPositionIncrement()
    {
        TokenStream ts = WhitespaceMockTokenizer("a abc");
        // All but first token will get 0 position increment
        ts = new PositionFilter(ts);
        EdgeNGramTokenFilter filter = new EdgeNGramTokenFilter(ts, 2, 3, false);
        // The first token "a" will not be output, since it's smaller than the mingram size of 2.
        // The second token on input to EdgeNGramTokenFilter will have position increment of 0,
        // which should be increased to 1, since this is the first output token in the stream.
        AssertTokenStreamContents(filter, new string[] { "ab", "abc" }, new int[] { 2, 2 }, new int[] { 5, 5 }, new int[] { 1, 0 });
    }

    public virtual void TestSmallTokenInStream()
    {
        input = WhitespaceMockTokenizer("abc de fgh");
        EdgeNGramTokenFilter tokenizer = new EdgeNGramTokenFilter(input, 3, 3, false);
        AssertTokenStreamContents(tokenizer, new string[] { "abc", "fgh" }, new int[] { 0, 7 }, new int[] { 3, 10 });
    }

    public virtual void TestReset()
    {
        WhitespaceTokenizer tokenizer = new WhitespaceTokenizer();
        tokenizer.SetReader(new System.IO.StringReader("abcde"));
        EdgeNGramTokenFilter filter = new EdgeNGramTokenFilter(tokenizer, 1, 3, false);
        AssertTokenStreamContents(filter, new string[] { "a", "ab", "abc" }, new int[] { 0, 0, 0 }, new int[] { 5, 5, 5 });
        tokenizer.SetReader(new System.IO.StringReader("abcde"));
        AssertTokenStreamContents(filter, new string[] { "a", "ab", "abc" }, new int[] { 0, 0, 0 }, new int[] { 5, 5, 5 });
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
            Analyzer a = new AnonymousAnalyzer(min, max, preserveOriginal);
            CheckRandomData(Random(), a, 10 * RANDOM_MULTIPLIER);
            a.Dispose();
        }
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new EdgeNGramTokenFilter(tokenizer, min, max, preserveOriginal));
        }

        private readonly int min;
        private readonly int max;
        private readonly bool preserveOriginal;
        public AnonymousAnalyzer(int min, int max, bool preserveOriginal)
        {
            this.min = min;
            this.max = max;
            this.preserveOriginal = preserveOriginal;
        }
    }

    public virtual void TestEmptyTerm()
    {
        Random random = Random();
        Analyzer a = new AnonymousAnalyzer1();
        CheckAnalysisConsistency(random, a, random.NextBoolean(), "");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new EdgeNGramTokenFilter(tokenizer, 2, 15, false));
        }
    }

    public virtual void TestGraphs()
    {
        TokenStream tk = new LetterTokenizer();
        ((Tokenizer)(tk)).SetReader(new System.IO.StringReader("abc d efgh ij klmno p q"));
        tk = new ShingleFilter(tk);
        tk = new EdgeNGramTokenFilter(tk, 7, 10, false);
        AssertTokenStreamContents(tk, new string[] { "efgh ij", "ij klmn", "ij klmno", "klmno p" }, new int[] { 6, 11, 11, 14 }, new int[] { 13, 19, 19, 21 }, new int[] { 3, 1, 0, 1 }, new int[] { 2, 2, 2, 2 }, 23);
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
            tk = new EdgeNGramTokenFilter(tk, minGram, maxGram, preserveOriginal);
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

            for (int j = minGram; j <= Math.Min(codePointCount, maxGram); j++)
            {
                AssertTrue(tk.IncrementToken());
                AssertEquals(0, offsetAtt.StartOffset());
                AssertEquals(s.Length, offsetAtt.EndOffset());
                int end = Character.OffsetByCodePoints(s, 0, j);
                AssertEquals(s.Substring(0, end), termAtt.ToString());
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

    public virtual void TestEndPositionIncrement()
    {
        TokenStream source = WhitespaceMockTokenizer("seventeen one two three four");
        TokenStream input = new EdgeNGramTokenFilter(source, 8, 8, false);
        PositionIncrementAttribute posIncAtt = input.AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        input.Reset();
        while (input.IncrementToken())
        {
        }

        input.End();
        AssertEquals(4, posIncAtt.GetPositionIncrement());
    }
}