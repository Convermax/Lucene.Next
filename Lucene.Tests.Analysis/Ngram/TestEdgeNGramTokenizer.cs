using Lucene.Analysis;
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
public class TestEdgeNGramTokenizer : BaseTokenStreamTestCase
{
    private System.IO.StringReader input;
    public override void SetUp()
    {
        base.SetUp();
        input = new System.IO.StringReader("abcde");
    }

    public virtual void TestInvalidInput()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new EdgeNGramTokenizer(0, 0).SetReader(input);
        }));
    }

    public virtual void TestInvalidInput2()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new EdgeNGramTokenizer(2, 1).SetReader(input);
        }));
    }

    public virtual void TestInvalidInput3()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new EdgeNGramTokenizer(-1, 2).SetReader(input);
        }));
    }

    public virtual void TestFrontUnigram()
    {
        EdgeNGramTokenizer tokenizer = new EdgeNGramTokenizer(1, 1);
        tokenizer.SetReader(input);
        AssertTokenStreamContents(tokenizer, new string[] { "a" }, new int[] { 0 }, new int[] { 1 }, 5);
    }

    public virtual void TestOversizedNgrams()
    {
        EdgeNGramTokenizer tokenizer = new EdgeNGramTokenizer(6, 6);
        tokenizer.SetReader(input);
        AssertTokenStreamContents(tokenizer, new string[0], new int[0], new int[0], 5);
    }

    public virtual void TestFrontRangeOfNgrams()
    {
        EdgeNGramTokenizer tokenizer = new EdgeNGramTokenizer(1, 3);
        tokenizer.SetReader(input);
        AssertTokenStreamContents(tokenizer, new string[] { "a", "ab", "abc" }, new int[] { 0, 0, 0 }, new int[] { 1, 2, 3 }, 5);
    }

    public virtual void TestReset()
    {
        EdgeNGramTokenizer tokenizer = new EdgeNGramTokenizer(1, 3);
        tokenizer.SetReader(input);
        AssertTokenStreamContents(tokenizer, new string[] { "a", "ab", "abc" }, new int[] { 0, 0, 0 }, new int[] { 1, 2, 3 }, 5);
        tokenizer.SetReader(new System.IO.StringReader("abcde"));
        AssertTokenStreamContents(tokenizer, new string[] { "a", "ab", "abc" }, new int[] { 0, 0, 0 }, new int[] { 1, 2, 3 }, 5);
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
            CheckRandomData(Random(), a, 100 * RANDOM_MULTIPLIER, 20);
            CheckRandomData(Random(), a, 10 * RANDOM_MULTIPLIER, 8192);
            a.Dispose();
        }
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new EdgeNGramTokenizer(min, max);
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

    public virtual void TestTokenizerPositions()
    {
        EdgeNGramTokenizer tokenizer = new EdgeNGramTokenizer(1, 3);
        tokenizer.SetReader(new System.IO.StringReader("abcde"));
        AssertTokenStreamContents(tokenizer, new string[] { "a", "ab", "abc" }, new int[] { 0, 0, 0 }, new int[] { 1, 2, 3 }, null, new int[] { 1, 1, 1 }, null, null, false);
    }

    private static void TestNGrams(int minGram, int maxGram, int length, string nonTokenChars)
    {
        string s = RandomStrings.RandomAsciiLettersOfLengthBetween(Random(), length, length);
        TestNGrams(minGram, maxGram, s, nonTokenChars);
    }

    private static void TestNGrams(int minGram, int maxGram, string s, string nonTokenChars)
    {
        TestNGramTokenizer.TestNGrams(minGram, maxGram, s, nonTokenChars, true);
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