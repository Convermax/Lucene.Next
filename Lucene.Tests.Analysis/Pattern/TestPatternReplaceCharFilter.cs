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

namespace Lucene.Analysis.Pattern;
public class TestPatternReplaceCharFilter : BaseTokenStreamTestCase
{
    public virtual void TestFailingDot()
    {
        CheckOutput("A. .B.", "\\.[\\s]*", ".", "A..B.", "A..B.");
    }

    public virtual void TestLongerReplacement()
    {
        CheckOutput("XXabcZZabcYY", "abc", "abcde", "XXabcdeZZabcdeYY", "XXabcccZZabcccYY");
        CheckOutput("XXabcabcYY", "abc", "abcde", "XXabcdeabcdeYY", "XXabcccabcccYY");
        CheckOutput("abcabcYY", "abc", "abcde", "abcdeabcdeYY", "abcccabcccYY");
        CheckOutput("YY", "^", "abcde", "abcdeYY", "YYYYYYY");
        CheckOutput("YY", "$", "abcde", "YYabcde", "YYYYYYY");
        CheckOutput("XYZ", ".", "abc", "abcabcabc", "XXXYYYZZZ");
        CheckOutput("XYZ", ".", "$0abc", "XabcYabcZabc", "XXXXYYYYZZZZ");
    }

    public virtual void TestShorterReplacement()
    {
        CheckOutput("XXabcZZabcYY", "abc", "xy", "XXxyZZxyYY", "XXabZZabYY");
        CheckOutput("XXabcabcYY", "abc", "xy", "XXxyxyYY", "XXababYY");
        CheckOutput("abcabcYY", "abc", "xy", "xyxyYY", "ababYY");
        CheckOutput("abcabcYY", "abc", "", "YY", "YY");
        CheckOutput("YYabcabc", "abc", "", "YY", "YY");
    }

    private void CheckOutput(string input, string pattern, string replacement, string expectedOutput, string expectedIndexMatchedOutput)
    {
        CharFilter cs = new PatternReplaceCharFilter(Pattern(pattern), replacement, new System.IO.StringReader(input));
        StringBuilder output = new StringBuilder();
        for (int chr = cs.Read(); chr > 0; chr = cs.Read())
        {
            output.Append((char)(chr));
        }

        StringBuilder indexMatched = new StringBuilder();
        for (int i = 0; i < output.Length; i++)
        {
            indexMatched.Append((cs.CorrectOffset(i) < 0 ? "-" : input.CharAt(cs.CorrectOffset(i))));
        }

        bool outputGood = expectedOutput.ContentEquals(output);
        bool indexMatchedGood = expectedIndexMatchedOutput.ContentEquals(indexMatched);
        if (!outputGood || !indexMatchedGood || false)
        {
            DummySystem.@out.Println("Pattern : " + pattern);
            DummySystem.@out.Println("Replac. : " + replacement);
            DummySystem.@out.Println("Input   : " + input);
            DummySystem.@out.Println("Output  : " + output);
            DummySystem.@out.Println("Expected: " + expectedOutput);
            DummySystem.@out.Println("Output/i: " + indexMatched);
            DummySystem.@out.Println("Expected: " + expectedIndexMatchedOutput);
            DummySystem.@out.Println();
        }

        AssertTrue("Output doesn't match.", outputGood);
        AssertTrue("Index-matched output doesn't match.", indexMatchedGood);
    }

    //           1111
    // 01234567890123
    // this is test.
    public virtual void TestNothingChange()
    {
        string BLOCK = "this is test.";
        CharFilter cs = new PatternReplaceCharFilter(Pattern("(aa)\\s+(bb)\\s+(cc)"), "$1$2$3", new System.IO.StringReader(BLOCK));
        TokenStream ts = WhitespaceMockTokenizer(cs);
        AssertTokenStreamContents(ts, new string[] { "this", "is", "test." }, new int[] { 0, 5, 8 }, new int[] { 4, 7, 13 }, BLOCK.Length);
    }

    // 012345678
    // aa bb cc
    public virtual void TestReplaceByEmpty()
    {
        string BLOCK = "aa bb cc";
        CharFilter cs = new PatternReplaceCharFilter(Pattern("(aa)\\s+(bb)\\s+(cc)"), "", new System.IO.StringReader(BLOCK));
        TokenStream ts = WhitespaceMockTokenizer(cs);
        AssertTokenStreamContents(ts, new string[] { });
    }

    // 012345678
    // aa bb cc
    // aa#bb#cc
    public virtual void Test1block1matchSameLength()
    {
        string BLOCK = "aa bb cc";
        CharFilter cs = new PatternReplaceCharFilter(Pattern("(aa)\\s+(bb)\\s+(cc)"), "$1#$2#$3", new System.IO.StringReader(BLOCK));
        TokenStream ts = WhitespaceMockTokenizer(cs);
        AssertTokenStreamContents(ts, new string[] { "aa#bb#cc" }, new int[] { 0 }, new int[] { 8 }, BLOCK.Length);
    }

    //           11111
    // 012345678901234
    // aa bb cc dd
    // aa##bb###cc dd
    public virtual void Test1block1matchLonger()
    {
        string BLOCK = "aa bb cc dd";
        CharFilter cs = new PatternReplaceCharFilter(Pattern("(aa)\\s+(bb)\\s+(cc)"), "$1##$2###$3", new System.IO.StringReader(BLOCK));
        TokenStream ts = WhitespaceMockTokenizer(cs);
        AssertTokenStreamContents(ts, new string[] { "aa##bb###cc", "dd" }, new int[] { 0, 9 }, new int[] { 8, 11 }, BLOCK.Length);
    }

    // 01234567
    //  a  a
    //  aa  aa
    public virtual void Test1block2matchLonger()
    {
        string BLOCK = " a  a";
        CharFilter cs = new PatternReplaceCharFilter(Pattern("a"), "aa", new System.IO.StringReader(BLOCK));
        TokenStream ts = WhitespaceMockTokenizer(cs);
        AssertTokenStreamContents(ts, new string[] { "aa", "aa" }, new int[] { 1, 4 }, new int[] { 2, 5 }, BLOCK.Length);
    }

    //           11111
    // 012345678901234
    // aa  bb   cc dd
    // aa#bb dd
    public virtual void Test1block1matchShorter()
    {
        string BLOCK = "aa  bb   cc dd";
        CharFilter cs = new PatternReplaceCharFilter(Pattern("(aa)\\s+(bb)\\s+(cc)"), "$1#$2", new System.IO.StringReader(BLOCK));
        TokenStream ts = WhitespaceMockTokenizer(cs);
        AssertTokenStreamContents(ts, new string[] { "aa#bb", "dd" }, new int[] { 0, 12 }, new int[] { 11, 14 }, BLOCK.Length);
    }

    //           111111111122222222223333
    // 0123456789012345678901234567890123
    //   aa bb cc --- aa bb aa   bb   cc
    //   aa  bb  cc --- aa bb aa  bb  cc
    public virtual void Test1blockMultiMatches()
    {
        string BLOCK = "  aa bb cc --- aa bb aa   bb   cc";
        CharFilter cs = new PatternReplaceCharFilter(Pattern("(aa)\\s+(bb)\\s+(cc)"), "$1  $2  $3", new System.IO.StringReader(BLOCK));
        TokenStream ts = WhitespaceMockTokenizer(cs);
        AssertTokenStreamContents(ts, new string[] { "aa", "bb", "cc", "---", "aa", "bb", "aa", "bb", "cc" }, new int[] { 2, 6, 9, 11, 15, 18, 21, 25, 29 }, new int[] { 4, 8, 10, 14, 17, 20, 23, 27, 33 }, BLOCK.Length);
    }

    public virtual void Test2blocksMultiMatches()
    {
        string BLOCK = "  aa bb cc --- aa bb aa. bb aa   bb cc";
        CharFilter cs = new PatternReplaceCharFilter(Pattern("(aa)\\s+(bb)"), "$1##$2", new System.IO.StringReader(BLOCK));
        TokenStream ts = WhitespaceMockTokenizer(cs);
        AssertTokenStreamContents(ts, new string[] { "aa##bb", "cc", "---", "aa##bb", "aa.", "bb", "aa##bb", "cc" }, new int[] { 2, 8, 11, 15, 21, 25, 28, 36 }, new int[] { 7, 10, 14, 20, 24, 27, 35, 38 }, BLOCK.Length);
    }

    //           11111111112222222222333333333
    // 012345678901234567890123456789012345678
    //  a bb - ccc . --- bb a . ccc ccc bb
    //  aa b - c . --- b aa . c c b
    public virtual void TestChain()
    {
        string BLOCK = " a bb - ccc . --- bb a . ccc ccc bb";
        CharFilter cs = new PatternReplaceCharFilter(Pattern("a"), "aa", new System.IO.StringReader(BLOCK));
        cs = new PatternReplaceCharFilter(Pattern("bb"), "b", cs);
        cs = new PatternReplaceCharFilter(Pattern("ccc"), "c", cs);
        TokenStream ts = WhitespaceMockTokenizer(cs);
        AssertTokenStreamContents(ts, new string[] { "aa", "b", "-", "c", ".", "---", "b", "aa", ".", "c", "c", "b" }, new int[] { 1, 3, 6, 8, 12, 14, 18, 21, 23, 25, 29, 33 }, new int[] { 2, 5, 7, 11, 13, 17, 20, 22, 24, 28, 32, 35 }, BLOCK.Length);
    }

    private Regex Pattern(string p)
    {
        return new Regex(p, RegexOptions.Compiled);
    }

    /// <summary>
    /// A demonstration of how backtracking regular expressions can lead to relatively easy DoS
    /// attacks.
    /// </summary>
    /// <remarks>
    /// @see<a 
    ///href="http://swtch.com/~rsc/regexp/regexp1.html">"http://swtch.com/~rsc/regexp/regexp1.html"</a>
    /// </remarks>
    [SkippableFact]
    public virtual void TestNastyPattern()
    {
        Regex p = new Regex("(c.+)*xy", RegexOptions.Compiled);
        string input = "[;<!--aecbbaa--><    febcfdc fbb = \"fbeeebff\" fc = dd   >\\';<eefceceaa e= babae\" eacbaff =\"fcfaccacd\" = bcced>>><  bccaafe edb = ecfccdff\"   <?</script><    edbd ebbcd=\"faacfcc\" aeca= bedbc ceeaac =adeafde aadccdaf = \"afcc ffda=aafbe &#x16921ed5\"1843785582']";
        for (int i = 0; i < input.Length; i++)
        {
            Matcher matcher = p.Matcher(input.Substring(0, i));
            long t = DummySystem.NanoTime();
            if (matcher.Find())
            {
                DummySystem.@out.Println(matcher.Group());
            }

            DummySystem.@out.Println(i + " > " + TimeUnit.NANOSECONDS.ToSeconds(DummySystem.NanoTime() - t));
        }
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        int numPatterns = 5;
        Random random = new Random(Random().NextInt());
        for (int i = 0; i < numPatterns; i++)
        {
            Regex p = TestUtil.RandomPattern(Random());
            string replacement = TestUtil.RandomSimpleString(random);
            Analyzer a = new AnonymousAnalyzer(p, replacement);
            /* max input length. don't make it longer -- exponential processing
             * time for certain patterns. */
            int maxInputLength = 30;
            /* ASCII only input?: */
            bool asciiOnly = true;
            CheckRandomData(random, a, 50 * RANDOM_MULTIPLIER, maxInputLength, asciiOnly);
            a.Dispose();
        }
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, tokenizer);
        }

        public override System.IO.TextReader InitReader(string fieldName, System.IO.TextReader reader)
        {
            return new PatternReplaceCharFilter(p, replacement, reader);
        }

        private readonly Regex p;
        private readonly string replacement;
        public AnonymousAnalyzer(Regex p, string replacement)
        {
            this.p = p;
            this.replacement = replacement;
        }
    }
}