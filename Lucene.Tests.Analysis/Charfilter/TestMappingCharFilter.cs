using Lucene.Analysis;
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

namespace Lucene.Analysis.Charfilter;
public class TestMappingCharFilter : BaseTokenStreamTestCase
{
    internal NormalizeCharMap normMap;
    public override void SetUp()
    {
        base.SetUp();
        NormalizeCharMap.Builder builder = new NormalizeCharMap.Builder();
        builder.Add("aa", "a");
        builder.Add("bbb", "b");
        builder.Add("cccc", "cc");
        builder.Add("h", "i");
        builder.Add("j", "jj");
        builder.Add("k", "kkk");
        builder.Add("ll", "llll");
        builder.Add("empty", "");
        // BMP (surrogate pair):
        builder.Add(UnicodeUtil.NewString(new int[] { 0x1D122 }, 0, 1), "fclef");
        builder.Add("！", "full-width-exclamation");
        normMap = builder.Build();
    }

    //Disabled it due to huge unalignment with .net missing reset method on TextReader
    //public virtual void TestReaderReset()
    //{
    //    CharFilter cs = new MappingCharFilter(normMap, new System.IO.StringReader("x"));
    //    char[] buf = new char[10];
    //    int len = cs.Read(buf, 0, 10);
    //    AssertEquals(1, len);
    //    AssertEquals('x', buf[0]);
    //    len = cs.Read(buf, 0, 10);
    //    AssertEquals(-1, len);
    //    // rewind
    //    cs.Reset();
    //    len = cs.Read(buf, 0, 10);
    //    AssertEquals(1, len);
    //    AssertEquals('x', buf[0]);
    //}

    public virtual void TestNothingChange()
    {
        CharFilter cs = new MappingCharFilter(normMap, new System.IO.StringReader("x"));
        TokenStream ts = WhitespaceMockTokenizer(cs);
        AssertTokenStreamContents(ts, new string[] { "x" }, new int[] { 0 }, new int[] { 1 }, 1);
    }

    public virtual void Test1to1()
    {
        CharFilter cs = new MappingCharFilter(normMap, new System.IO.StringReader("h"));
        TokenStream ts = WhitespaceMockTokenizer(cs);
        AssertTokenStreamContents(ts, new string[] { "i" }, new int[] { 0 }, new int[] { 1 }, 1);
    }

    public virtual void Test1to2()
    {
        CharFilter cs = new MappingCharFilter(normMap, new System.IO.StringReader("j"));
        TokenStream ts = WhitespaceMockTokenizer(cs);
        AssertTokenStreamContents(ts, new string[] { "jj" }, new int[] { 0 }, new int[] { 1 }, 1);
    }

    public virtual void Test1to3()
    {
        CharFilter cs = new MappingCharFilter(normMap, new System.IO.StringReader("k"));
        TokenStream ts = WhitespaceMockTokenizer(cs);
        AssertTokenStreamContents(ts, new string[] { "kkk" }, new int[] { 0 }, new int[] { 1 }, 1);
    }

    public virtual void Test2to4()
    {
        CharFilter cs = new MappingCharFilter(normMap, new System.IO.StringReader("ll"));
        TokenStream ts = WhitespaceMockTokenizer(cs);
        AssertTokenStreamContents(ts, new string[] { "llll" }, new int[] { 0 }, new int[] { 2 }, 2);
    }

    public virtual void Test2to1()
    {
        CharFilter cs = new MappingCharFilter(normMap, new System.IO.StringReader("aa"));
        TokenStream ts = WhitespaceMockTokenizer(cs);
        AssertTokenStreamContents(ts, new string[] { "a" }, new int[] { 0 }, new int[] { 2 }, 2);
    }

    public virtual void Test3to1()
    {
        CharFilter cs = new MappingCharFilter(normMap, new System.IO.StringReader("bbb"));
        TokenStream ts = WhitespaceMockTokenizer(cs);
        AssertTokenStreamContents(ts, new string[] { "b" }, new int[] { 0 }, new int[] { 3 }, 3);
    }

    public virtual void Test4to2()
    {
        CharFilter cs = new MappingCharFilter(normMap, new System.IO.StringReader("cccc"));
        TokenStream ts = WhitespaceMockTokenizer(cs);
        AssertTokenStreamContents(ts, new string[] { "cc" }, new int[] { 0 }, new int[] { 4 }, 4);
    }

    public virtual void Test5to0()
    {
        CharFilter cs = new MappingCharFilter(normMap, new System.IO.StringReader("empty"));
        TokenStream ts = WhitespaceMockTokenizer(cs);
        AssertTokenStreamContents(ts, new string[0], new int[] { }, new int[] { }, 5);
    }

    public virtual void TestNonBMPChar()
    {
        CharFilter cs = new MappingCharFilter(normMap, new System.IO.StringReader(UnicodeUtil.NewString(new int[] { 0x1D122 }, 0, 1)));
        TokenStream ts = WhitespaceMockTokenizer(cs);
        AssertTokenStreamContents(ts, new string[] { "fclef" }, new int[] { 0 }, new int[] { 2 }, 2);
    }

    public virtual void TestFullWidthChar()
    {
        CharFilter cs = new MappingCharFilter(normMap, new System.IO.StringReader("！"));
        TokenStream ts = WhitespaceMockTokenizer(cs);
        AssertTokenStreamContents(ts, new string[] { "full-width-exclamation" }, new int[] { 0 }, new int[] { 1 }, 1);
    }

    //
    //                1111111111222
    //      01234567890123456789012
    // (in)  h i j k ll cccc bbb aa
    //
    //                1111111111222
    //      01234567890123456789012
    // (out) i i jj kkk llll cc b a
    //
    //    h, 0, 1 =>    i, 0, 1
    //    i, 2, 3 =>    i, 2, 3
    //    j, 4, 5 =>   jj, 4, 5
    //    k, 6, 7 =>  kkk, 6, 7
    //   ll, 8,10 => llll, 8,10
    // cccc,11,15 =>   cc,11,15
    //  bbb,16,19 =>    b,16,19
    //   aa,20,22 =>    a,20,22
    //
    public virtual void TestTokenStream()
    {
        string testString = "h i j k ll cccc bbb aa";
        CharFilter cs = new MappingCharFilter(normMap, new System.IO.StringReader(testString));
        TokenStream ts = WhitespaceMockTokenizer(cs);
        AssertTokenStreamContents(ts, new string[] { "i", "i", "jj", "kkk", "llll", "cc", "b", "a" }, new int[] { 0, 2, 4, 6, 8, 11, 16, 20 }, new int[] { 1, 3, 5, 7, 10, 15, 19, 22 }, testString.Length);
    }

    //
    //
    //        0123456789
    // (in)    aaaa ll h
    // (out-1) aa llll i
    // (out-2) a llllllll i
    //
    // aaaa,0,4 => a,0,4
    //   ll,5,7 => llllllll,5,7
    //    h,8,9 => i,8,9
    public virtual void TestChained()
    {
        string testString = "aaaa ll h";
        CharFilter cs = new MappingCharFilter(normMap, new MappingCharFilter(normMap, new System.IO.StringReader(testString)));
        TokenStream ts = WhitespaceMockTokenizer(cs);
        AssertTokenStreamContents(ts, new string[] { "a", "llllllll", "i" }, new int[] { 0, 5, 8 }, new int[] { 4, 7, 9 }, testString.Length);
    }

    public virtual void TestRandom()
    {
        Analyzer analyzer = new AnonymousAnalyzer(this);
        int numRounds = RANDOM_MULTIPLIER * 1000;
        CheckRandomData(Random(), analyzer, numRounds);
        analyzer.Dispose();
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
            return new MappingCharFilter(this.pclass.normMap, reader);
        }

        private readonly TestMappingCharFilter pclass;
        public AnonymousAnalyzer(TestMappingCharFilter pclass)
        {
            this.pclass = pclass;
        }
    }

    // @Ignore("wrong finalOffset: https://issues.apache.org/jira/browse/LUCENE-3971")
    public virtual void TestFinalOffsetSpecialCase()
    {
        NormalizeCharMap.Builder builder = new NormalizeCharMap.Builder();
        builder.Add("t", "");
        // even though this below rule has no effect, the test passes if you remove it!!
        builder.Add("tmakdbl", "c");
        NormalizeCharMap map = builder.Build();
        Analyzer analyzer = new AnonymousAnalyzer1(map);
        string text = "gzw f quaxot";
        CheckAnalysisConsistency(Random(), analyzer, false, text);
        analyzer.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, tokenizer);
        }

        public override System.IO.TextReader InitReader(string fieldName, System.IO.TextReader reader)
        {
            return new MappingCharFilter(map, reader);
        }

        private readonly NormalizeCharMap map;
        public AnonymousAnalyzer1(NormalizeCharMap map)
        {
            this.map = map;
        }
    }

    // @Ignore("wrong finalOffset: https://issues.apache.org/jira/browse/LUCENE-3971")
    public virtual void TestRandomMaps()
    {
        int numIterations = AtLeast(3);
        for (int i = 0; i < numIterations; i++)
        {
            NormalizeCharMap map = RandomMap();
            Analyzer analyzer = new AnonymousAnalyzer2(map);
            int numRounds = 100;
            CheckRandomData(Random(), analyzer, numRounds);
            analyzer.Dispose();
        }
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, tokenizer);
        }

        public override System.IO.TextReader InitReader(string fieldName, System.IO.TextReader reader)
        {
            return new MappingCharFilter(map, reader);
        }

        private readonly NormalizeCharMap map;
        public AnonymousAnalyzer2(NormalizeCharMap map)
        {
            this.map = map;
        }
    }

    private NormalizeCharMap RandomMap()
    {
        Random random = Random();
        NormalizeCharMap.Builder builder = new NormalizeCharMap.Builder();
        // we can't add duplicate keys, or NormalizeCharMap gets angry
        HashSet<string> keys = new HashSet<string>();
        int num = random.NextInt(5);
        // System.out.println("NormalizeCharMap=");
        for (int i = 0; i < num; i++)
        {
            string key = TestUtil.RandomSimpleString(random);
            if (!keys.Contains(key) && key.Length != 0)
            {
                string value = TestUtil.RandomSimpleString(random);
                builder.Add(key, value);
                keys.Add(key); // System.out.println("mapping: '" + key + "' => '" + value + "'");
            }
        }

        return builder.Build();
    }

    public virtual void TestRandomMaps2()
    {
        Random random = Random();
        int numIterations = AtLeast(3);
        for (int iter = 0; iter < numIterations; iter++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("\nTEST iter=" + iter);
            }

            char endLetter = (char)(TestUtil.NextInt(random, 'b', 'z'));
            Dictionary<string, string> map = new Dictionary<string, string>();
            NormalizeCharMap.Builder builder = new NormalizeCharMap.Builder();
            int numMappings = AtLeast(5);
            if (VERBOSE)
            {
                DummySystem.@out.Println("  mappings:");
            }

            while (map.Count < numMappings)
            {
                string key = TestUtil.RandomSimpleStringRange(random, 'a', endLetter, 7);
                if (key.Length != 0 && !map.ContainsKey(key))
                {
                    string value = TestUtil.RandomSimpleString(random);
                    map.Put(key, value);
                    builder.Add(key, value);
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("    " + key + " -> " + value);
                    }
                }
            }

            NormalizeCharMap charMap = builder.Build();
            if (VERBOSE)
            {
                DummySystem.@out.Println("  test random documents...");
            }

            for (int iter2 = 0; iter2 < 100; iter2++)
            {
                string content = TestUtil.RandomSimpleStringRange(random, 'a', endLetter, AtLeast(1000));
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  content=" + content);
                }

                // Do stupid dog-slow mapping:
                // Output string:
                StringBuilder output = new StringBuilder();
                // Maps output offset to input offset:
                IList<int> inputOffsets = new List<int>();
                int cumDiff = 0;
                int charIdx = 0;
                while (charIdx < content.Length)
                {
                    int matchLen = -1;
                    string matchRepl = null;
                    foreach (KeyValuePair<string, string> ent in map.EntrySet())
                    {
                        string match = ent.GetKey();
                        if (charIdx + match.Length <= content.Length)
                        {
                            int limit = charIdx + match.Length;
                            bool matches = true;
                            for (int charIdx2 = charIdx; charIdx2 < limit; charIdx2++)
                            {
                                if (match.CharAt(charIdx2 - charIdx) != content.CharAt(charIdx2))
                                {
                                    matches = false;
                                    break;
                                }
                            }

                            if (matches)
                            {
                                string repl = ent.GetValue();
                                if (match.Length > matchLen)
                                {
                                    // Greedy: longer match wins
                                    matchLen = match.Length;
                                    matchRepl = repl;
                                }
                            }
                        }
                    }

                    if (matchLen != -1)
                    {
                        // We found a match here!
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("    match=" + content.Substring(charIdx, matchLen) + " @ off=" + charIdx + " repl=" + matchRepl);
                        }

                        output.Append(matchRepl);
                        int minLen = Math.Min(matchLen, matchRepl.Length);
                        // Common part, directly maps back to input
                        // offset:
                        for (int outIdx = 0; outIdx < minLen; outIdx++)
                        {
                            inputOffsets.Add(output.Length - matchRepl.Length + outIdx + cumDiff);
                        }

                        cumDiff += matchLen - matchRepl.Length;
                        charIdx += matchLen;
                        if (matchRepl.Length < matchLen)
                        {
                        }
                        else if (matchRepl.Length > matchLen)
                        {
                            // Replacement string is longer than matched
                            // input: for all the "extra" chars we map
                            // back to a single input offset:
                            for (int outIdx = matchLen; outIdx < matchRepl.Length; outIdx++)
                            {
                                inputOffsets.Add(output.Length + cumDiff - 1);
                            }
                        }
                        else
                        {
                        }

                        if (Asserts.Enabled && !(inputOffsets.Count == output.Length))
                            throw new InvalidOperationException("inputOffsets.size()=" + inputOffsets.Count + " vs output.length()=" + output.Length);
                    }
                    else
                    {
                        inputOffsets.Add(output.Length + cumDiff);
                        output.Append(content.CharAt(charIdx));
                        charIdx++;
                    }
                }

                string expected = output.ToString();
                if (VERBOSE)
                {
                    DummySystem.@out.Print("    expected:");
                    for (int charIdx2 = 0; charIdx2 < expected.Length; charIdx2++)
                    {
                        DummySystem.@out.Print(" " + expected.CharAt(charIdx2) + "/" + inputOffsets[charIdx2]);
                    }

                    DummySystem.@out.Println();
                }

                MappingCharFilter mapFilter = new MappingCharFilter(charMap, new System.IO.StringReader(content));
                StringBuilder actualBuilder = new StringBuilder();
                IList<int> actualInputOffsets = new List<int>();
                // Now consume the actual mapFilter, somewhat randomly:
                while (true)
                {
                    if (random.NextBoolean())
                    {
                        int ch = mapFilter.Read();
                        if (ch == -1)
                        {
                            break;
                        }

                        actualBuilder.Append((char)(ch));
                    }
                    else
                    {
                        char[] buffer = new char[TestUtil.NextInt(random, 1, 100)];
                        int off = buffer.Length == 1 ? 0 : random.NextInt(buffer.Length - 1);
                        int count = mapFilter.Read(buffer, off, buffer.Length - off);
                        if (count == 0)
                        {
                            break;
                        }
                        else
                        {
                            actualBuilder.Append(buffer, off, count);
                        }
                    }

                    if (random.NextInt(10) == 7)
                    {
                        // Map offsets
                        while (actualInputOffsets.Count < actualBuilder.Length)
                        {
                            actualInputOffsets.Add(mapFilter.CorrectOffset(actualInputOffsets.Count));
                        }
                    }
                }

                // Finish mapping offsets
                while (actualInputOffsets.Count < actualBuilder.Length)
                {
                    actualInputOffsets.Add(mapFilter.CorrectOffset(actualInputOffsets.Count));
                }

                string actual = actualBuilder.ToString();
                // Verify:
                AssertEquals(expected, actual);
                AssertEquals(inputOffsets, actualInputOffsets);
            }
        }
    }
}