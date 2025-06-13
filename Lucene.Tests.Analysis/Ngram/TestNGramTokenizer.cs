using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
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

namespace Lucene.Analysis.Ngram;
public class TestNGramTokenizer : BaseTokenStreamTestCase
{
    private System.IO.StringReader input;
    public override void SetUp()
    {
        base.SetUp();
        input = new System.IO.StringReader("abcde");
    }

    public virtual void TestInvalidInput()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new NGramTokenizer(2, 1);
        }));
    }

    public virtual void TestInvalidInput2()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            NGramTokenizer tok = new NGramTokenizer(0, 1);
            tok.SetReader(input);
        }));
    }

    public virtual void TestUnigrams()
    {
        NGramTokenizer tokenizer = new NGramTokenizer(1, 1);
        tokenizer.SetReader(input);
        AssertTokenStreamContents(tokenizer, new string[] { "a", "b", "c", "d", "e" }, new int[] { 0, 1, 2, 3, 4 }, new int[] { 1, 2, 3, 4, 5 }, 5);
    }

    public virtual void TestBigrams()
    {
        NGramTokenizer tokenizer = new NGramTokenizer(2, 2);
        tokenizer.SetReader(input);
        AssertTokenStreamContents(tokenizer, new string[] { "ab", "bc", "cd", "de" }, new int[] { 0, 1, 2, 3 }, new int[] { 2, 3, 4, 5 }, 5);
    }

    public virtual void TestNgrams()
    {
        NGramTokenizer tokenizer = new NGramTokenizer(1, 3);
        tokenizer.SetReader(input);
        AssertTokenStreamContents(tokenizer, new string[] { "a", "ab", "abc", "b", "bc", "bcd", "c", "cd", "cde", "d", "de", "e" }, new int[] { 0, 0, 0, 1, 1, 1, 2, 2, 2, 3, 3, 4 }, new int[] { 1, 2, 3, 2, 3, 4, 3, 4, 5, 4, 5, 5 }, null, null, null, 5, false);
    }

    public virtual void TestOversizedNgrams()
    {
        NGramTokenizer tokenizer = new NGramTokenizer(6, 7);
        tokenizer.SetReader(input);
        AssertTokenStreamContents(tokenizer, new string[0], new int[0], new int[0], 5);
    }

    public virtual void TestReset()
    {
        NGramTokenizer tokenizer = new NGramTokenizer(1, 1);
        tokenizer.SetReader(input);
        AssertTokenStreamContents(tokenizer, new string[] { "a", "b", "c", "d", "e" }, new int[] { 0, 1, 2, 3, 4 }, new int[] { 1, 2, 3, 4, 5 }, 5);
        tokenizer.SetReader(new System.IO.StringReader("abcde"));
        AssertTokenStreamContents(tokenizer, new string[] { "a", "b", "c", "d", "e" }, new int[] { 0, 1, 2, 3, 4 }, new int[] { 1, 2, 3, 4, 5 }, 5);
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        int numIters = TEST_NIGHTLY ? 10 : 1;
        for (int i = 0; i < numIters; i++)
        {
            int min = TestUtil.NextInt(Random(), 2, 10);
            int max = TestUtil.NextInt(Random(), min, 20);
            Analyzer a = new AnonymousAnalyzer(min, max);
            CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER, 20);
            CheckRandomData(Random(), a, 10 * RANDOM_MULTIPLIER, 1027);
            a.Dispose();
        }
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new NGramTokenizer(min, max);
            return new TokenStreamComponents(tokenizer, tokenizer);
        }

        private readonly int min;
        private readonly int max;
        public AnonymousAnalyzer(int min, int max)
        {
            this.min = min;
            this.max = max;
        }
    }

    private static void TestNGrams(int minGram, int maxGram, int length, string nonTokenChars)
    {
        string s = RandomStrings.RandomAsciiLettersOfLengthBetween(Random(), length, length);
        TestNGrams(minGram, maxGram, s, nonTokenChars);
    }

    private static void TestNGrams(int minGram, int maxGram, string s, string nonTokenChars)
    {
        TestNGrams(minGram, maxGram, s, nonTokenChars, false);
    }

    internal static int[] ToCodePoints(CharSequence s)
    {
        int[] codePoints = new int[Character.CodePointCount(s, 0, s.length())];
        for (int i = 0, j = 0; i < s.length(); ++j)
        {
            codePoints[j] = Character.CodePointAt(s, i);
            i += Character.CharCount(codePoints[j]);
        }

        return codePoints;
    }

    internal static bool IsTokenChar(string nonTokenChars, int codePoint)
    {
        for (int i = 0; i < nonTokenChars.Length();)
        {
            int cp = nonTokenChars.CodePointAt(i);
            if (cp == codePoint)
            {
                return false;
            }

            i += Character.CharCount(cp);
        }

        return true;
    }

    internal static void TestNGrams(int minGram, int maxGram, string s, string nonTokenChars, bool edgesOnly)
    {
        // convert the string to code points
        int[] codePoints = ToCodePoints(s);
        int[] offsets = new int[codePoints.Length + 1];
        for (int i = 0; i < codePoints.Length; ++i)
        {
            offsets[i + 1] = offsets[i] + Character.CharCount(codePoints[i]);
        }

        Tokenizer grams = new AnonymousNGramTokenizer(minGram, maxGram, edgesOnly, nonTokenChars);
        grams.SetReader(new System.IO.StringReader(s));
        CharTermAttribute termAtt = grams.AddAttribute(typeof(CharTermAttribute));
        PositionIncrementAttribute posIncAtt = grams.AddAttribute(typeof(PositionIncrementAttribute));
        PositionLengthAttribute posLenAtt = grams.AddAttribute(typeof(PositionLengthAttribute));
        OffsetAttribute offsetAtt = grams.AddAttribute(typeof(OffsetAttribute));
        grams.Reset();
        for (int start = 0; start < codePoints.Length; ++start)
        {
            nextGram:
                for (int end = start + minGram; end <= start + maxGram && end <= codePoints.Length; ++end)
                {
                    if (edgesOnly && start > 0 && IsTokenChar(nonTokenChars, codePoints[start - 1]))
                    {
                        // not on an edge
                        continue;
                    }

                    for (int j = start; j < end; ++j)
                    {
                        if (!IsTokenChar(nonTokenChars, codePoints[j]))
                        {
                            continue;
                        }
                    }

                    AssertTrue(grams.IncrementToken());
                    AssertArrayEquals(ArrayUtil.CopyOfSubArray(codePoints, start, end), ToCodePoints(termAtt));
                    AssertEquals(1, posIncAtt.GetPositionIncrement());
                    AssertEquals(1, posLenAtt.GetPositionLength());
                    AssertEquals(offsets[start], offsetAtt.StartOffset());
                    AssertEquals(offsets[end], offsetAtt.EndOffset());
                }
        }

        AssertFalse(grams.IncrementToken());
        grams.End();
        AssertEquals(s.Length(), offsetAtt.StartOffset());
        AssertEquals(s.Length(), offsetAtt.EndOffset());
    }

    private sealed class AnonymousNGramTokenizer : NGramTokenizer
    {
        protected override bool IsTokenChar(int chr)
        {
            return nonTokenChars.IndexOf(chr) < 0;
        }

        private readonly object minGram;
        private readonly object maxGram;
        private readonly object edgesOnly;
        private readonly string nonTokenChars;
        public AnonymousNGramTokenizer(object minGram, object maxGram, object edgesOnly, string nonTokenChars) : base(minGram, maxGram, edgesOnly)
        {
            this.minGram = minGram;
            this.maxGram = maxGram;
            this.edgesOnly = edgesOnly;
            this.nonTokenChars = nonTokenChars;
        }
    }

    public virtual void TestLargeInput()
    {
        // test sliding
        int minGram = TestUtil.NextInt(Random(), 1, 100);
        int maxGram = TestUtil.NextInt(Random(), minGram, 100);
        TestNGrams(minGram, maxGram, TestUtil.NextInt(Random(), 3 * 1024, 4 * 1024), "");
    }

    public virtual void TestLargeMaxGram()
    {
        // test sliding with maxGram > 1024
        int minGram = TestUtil.NextInt(Random(), 1290, 1300);
        int maxGram = TestUtil.NextInt(Random(), minGram, 1300);
        TestNGrams(minGram, maxGram, TestUtil.NextInt(Random(), 3 * 1024, 4 * 1024), "");
    }

    public virtual void TestPreTokenization()
    {
        int minGram = TestUtil.NextInt(Random(), 1, 100);
        int maxGram = TestUtil.NextInt(Random(), minGram, 100);
        TestNGrams(minGram, maxGram, TestUtil.NextInt(Random(), 0, 4 * 1024), "a");
    }

    public virtual void TestHeavyPreTokenization()
    {
        int minGram = TestUtil.NextInt(Random(), 1, 100);
        int maxGram = TestUtil.NextInt(Random(), minGram, 100);
        TestNGrams(minGram, maxGram, TestUtil.NextInt(Random(), 0, 4 * 1024), "abcdef");
    }

    public virtual void TestFewTokenChars()
    {
        char[] chrs = new char[TestUtil.NextInt(Random(), 4000, 5000)];
        DummyArrays.Fill(chrs, ' ');
        for (int i = 0; i < chrs.Length; ++i)
        {
            if (Random().NextFloat() < 0.1)
            {
                chrs[i] = 'a';
            }
        }

        int minGram = TestUtil.NextInt(Random(), 1, 2);
        int maxGram = TestUtil.NextInt(Random(), minGram, 2);
        TestNGrams(minGram, maxGram, new string (chrs), " ");
    }

    public virtual void TestFullUTF8Range()
    {
        int minGram = TestUtil.NextInt(Random(), 1, 100);
        int maxGram = TestUtil.NextInt(Random(), minGram, 100);
        string s = TestUtil.RandomUnicodeString(Random(), 4 * 1024);
        TestNGrams(minGram, maxGram, s, "");
        TestNGrams(minGram, maxGram, s, "abcdef");
    }
}