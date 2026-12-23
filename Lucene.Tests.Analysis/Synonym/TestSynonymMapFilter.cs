using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Analysis.Tokenattributes;
using Lucene.Index;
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
using Lucene.Analysis.Tokenattributes;

namespace Lucene.Analysis.Synonym;
[Obsolete("Obsolete")]
public class TestSynonymMapFilter : BaseTokenStreamTestCase
{
    private SynonymMap.Builder b;
    private Tokenizer tokensIn;
    private SynonymFilter tokensOut;
    private CharTermAttribute termAtt;
    private PositionIncrementAttribute posIncrAtt;
    private PositionLengthAttribute posLenAtt;
    private OffsetAttribute offsetAtt;
    private void Add(string input, string output, bool keepOrig)
    {
        if (VERBOSE)
        {
            DummySystem.@out.Println("  add input=" + input + " output=" + output + " keepOrig=" + keepOrig);
        }

        CharsRefBuilder inputCharsRef = new CharsRefBuilder();
        SynonymMap.Builder.Join(input.SplitRegex(" +"), inputCharsRef);
        CharsRefBuilder outputCharsRef = new CharsRefBuilder();
        SynonymMap.Builder.Join(output.SplitRegex(" +"), outputCharsRef);
        b.Add(inputCharsRef.Get(), outputCharsRef.Get(), keepOrig);
    }

    // For the output string: separate positions with a space,
    // and separate multiple tokens at each position with a
    // /.  If a token should have end offset != the input
    // token's end offset then add :X to it:
    // TODO: we should probably refactor this guy to use/take analyzer,
    // the tests are a little messy
    private void Verify(string input, string output)
    {
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: verify input=" + input + " expectedOutput=" + output);
        }

        tokensIn.SetReader(new System.IO.StringReader(input));
        tokensOut.Reset();
        string[] expected = output.SplitJava(" ");
        int expectedUpto = 0;
        while (tokensOut.IncrementToken())
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("  incr token=" + termAtt.ToString() + " posIncr=" + posIncrAtt.GetPositionIncrement() + " startOff=" + offsetAtt.StartOffset() + " endOff=" + offsetAtt.EndOffset());
            }

            AssertTrue(expectedUpto < expected.Length);
            int startOffset = offsetAtt.StartOffset();
            int endOffset = offsetAtt.EndOffset();
            string[] expectedAtPos = expected[expectedUpto++].SplitJava("/");
            for (int atPos = 0; atPos < expectedAtPos.Length; atPos++)
            {
                if (atPos > 0)
                {
                    AssertTrue(tokensOut.IncrementToken());
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("  incr token=" + termAtt.ToString() + " posIncr=" + posIncrAtt.GetPositionIncrement() + " startOff=" + offsetAtt.StartOffset() + " endOff=" + offsetAtt.EndOffset());
                    }
                }

                int colonIndex = expectedAtPos[atPos].IndexOf(':');
                int underbarIndex = expectedAtPos[atPos].IndexOf('_');
                string expectedToken;
                int expectedEndOffset;
                int expectedPosLen;
                if (colonIndex != -1)
                {
                    expectedToken = expectedAtPos[atPos].Substring(0, colonIndex);
                    if (underbarIndex != -1)
                    {
                        expectedEndOffset = int.Parse(expectedAtPos[atPos].Substring(1 + colonIndex, underbarIndex - (1 + colonIndex)));
                        expectedPosLen = int.Parse(expectedAtPos[atPos].Substring(1 + underbarIndex));
                    }
                    else
                    {
                        expectedEndOffset = int.Parse(expectedAtPos[atPos].Substring(1 + colonIndex));
                        expectedPosLen = 1;
                    }
                }
                else
                {
                    expectedToken = expectedAtPos[atPos];
                    expectedEndOffset = endOffset;
                    expectedPosLen = 1;
                }

                AssertEquals(expectedToken, termAtt.ToString());
                AssertEquals(atPos == 0 ? 1 : 0, posIncrAtt.GetPositionIncrement());
                // start/end offset of all tokens at same pos should
                // be the same:
                AssertEquals(startOffset, offsetAtt.StartOffset());
                AssertEquals(expectedEndOffset, offsetAtt.EndOffset());
                AssertEquals(expectedPosLen, posLenAtt.GetPositionLength());
            }
        }

        tokensOut.End();
        tokensOut.Dispose();
        if (VERBOSE)
        {
            DummySystem.@out.Println("  incr: END");
        }

        AssertEquals(expectedUpto, expected.Length);
    }

    public virtual void TestDontKeepOrig()
    {
        b = new SynonymMap.Builder(true);
        Add("a b", "foo", false);
        SynonymMap map = b.Build();
        Analyzer analyzer = new AnonymousAnalyzer(map);
        AssertAnalyzesTo(analyzer, "a b c", new string[] { "foo", "c" }, new int[] { 0, 4 }, new int[] { 3, 5 }, null, new int[] { 1, 1 }, new int[] { 1, 1 }, true);
        CheckAnalysisConsistency(Random(), analyzer, false, "a b c");
        analyzer.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.SIMPLE, true);
            return new TokenStreamComponents(tokenizer, new SynonymFilter(tokenizer, map, false));
        }

        private readonly SynonymMap map;
        public AnonymousAnalyzer(SynonymMap map)
        {
            this.map = map;
        }
    }

    public virtual void TestDoKeepOrig()
    {
        b = new SynonymMap.Builder(true);
        Add("a b", "foo", true);
        SynonymMap map = b.Build();
        Analyzer analyzer = new AnonymousAnalyzer1(map);
        AssertAnalyzesTo(analyzer, "a b c", new string[] { "a", "foo", "b", "c" }, new int[] { 0, 0, 2, 4 }, new int[] { 1, 3, 3, 5 }, null, new int[] { 1, 0, 1, 1 }, new int[] { 1, 2, 1, 1 }, true);
        CheckAnalysisConsistency(Random(), analyzer, false, "a b c");
        analyzer.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.SIMPLE, true);
            return new TokenStreamComponents(tokenizer, new SynonymFilter(tokenizer, map, false));
        }

        private readonly SynonymMap map;
        public AnonymousAnalyzer1(SynonymMap map)
        {
            this.map = map;
        }
    }

    public virtual void TestBasic()
    {
        b = new SynonymMap.Builder(true);
        Add("a", "foo", true);
        Add("a b", "bar fee", true);
        Add("b c", "dog collar", true);
        Add("c d", "dog harness holder extras", true);
        Add("m c e", "dog barks loudly", false);
        Add("i j k", "feep", true);
        Add("e f", "foo bar", false);
        Add("e f", "baz bee", false);
        Add("z", "boo", false);
        Add("y", "bee", true);
        tokensIn = new MockTokenizer(MockTokenizer.WHITESPACE, true);
        tokensIn.SetReader(new System.IO.StringReader("a"));
        tokensIn.Reset();
        AssertTrue(tokensIn.IncrementToken());
        AssertFalse(tokensIn.IncrementToken());
        tokensIn.End();
        tokensIn.Dispose();
        tokensOut = new SynonymFilter(tokensIn, b.Build(), true);
        termAtt = tokensOut.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        posIncrAtt = tokensOut.AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        posLenAtt = tokensOut.AddAttribute<PositionLengthAttribute>(typeof(PositionLengthAttribute));
        offsetAtt = tokensOut.AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        Verify("a b c", "a/bar b/fee c");
        // syn output extends beyond input tokens
        Verify("x a b c d", "x a/bar b/fee c/dog d/harness holder extras");
        Verify("a b a", "a/bar b/fee a/foo");
        // outputs that add to one another:
        Verify("c d c d", "c/dog d/harness c/holder/dog d/extras/harness holder extras");
        // two outputs for same input
        Verify("e f", "foo/baz bar/bee");
        // verify multi-word / single-output offsets:
        Verify("g i j k g", "g i/feep:7_3 j k g");
        // mixed keepOrig true/false:
        Verify("a m c e x", "a/foo dog barks loudly x");
        Verify("c d m c e x", "c/dog d/harness holder/dog extras/barks loudly x");
        AssertTrue(tokensOut.GetCaptureCount() > 0);
        // no captureStates when no syns matched
        Verify("p q r s t", "p q r s t");
        AssertEquals(0, tokensOut.GetCaptureCount());
        // no captureStates when only single-input syns, w/ no
        // lookahead needed, matched
        Verify("p q z y t", "p q boo y/bee t");
        AssertEquals(0, tokensOut.GetCaptureCount());
    }

    private string GetRandomString(char start, int alphabetSize, int length)
    {
        if (Asserts.Enabled && !(alphabetSize <= 26))
            throw new InvalidOperationException("alphabetSize<=26");
        char[] s = new char[2 * length];
        for (int charIDX = 0; charIDX < length; charIDX++)
        {
            s[2 * charIDX] = (char)((start + Random().NextInt(alphabetSize)));
            s[2 * charIDX + 1] = ' ';
        }

        return new string (s);
    }

    public class OneSyn
    {
        internal string @in;
        internal IList<string> @out;
        internal bool keepOrig;
    }

    public virtual string SlowSynMatcher(string doc, IList<OneSyn> syns, int maxOutputLength)
    {
        AssertTrue(doc.Length % 2 == 0);
        int numInputs = doc.Length / 2;
        bool[] keepOrigs = new bool[numInputs];
        bool[] hasMatch = new bool[numInputs];
        DummyArrays.Fill(keepOrigs, false);
        string[] outputs = new string[numInputs + maxOutputLength];
        OneSyn[] matches = new OneSyn[numInputs];
        foreach (OneSyn syn in syns)
        {
            int idx = -1;
            while (true)
            {
                idx = doc.IndexOf(syn.@in, 1 + idx);
                if (idx == -1)
                {
                    break;
                }

                AssertTrue(idx % 2 == 0);
                int matchIDX = idx / 2;
                AssertTrue(syn.@in.Length % 2 == 1);
                if (matches[matchIDX] == null)
                {
                    matches[matchIDX] = syn;
                }
                else if (syn.@in.Length > matches[matchIDX].@in.Length)
                {
                    // Greedy conflict resolution: longer match wins:
                    matches[matchIDX] = syn;
                }
                else
                {
                    AssertTrue(syn.@in.Length < matches[matchIDX].@in.Length);
                }
            }
        }

        // Greedy conflict resolution: if syn matches a range of inputs,
        // it prevents other syns from matching that range
        for (int inputIDX = 0; inputIDX < numInputs; inputIDX++)
        {
            OneSyn match = matches[inputIDX];
            if (match != null)
            {
                int synInLength = (1 + match.@in.Length) / 2;
                for (int nextInputIDX = inputIDX + 1; nextInputIDX < numInputs && nextInputIDX < (inputIDX + synInLength); nextInputIDX++)
                {
                    matches[nextInputIDX] = null;
                }
            }
        }

        // Fill overlapping outputs:
        for (int inputIDX = 0; inputIDX < numInputs; inputIDX++)
        {
            OneSyn syn = matches[inputIDX];
            if (syn == null)
            {
                continue;
            }

            for (int idx = 0; idx < (1 + syn.@in.Length) / 2; idx++)
            {
                hasMatch[inputIDX + idx] = true;
                keepOrigs[inputIDX + idx] |= syn.keepOrig;
            }

            foreach (string synOut in syn.@out)
            {
                string[] synOutputs = synOut.SplitJava(" ");
                AssertEquals(synOutputs.Length, (1 + synOut.Length) / 2);
                int matchEnd = inputIDX + synOutputs.Length;
                int synUpto = 0;
                for (int matchIDX = inputIDX; matchIDX < matchEnd; matchIDX++)
                {
                    if (outputs[matchIDX] == null)
                    {
                        outputs[matchIDX] = synOutputs[synUpto++];
                    }
                    else
                    {
                        outputs[matchIDX] = outputs[matchIDX] + "/" + synOutputs[synUpto++];
                    }

                    int endOffset;
                    if (matchIDX < numInputs)
                    {
                        int posLen;
                        if (synOutputs.Length == 1)
                        {
                            // Add full endOffset
                            endOffset = (inputIDX * 2) + syn.@in.Length;
                            posLen = syn.keepOrig ? (1 + syn.@in.Length) / 2 : 1;
                        }
                        else
                        {
                            // Add endOffset matching input token's
                            endOffset = (matchIDX * 2) + 1;
                            posLen = 1;
                        }

                        outputs[matchIDX] = outputs[matchIDX] + ":" + endOffset + "_" + posLen;
                    }
                }
            }
        }

        StringBuilder sb = new StringBuilder();
        string[] inputTokens = doc.SplitJava(" ");
        int limit = inputTokens.Length + maxOutputLength;
        for (int inputIDX = 0; inputIDX < limit; inputIDX++)
        {
            bool posHasOutput = false;
            if (inputIDX >= numInputs && outputs[inputIDX] == null)
            {
                break;
            }

            if (inputIDX < numInputs && (!hasMatch[inputIDX] || keepOrigs[inputIDX]))
            {
                AssertTrue(inputTokens[inputIDX].Length != 0);
                sb.Append(inputTokens[inputIDX]);
                posHasOutput = true;
            }

            if (outputs[inputIDX] != null)
            {
                if (posHasOutput)
                {
                    sb.Append('/');
                }

                sb.Append(outputs[inputIDX]);
            }
            else if (!posHasOutput)
            {
                continue;
            }

            if (inputIDX < limit - 1)
            {
                sb.Append(' ');
            }
        }

        return sb.ToString();
    }

    public virtual void TestRandom()
    {
        int alphabetSize = TestUtil.NextInt(Random(), 2, 7);
        int docLen = AtLeast(3000);
        string document = GetRandomString('a', alphabetSize, docLen);
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: doc=" + document);
        }

        int numSyn = AtLeast(5);
        Dictionary<string, OneSyn> synMap = new Dictionary<string, OneSyn>();
        IList<OneSyn> syns = new List<OneSyn>();
        bool dedup = Random().NextBoolean();
        if (VERBOSE)
        {
            DummySystem.@out.Println("  dedup=" + dedup);
        }

        b = new SynonymMap.Builder(dedup);
        for (int synIDX = 0; synIDX < numSyn; synIDX++)
        {
            string synIn = GetRandomString('a', alphabetSize, TestUtil.NextInt(Random(), 1, 5)).Trim();
            OneSyn? s = synMap.GetValueOrDefaultNullable(synIn);
            if (s == null)
            {
                s = new OneSyn();
                s.@in = synIn;
                syns.Add(s);
                s.@out = new List<string>();
                synMap.Put(synIn, s);
                s.keepOrig = Random().NextBoolean();
            }

            string synOut = GetRandomString('0', 10, TestUtil.NextInt(Random(), 1, 5)).Trim();
            s.@out.Add(synOut);
            Add(synIn, synOut, s.keepOrig);
            if (VERBOSE)
            {
                DummySystem.@out.Println("  syns[" + synIDX + "] = " + s.@in + " -> " + s.@out + " keepOrig=" + s.keepOrig);
            }
        }

        tokensIn = new MockTokenizer(MockTokenizer.WHITESPACE, true);
        tokensIn.SetReader(new System.IO.StringReader("a"));
        tokensIn.Reset();
        AssertTrue(tokensIn.IncrementToken());
        AssertFalse(tokensIn.IncrementToken());
        tokensIn.End();
        tokensIn.Dispose();
        tokensOut = new SynonymFilter(tokensIn, b.Build(), true);
        termAtt = tokensOut.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        posIncrAtt = tokensOut.AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        posLenAtt = tokensOut.AddAttribute<PositionLengthAttribute>(typeof(PositionLengthAttribute));
        offsetAtt = tokensOut.AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        if (dedup)
        {
            PruneDups(syns);
        }

        string expected = SlowSynMatcher(document, syns, 5);
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: expected=" + expected);
        }

        Verify(document, expected);
    }

    private void PruneDups(IList<OneSyn> syns)
    {
        HashSet<string> seen = new HashSet<string>();
        foreach (OneSyn syn in syns)
        {
            int idx = 0;
            while (idx < syn.@out.Count)
            {
                string @out = syn.@out[idx];
                if (!seen.Contains(@out))
                {
                    seen.Add(@out);
                    idx++;
                }
                else
                {
                    syn.@out.Remove(idx);
                }
            }

            seen.Clear();
        }
    }

    private string RandomNonEmptyString()
    {
        while (true)
        {
            string s = TestUtil.RandomUnicodeString(Random()).Trim();
            if (s.Length != 0 && s.IndexOf('\0') == -1)
            {
                return s;
            }
        }
    }

    /// <summary>
    /// simple random test, doesn't verify correctness. does verify it doesnt throw exceptions, or that
    /// the stream doesn't misbehave
    /// </summary>
    public virtual void TestRandom2()
    {
        int numIters = AtLeast(3);
        for (int i = 0; i < numIters; i++)
        {
            b = new SynonymMap.Builder(Random().NextBoolean());
            int numEntries = AtLeast(10);
            for (int j = 0; j < numEntries; j++)
            {
                Add(RandomNonEmptyString(), RandomNonEmptyString(), Random().NextBoolean());
            }

            SynonymMap map = b.Build();
            bool ignoreCase = Random().NextBoolean();
            Analyzer analyzer = new AnonymousAnalyzer2(map, ignoreCase);
            CheckRandomData(Random(), analyzer, 100);
            analyzer.Dispose();
        }
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.SIMPLE, true);
            return new TokenStreamComponents(tokenizer, new SynonymFilter(tokenizer, map, ignoreCase));
        }

        private readonly SynonymMap map;
        private readonly bool ignoreCase;
        public AnonymousAnalyzer2(SynonymMap map, bool ignoreCase)
        {
            this.map = map;
            this.ignoreCase = ignoreCase;
        }
    }

    // NOTE: this is an invalid test... SynFilter today can't
    // properly consume a graph... we can re-enable this once
    // we fix that...
    /*
     // Adds MockGraphTokenFilter before SynFilter:
     public void testRandom2GraphBefore() throws Exception {
     final int numIters = atLeast(10);
     Random random = random();
     for (int i = 0; i < numIters; i++) {
     b = new SynonymMap.Builder(random.nextBoolean());
     final int numEntries = atLeast(10);
     for (int j = 0; j < numEntries; j++) {
     add(randomNonEmptyString(), randomNonEmptyString(), random.nextBoolean());
     }
     final SynonymMap map = b.build();
     final boolean ignoreCase = random.nextBoolean();
     
     final Analyzer analyzer = new Analyzer() {
     @Override
     protected TokenStreamComponents createComponents(String fieldName) {
     Tokenizer tokenizer = new MockTokenizer(reader, MockTokenizer.SIMPLE, true);
     TokenStream graph = new MockGraphTokenFilter(random(), tokenizer);
     return new TokenStreamComponents(tokenizer, new SynonymFilter(graph, map, ignoreCase));
     }
     };
     
     checkRandomData(random, analyzer, 200*RANDOM_MULTIPLIER);
     }
     }
     */
    // Adds MockGraphTokenFilter after SynFilter:
    public virtual void TestRandom2GraphAfter()
    {
        int numIters = AtLeast(3);
        Random random = Random();
        for (int i = 0; i < numIters; i++)
        {
            b = new SynonymMap.Builder(random.NextBoolean());
            int numEntries = AtLeast(10);
            for (int j = 0; j < numEntries; j++)
            {
                Add(RandomNonEmptyString(), RandomNonEmptyString(), random.NextBoolean());
            }

            SynonymMap map = b.Build();
            bool ignoreCase = random.NextBoolean();
            Analyzer analyzer = new AnonymousAnalyzer3(map, ignoreCase);
            CheckRandomData(random, analyzer, 100);
            analyzer.Dispose();
        }
    }

    private sealed class AnonymousAnalyzer3 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.SIMPLE, true);
            TokenStream syns = new SynonymFilter(tokenizer, map, ignoreCase);
            TokenStream graph = new MockGraphTokenFilter(Random(), syns);
            return new TokenStreamComponents(tokenizer, graph);
        }

        private readonly SynonymMap map;
        private readonly bool ignoreCase;
        public AnonymousAnalyzer3(SynonymMap map, bool ignoreCase)
        {
            this.map = map;
            this.ignoreCase = ignoreCase;
        }
    }

    public virtual void TestEmptyTerm()
    {
        Random random = Random();
        int numIters = AtLeast(10);
        for (int i = 0; i < numIters; i++)
        {
            b = new SynonymMap.Builder(random.NextBoolean());
            int numEntries = AtLeast(10);
            for (int j = 0; j < numEntries; j++)
            {
                Add(RandomNonEmptyString(), RandomNonEmptyString(), random.NextBoolean());
            }

            SynonymMap map = b.Build();
            bool ignoreCase = random.NextBoolean();
            Analyzer analyzer = new AnonymousAnalyzer4(map, ignoreCase);
            CheckAnalysisConsistency(random, analyzer, random.NextBoolean(), "");
            analyzer.Dispose();
        }
    }

    private sealed class AnonymousAnalyzer4 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new SynonymFilter(tokenizer, map, ignoreCase));
        }

        private readonly SynonymMap map;
        private readonly bool ignoreCase;
        public AnonymousAnalyzer4(SynonymMap map, bool ignoreCase)
        {
            this.map = map;
            this.ignoreCase = ignoreCase;
        }
    }

    /// <summary>
    /// simple random test like testRandom2, but for larger docs
    /// </summary>
    public virtual void TestRandomHuge()
    {
        Random random = Random();
        int numIters = AtLeast(3);
        for (int i = 0; i < numIters; i++)
        {
            b = new SynonymMap.Builder(random.NextBoolean());
            int numEntries = AtLeast(10);
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: iter=" + i + " numEntries=" + numEntries);
            }

            for (int j = 0; j < numEntries; j++)
            {
                Add(RandomNonEmptyString(), RandomNonEmptyString(), random.NextBoolean());
            }

            SynonymMap map = b.Build();
            bool ignoreCase = random.NextBoolean();
            Analyzer analyzer = new AnonymousAnalyzer5(map, ignoreCase);
            CheckRandomData(random, analyzer, 100, 1024);
            analyzer.Dispose();
        }
    }

    private sealed class AnonymousAnalyzer5 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.SIMPLE, true, IndexWriter.MAX_TERM_LENGTH / 2);
            return new TokenStreamComponents(tokenizer, new SynonymFilter(tokenizer, map, ignoreCase));
        }

        private readonly SynonymMap map;
        private readonly bool ignoreCase;
        public AnonymousAnalyzer5(SynonymMap map, bool ignoreCase)
        {
            this.map = map;
            this.ignoreCase = ignoreCase;
        }
    }

    // LUCENE-3375
    public virtual void TestVanishingTerms()
    {
        string testFile = "aaa => aaaa1 aaaa2 aaaa3\n" + "bbb => bbbb1 bbbb2\n";
        Analyzer synAnalyzer = new MockAnalyzer(Random());
        SolrSynonymParser parser = new SolrSynonymParser(true, true, synAnalyzer);
        parser.Parse(new System.IO.StringReader(testFile));
        SynonymMap map = parser.Build();
        synAnalyzer.Dispose();
        Analyzer analyzer = new AnonymousAnalyzer6(map);
        // where did my pot go?!
        AssertAnalyzesTo(analyzer, "xyzzy bbb pot of gold", new string[] { "xyzzy", "bbbb1", "pot", "bbbb2", "of", "gold" });
        // this one nukes 'pot' and 'of'
        // xyzzy aaa pot of gold -> xyzzy aaaa1 aaaa2 aaaa3 gold
        AssertAnalyzesTo(analyzer, "xyzzy aaa pot of gold", new string[] { "xyzzy", "aaaa1", "pot", "aaaa2", "of", "aaaa3", "gold" });
        analyzer.Dispose();
    }

    private sealed class AnonymousAnalyzer6 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, true);
            return new TokenStreamComponents(tokenizer, new SynonymFilter(tokenizer, map, true));
        }

        private readonly SynonymMap map;
        public AnonymousAnalyzer6(SynonymMap map)
        {
            this.map = map;
        }
    }

    public virtual void TestBasic2()
    {
        b = new SynonymMap.Builder(true);
        bool keepOrig = false;
        Add("aaa", "aaaa1 aaaa2 aaaa3", keepOrig);
        Add("bbb", "bbbb1 bbbb2", keepOrig);
        tokensIn = new MockTokenizer(MockTokenizer.WHITESPACE, true);
        tokensIn.SetReader(new System.IO.StringReader("a"));
        tokensIn.Reset();
        AssertTrue(tokensIn.IncrementToken());
        AssertFalse(tokensIn.IncrementToken());
        tokensIn.End();
        tokensIn.Dispose();
        tokensOut = new SynonymFilter(tokensIn, b.Build(), true);
        termAtt = tokensOut.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        posIncrAtt = tokensOut.AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        posLenAtt = tokensOut.AddAttribute<PositionLengthAttribute>(typeof(PositionLengthAttribute));
        offsetAtt = tokensOut.AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        if (keepOrig)
        {
            Verify("xyzzy bbb pot of gold", "xyzzy bbb/bbbb1 pot/bbbb2 of gold");
            Verify("xyzzy aaa pot of gold", "xyzzy aaa/aaaa1 pot/aaaa2 of/aaaa3 gold");
        }
        else
        {
            Verify("xyzzy bbb pot of gold", "xyzzy bbbb1 pot/bbbb2 of gold");
            Verify("xyzzy aaa pot of gold", "xyzzy aaaa1 pot/aaaa2 of/aaaa3 gold");
        }
    }

    public virtual void TestMatching()
    {
        b = new SynonymMap.Builder(true);
        bool keepOrig = false;
        Add("a b", "ab", keepOrig);
        Add("a c", "ac", keepOrig);
        Add("a", "aa", keepOrig);
        Add("b", "bb", keepOrig);
        Add("z x c v", "zxcv", keepOrig);
        Add("x c", "xc", keepOrig);
        SynonymMap map = b.Build();
        Analyzer a = new AnonymousAnalyzer7(map);
        CheckOneTerm(a, "$", "$");
        CheckOneTerm(a, "a", "aa");
        CheckOneTerm(a, "b", "bb");
        AssertAnalyzesTo(a, "a $", new string[] { "aa", "$" }, new int[] { 1, 1 });
        AssertAnalyzesTo(a, "$ a", new string[] { "$", "aa" }, new int[] { 1, 1 });
        AssertAnalyzesTo(a, "a a", new string[] { "aa", "aa" }, new int[] { 1, 1 });
        AssertAnalyzesTo(a, "z x c v", new string[] { "zxcv" }, new int[] { 1 });
        AssertAnalyzesTo(a, "z x c $", new string[] { "z", "xc", "$" }, new int[] { 1, 1, 1 });
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer7 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new SynonymFilter(tokenizer, map, true));
        }

        private readonly SynonymMap map;
        public AnonymousAnalyzer7(SynonymMap map)
        {
            this.map = map;
        }
    }

    public virtual void TestRepeatsOff()
    {
        b = new SynonymMap.Builder(true);
        bool keepOrig = false;
        Add("a b", "ab", keepOrig);
        Add("a b", "ab", keepOrig);
        Add("a b", "ab", keepOrig);
        SynonymMap map = b.Build();
        Analyzer a = new AnonymousAnalyzer8(map);
        AssertAnalyzesTo(a, "a b", new string[] { "ab" }, new int[] { 1 });
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer8 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new SynonymFilter(tokenizer, map, true));
        }

        private readonly SynonymMap map;
        public AnonymousAnalyzer8(SynonymMap map)
        {
            this.map = map;
        }
    }

    public virtual void TestRepeatsOn()
    {
        b = new SynonymMap.Builder(false);
        bool keepOrig = false;
        Add("a b", "ab", keepOrig);
        Add("a b", "ab", keepOrig);
        Add("a b", "ab", keepOrig);
        SynonymMap map = b.Build();
        Analyzer a = new AnonymousAnalyzer9(map);
        AssertAnalyzesTo(a, "a b", new string[] { "ab", "ab", "ab" }, new int[] { 1, 0, 0 });
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer9 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new SynonymFilter(tokenizer, map, true));
        }

        private readonly SynonymMap map;
        public AnonymousAnalyzer9(SynonymMap map)
        {
            this.map = map;
        }
    }

    public virtual void TestRecursion()
    {
        b = new SynonymMap.Builder(true);
        bool keepOrig = false;
        Add("zoo", "zoo", keepOrig);
        SynonymMap map = b.Build();
        Analyzer a = new AnonymousAnalyzer10(map);
        AssertAnalyzesTo(a, "zoo zoo $ zoo", new string[] { "zoo", "zoo", "$", "zoo" }, new int[] { 1, 1, 1, 1 });
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer10 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new SynonymFilter(tokenizer, map, true));
        }

        private readonly SynonymMap map;
        public AnonymousAnalyzer10(SynonymMap map)
        {
            this.map = map;
        }
    }

    public virtual void TestRecursion2()
    {
        b = new SynonymMap.Builder(true);
        bool keepOrig = false;
        Add("zoo", "zoo", keepOrig);
        Add("zoo", "zoo zoo", keepOrig);
        SynonymMap map = b.Build();
        Analyzer a = new AnonymousAnalyzer11(map);
        // verify("zoo zoo $ zoo", "zoo/zoo zoo/zoo/zoo $/zoo zoo/zoo zoo");
        AssertAnalyzesTo(a, "zoo zoo $ zoo", new string[] { "zoo", "zoo", "zoo", "zoo", "zoo", "$", "zoo", "zoo", "zoo", "zoo" }, new int[] { 1, 0, 1, 0, 0, 1, 0, 1, 0, 1 });
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer11 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new SynonymFilter(tokenizer, map, true));
        }

        private readonly SynonymMap map;
        public AnonymousAnalyzer11(SynonymMap map)
        {
            this.map = map;
        }
    }

    public virtual void TestOutputHangsOffEnd()
    {
        b = new SynonymMap.Builder(true);
        bool keepOrig = false;
        // b hangs off the end (no input token under it):
        Add("a", "a b", keepOrig);
        tokensIn = new MockTokenizer(MockTokenizer.WHITESPACE, true);
        tokensIn.SetReader(new System.IO.StringReader("a"));
        tokensIn.Reset();
        AssertTrue(tokensIn.IncrementToken());
        AssertFalse(tokensIn.IncrementToken());
        tokensIn.End();
        tokensIn.Dispose();
        tokensOut = new SynonymFilter(tokensIn, b.Build(), true);
        termAtt = tokensOut.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        posIncrAtt = tokensOut.AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        offsetAtt = tokensOut.AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        posLenAtt = tokensOut.AddAttribute<PositionLengthAttribute>(typeof(PositionLengthAttribute));
        // Make sure endOffset inherits from previous input token:
        Verify("a", "a b:1");
    }

    public virtual void TestIncludeOrig()
    {
        b = new SynonymMap.Builder(true);
        bool keepOrig = true;
        Add("a b", "ab", keepOrig);
        Add("a c", "ac", keepOrig);
        Add("a", "aa", keepOrig);
        Add("b", "bb", keepOrig);
        Add("z x c v", "zxcv", keepOrig);
        Add("x c", "xc", keepOrig);
        SynonymMap map = b.Build();
        Analyzer a = new AnonymousAnalyzer12(map);
        AssertAnalyzesTo(a, "$", new string[] { "$" }, new int[] { 1 });
        AssertAnalyzesTo(a, "a", new string[] { "a", "aa" }, new int[] { 1, 0 });
        AssertAnalyzesTo(a, "a", new string[] { "a", "aa" }, new int[] { 1, 0 });
        AssertAnalyzesTo(a, "$ a", new string[] { "$", "a", "aa" }, new int[] { 1, 1, 0 });
        AssertAnalyzesTo(a, "a $", new string[] { "a", "aa", "$" }, new int[] { 1, 0, 1 });
        AssertAnalyzesTo(a, "$ a !", new string[] { "$", "a", "aa", "!" }, new int[] { 1, 1, 0, 1 });
        AssertAnalyzesTo(a, "a a", new string[] { "a", "aa", "a", "aa" }, new int[] { 1, 0, 1, 0 });
        AssertAnalyzesTo(a, "b", new string[] { "b", "bb" }, new int[] { 1, 0 });
        AssertAnalyzesTo(a, "z x c v", new string[] { "z", "zxcv", "x", "c", "v" }, new int[] { 1, 0, 1, 1, 1 });
        AssertAnalyzesTo(a, "z x c $", new string[] { "z", "x", "xc", "c", "$" }, new int[] { 1, 1, 0, 1, 1 });
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer12 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new SynonymFilter(tokenizer, map, true));
        }

        private readonly SynonymMap map;
        public AnonymousAnalyzer12(SynonymMap map)
        {
            this.map = map;
        }
    }

    public virtual void TestRecursion3()
    {
        b = new SynonymMap.Builder(true);
        bool keepOrig = true;
        Add("zoo zoo", "zoo", keepOrig);
        SynonymMap map = b.Build();
        Analyzer a = new AnonymousAnalyzer13(map);
        AssertAnalyzesTo(a, "zoo zoo $ zoo", new string[] { "zoo", "zoo", "zoo", "$", "zoo" }, new int[] { 1, 0, 1, 1, 1 });
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer13 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new SynonymFilter(tokenizer, map, true));
        }

        private readonly SynonymMap map;
        public AnonymousAnalyzer13(SynonymMap map)
        {
            this.map = map;
        }
    }

    public virtual void TestRecursion4()
    {
        b = new SynonymMap.Builder(true);
        bool keepOrig = true;
        Add("zoo zoo", "zoo", keepOrig);
        Add("zoo", "zoo zoo", keepOrig);
        SynonymMap map = b.Build();
        Analyzer a = new AnonymousAnalyzer14(map);
        AssertAnalyzesTo(a, "zoo zoo $ zoo", new string[] { "zoo", "zoo", "zoo", "$", "zoo", "zoo", "zoo" }, new int[] { 1, 0, 1, 1, 1, 0, 1 });
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer14 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new SynonymFilter(tokenizer, map, true));
        }

        private readonly SynonymMap map;
        public AnonymousAnalyzer14(SynonymMap map)
        {
            this.map = map;
        }
    }

    public virtual void TestMultiwordOffsets()
    {
        b = new SynonymMap.Builder(true);
        bool keepOrig = true;
        Add("national hockey league", "nhl", keepOrig);
        SynonymMap map = b.Build();
        Analyzer a = new AnonymousAnalyzer15(map);
        AssertAnalyzesTo(a, "national hockey league", new string[] { "national", "nhl", "hockey", "league" }, new int[] { 0, 0, 9, 16 }, new int[] { 8, 22, 15, 22 }, new int[] { 1, 0, 1, 1 });
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer15 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new SynonymFilter(tokenizer, map, true));
        }

        private readonly SynonymMap map;
        public AnonymousAnalyzer15(SynonymMap map)
        {
            this.map = map;
        }
    }

    public virtual void TestEmpty()
    {
        Tokenizer tokenizer = new MockTokenizer();
        tokenizer.SetReader(new System.IO.StringReader("aa bb"));
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new SynonymFilter(tokenizer, new SynonymMap.Builder(true).Build(), true);
        }));
        AssertEquals("fst must be non-null", expected.GetMessage());
    }
}