using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Analysis.Tokenattributes;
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

namespace Lucene.Analysis.Commongrams;
public class TestCommonGramsFilter : BaseTokenStreamTestCase
{
    private static readonly CharArraySet commonWords = new CharArraySet(DummyArrays.AsList("s", "a", "b", "c", "d", "the", "of"), false);
    public virtual void TestReset()
    {
        string input = "How the s a brown s cow d like A B thing?";
        WhitespaceTokenizer wt = new WhitespaceTokenizer();
        wt.SetReader(new System.IO.StringReader(input));
        CommonGramsFilter cgf = new CommonGramsFilter(wt, commonWords);
        CharTermAttribute term = cgf.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        cgf.Reset();
        AssertTrue(cgf.IncrementToken());
        AssertEquals("How", term.ToString());
        AssertTrue(cgf.IncrementToken());
        AssertEquals("How_the", term.ToString());
        AssertTrue(cgf.IncrementToken());
        AssertEquals("the", term.ToString());
        AssertTrue(cgf.IncrementToken());
        AssertEquals("the_s", term.ToString());
        cgf.Dispose();
        wt.SetReader(new System.IO.StringReader(input));
        cgf.Reset();
        AssertTrue(cgf.IncrementToken());
        AssertEquals("How", term.ToString());
    }

    public virtual void TestQueryReset()
    {
        string input = "How the s a brown s cow d like A B thing?";
        WhitespaceTokenizer wt = new WhitespaceTokenizer();
        wt.SetReader(new System.IO.StringReader(input));
        CommonGramsFilter cgf = new CommonGramsFilter(wt, commonWords);
        CommonGramsQueryFilter nsf = new CommonGramsQueryFilter(cgf);
        CharTermAttribute term = wt.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        nsf.Reset();
        AssertTrue(nsf.IncrementToken());
        AssertEquals("How_the", term.ToString());
        AssertTrue(nsf.IncrementToken());
        AssertEquals("the_s", term.ToString());
        nsf.Dispose();
        wt.SetReader(new System.IO.StringReader(input));
        nsf.Reset();
        AssertTrue(nsf.IncrementToken());
        AssertEquals("How_the", term.ToString());
    }

    /// <summary>
    /// This is for testing CommonGramsQueryFilter which outputs a set of tokens optimized for querying
    /// with only one token at each position, either a unigram or a bigram It also will not return a
    /// token for the final position if the final word is already in the preceding bigram
    /// Example:(three tokens/positions in) "foo bar the"=&gt;"foo:1|bar:2,bar-the:2|the:3=&gt; "foo"
    /// "bar-the" (2 tokens out)
    /// </summary>
    public virtual void TestCommonGramsQueryFilter()
    {
        Analyzer a = new AnonymousAnalyzer();
        // Stop words used below are "of" "the" and "s"
        // two word queries
        AssertAnalyzesTo(a, "brown fox", new string[] { "brown", "fox" });
        AssertAnalyzesTo(a, "the fox", new string[] { "the_fox" });
        AssertAnalyzesTo(a, "fox of", new string[] { "fox_of" });
        AssertAnalyzesTo(a, "of the", new string[] { "of_the" });
        // one word queries
        AssertAnalyzesTo(a, "the", new string[] { "the" });
        AssertAnalyzesTo(a, "foo", new string[] { "foo" });
        // 3 word combinations s=stopword/common word n=not a stop word
        AssertAnalyzesTo(a, "n n n", new string[] { "n", "n", "n" });
        AssertAnalyzesTo(a, "quick brown fox", new string[] { "quick", "brown", "fox" });
        AssertAnalyzesTo(a, "n n s", new string[] { "n", "n_s" });
        AssertAnalyzesTo(a, "quick brown the", new string[] { "quick", "brown_the" });
        AssertAnalyzesTo(a, "n s n", new string[] { "n_s", "s_n" });
        AssertAnalyzesTo(a, "quick the brown", new string[] { "quick_the", "the_brown" });
        AssertAnalyzesTo(a, "n s s", new string[] { "n_s", "s_s" });
        AssertAnalyzesTo(a, "fox of the", new string[] { "fox_of", "of_the" });
        AssertAnalyzesTo(a, "s n n", new string[] { "s_n", "n", "n" });
        AssertAnalyzesTo(a, "the quick brown", new string[] { "the_quick", "quick", "brown" });
        AssertAnalyzesTo(a, "s n s", new string[] { "s_n", "n_s" });
        AssertAnalyzesTo(a, "the fox of", new string[] { "the_fox", "fox_of" });
        AssertAnalyzesTo(a, "s s n", new string[] { "s_s", "s_n" });
        AssertAnalyzesTo(a, "of the fox", new string[] { "of_the", "the_fox" });
        AssertAnalyzesTo(a, "s s s", new string[] { "s_s", "s_s" });
        AssertAnalyzesTo(a, "of the of", new string[] { "of_the", "the_of" });
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string field)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new CommonGramsQueryFilter(new CommonGramsFilter(tokenizer, commonWords)));
        }
    }

    public virtual void DoTestCommonGramsFilter()
    {
        Analyzer a = new AnonymousAnalyzer1();
        // Stop words used below are "of" "the" and "s"
        // one word queries
        AssertAnalyzesTo(a, "the", new string[] { "the" });
        AssertAnalyzesTo(a, "foo", new string[] { "foo" });
        // two word queries
        AssertAnalyzesTo(a, "brown fox", new string[] { "brown", "fox" }, new int[] { 1, 1 });
        AssertAnalyzesTo(a, "the fox", new string[] { "the", "the_fox", "fox" }, new int[] { 1, 0, 1 });
        AssertAnalyzesTo(a, "fox of", new string[] { "fox", "fox_of", "of" }, new int[] { 1, 0, 1 });
        AssertAnalyzesTo(a, "of the", new string[] { "of", "of_the", "the" }, new int[] { 1, 0, 1 });
        // 3 word combinations s=stopword/common word n=not a stop word
        AssertAnalyzesTo(a, "n n n", new string[] { "n", "n", "n" }, new int[] { 1, 1, 1 });
        AssertAnalyzesTo(a, "quick brown fox", new string[] { "quick", "brown", "fox" }, new int[] { 1, 1, 1 });
        AssertAnalyzesTo(a, "n n s", new string[] { "n", "n", "n_s", "s" }, new int[] { 1, 1, 0, 1 });
        AssertAnalyzesTo(a, "quick brown the", new string[] { "quick", "brown", "brown_the", "the" }, new int[] { 1, 1, 0, 1 });
        AssertAnalyzesTo(a, "n s n", new string[] { "n", "n_s", "s", "s_n", "n" }, new int[] { 1, 0, 1, 0, 1 });
        AssertAnalyzesTo(a, "quick the fox", new string[] { "quick", "quick_the", "the", "the_fox", "fox" }, new int[] { 1, 0, 1, 0, 1 });
        AssertAnalyzesTo(a, "n s s", new string[] { "n", "n_s", "s", "s_s", "s" }, new int[] { 1, 0, 1, 0, 1 });
        AssertAnalyzesTo(a, "fox of the", new string[] { "fox", "fox_of", "of", "of_the", "the" }, new int[] { 1, 0, 1, 0, 1 });
        AssertAnalyzesTo(a, "s n n", new string[] { "s", "s_n", "n", "n" }, new int[] { 1, 0, 1, 1 });
        AssertAnalyzesTo(a, "the quick brown", new string[] { "the", "the_quick", "quick", "brown" }, new int[] { 1, 0, 1, 1 });
        AssertAnalyzesTo(a, "s n s", new string[] { "s", "s_n", "n", "n_s", "s" }, new int[] { 1, 0, 1, 0, 1 });
        AssertAnalyzesTo(a, "the fox of", new string[] { "the", "the_fox", "fox", "fox_of", "of" }, new int[] { 1, 0, 1, 0, 1 });
        AssertAnalyzesTo(a, "s s n", new string[] { "s", "s_s", "s", "s_n", "n" }, new int[] { 1, 0, 1, 0, 1 });
        AssertAnalyzesTo(a, "of the fox", new string[] { "of", "of_the", "the", "the_fox", "fox" }, new int[] { 1, 0, 1, 0, 1 });
        AssertAnalyzesTo(a, "s s s", new string[] { "s", "s_s", "s", "s_s", "s" }, new int[] { 1, 0, 1, 0, 1 });
        AssertAnalyzesTo(a, "of the of", new string[] { "of", "of_the", "the", "the_of", "of" }, new int[] { 1, 0, 1, 0, 1 });
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string field)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new CommonGramsFilter(tokenizer, commonWords));
        }
    }

    /// <summary>
    /// Test that CommonGramsFilter works correctly in case-insensitive mode
    /// </summary>
    public virtual void TestCaseSensitive()
    {
        string input = "How The s a brown s cow d like A B thing?";
        MockTokenizer wt = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        wt.SetReader(new System.IO.StringReader(input));
        TokenFilter cgf = new CommonGramsFilter(wt, commonWords);
        AssertTokenStreamContents(cgf, new string[] { "How", "The", "The_s", "s", "s_a", "a", "a_brown", "brown", "brown_s", "s", "s_cow", "cow", "cow_d", "d", "d_like", "like", "A", "B", "thing?" });
    }

    /// <summary>
    /// Test CommonGramsQueryFilter in the case that the last word is a stopword
    /// </summary>
    public virtual void TestLastWordisStopWord()
    {
        string input = "dog the";
        MockTokenizer wt = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        wt.SetReader(new System.IO.StringReader(input));
        CommonGramsFilter cgf = new CommonGramsFilter(wt, commonWords);
        TokenFilter nsf = new CommonGramsQueryFilter(cgf);
        AssertTokenStreamContents(nsf, new string[] { "dog_the" });
    }

    /// <summary>
    /// Test CommonGramsQueryFilter in the case that the first word is a stopword
    /// </summary>
    public virtual void TestFirstWordisStopWord()
    {
        string input = "the dog";
        MockTokenizer wt = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        wt.SetReader(new System.IO.StringReader(input));
        CommonGramsFilter cgf = new CommonGramsFilter(wt, commonWords);
        TokenFilter nsf = new CommonGramsQueryFilter(cgf);
        AssertTokenStreamContents(nsf, new string[] { "the_dog" });
    }

    /// <summary>
    /// Test CommonGramsQueryFilter in the case of a single (stop)word query
    /// </summary>
    public virtual void TestOneWordQueryStopWord()
    {
        string input = "the";
        MockTokenizer wt = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        wt.SetReader(new System.IO.StringReader(input));
        CommonGramsFilter cgf = new CommonGramsFilter(wt, commonWords);
        TokenFilter nsf = new CommonGramsQueryFilter(cgf);
        AssertTokenStreamContents(nsf, new string[] { "the" });
    }

    /// <summary>
    /// Test CommonGramsQueryFilter in the case of a single word query
    /// </summary>
    public virtual void TestOneWordQuery()
    {
        string input = "monster";
        MockTokenizer wt = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        wt.SetReader(new System.IO.StringReader(input));
        CommonGramsFilter cgf = new CommonGramsFilter(wt, commonWords);
        TokenFilter nsf = new CommonGramsQueryFilter(cgf);
        AssertTokenStreamContents(nsf, new string[] { "monster" });
    }

    /// <summary>
    /// Test CommonGramsQueryFilter when first and last words are stopwords.
    /// </summary>
    public virtual void TestFirstAndLastStopWord()
    {
        string input = "the of";
        MockTokenizer wt = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        wt.SetReader(new System.IO.StringReader(input));
        CommonGramsFilter cgf = new CommonGramsFilter(wt, commonWords);
        TokenFilter nsf = new CommonGramsQueryFilter(cgf);
        AssertTokenStreamContents(nsf, new string[] { "the_of" });
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer a = new AnonymousAnalyzer2();
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
        a.Dispose();
        Analyzer b = new AnonymousAnalyzer3();
        CheckRandomData(Random(), b, 200 * RANDOM_MULTIPLIER);
        b.Dispose();
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer t = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            CommonGramsFilter cgf = new CommonGramsFilter(t, commonWords);
            return new TokenStreamComponents(t, cgf);
        }
    }

    private sealed class AnonymousAnalyzer3 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer t = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            CommonGramsFilter cgf = new CommonGramsFilter(t, commonWords);
            return new TokenStreamComponents(t, new CommonGramsQueryFilter(cgf));
        }
    }
}