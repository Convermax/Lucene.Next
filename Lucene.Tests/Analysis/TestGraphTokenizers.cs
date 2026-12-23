using static Lucene.Util.Automaton.Operations;
using Lucene.Analysis.Tokenattributes;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util.Automaton;
using Lucene.Util;
using Lucene.Util.Automaton;
using Lucene.Util.Fst;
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

namespace Lucene.Analysis;
public class TestGraphTokenizers : BaseTokenStreamTestCase
{
    public sealed class GraphTokenizer : Tokenizer
    {
        private IList<Token> tokens;
        private int upto;
        private int inputLength;
        private readonly CharTermAttribute termAtt;
        private readonly OffsetAttribute offsetAtt;
        private readonly PositionIncrementAttribute posIncrAtt;
        private readonly PositionLengthAttribute posLengthAtt;

        public GraphTokenizer()
        {
            termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
            posIncrAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
            posLengthAtt = AddAttribute<PositionLengthAttribute>(typeof(PositionLengthAttribute));
        }

        public override void Reset()
        {
            base.Reset();
            tokens = null;
            upto = 0;
        }

        public override bool IncrementToken()
        {
            if (tokens == null)
            {
                FillTokens();
            }

            // System.out.println("graphTokenizer: incr upto=" + upto + " vs " + tokens.size());
            if (upto == tokens.Count)
            {
                // System.out.println("  END @ " + tokens.size());
                return false;
            }

            Token t = tokens[upto++];
            // System.out.println("  return token=" + t);
            ClearAttributes();
            termAtt.Append(t.ToString());
            offsetAtt.SetOffset(t.StartOffset(), t.EndOffset());
            posIncrAtt.SetPositionIncrement(t.GetPositionIncrement());
            posLengthAtt.SetPositionLength(t.GetPositionLength());
            return true;
        }

        public override void End()
        {
            base.End();
            // NOTE: somewhat... hackish, but we need this to
            // satisfy BTSTC:
            int lastOffset;
            if (tokens != null && !tokens.IsEmpty())
            {
                lastOffset = tokens[tokens.Count - 1].EndOffset();
            }
            else
            {
                lastOffset = 0;
            }

            offsetAtt.SetOffset(CorrectOffset(lastOffset), CorrectOffset(inputLength));
        }

        private void FillTokens()
        {
            StringBuilder sb = new StringBuilder();
            char[] buffer = new char[256];
            while (true)
            {
                int count = input.Read(buffer);
                if (count == 0)
                {
                    break;
                }

                sb.Append(buffer, 0, count); // System.out.println("got count=" + count);
            }

            inputLength = sb.Length;
            string[] parts = sb.ToString().Split(" ");
            tokens = new List<Token>();
            int pos = 0;
            int maxPos = -1;
            int offset = 0;
            // System.out.println("again");
            foreach (string part in parts)
            {
                string[] overlapped = part.Split("/");
                bool firstAtPos = true;
                int minPosLength = int.MaxValue;
                foreach (string part2 in overlapped)
                {
                    int colonIndex = part2.IndexOf(':');
                    string token;
                    int posLength;
                    if (colonIndex != -1)
                    {
                        token = part2.Substring(0, colonIndex);
                        posLength = int.Parse(part2.Substring(1 + colonIndex));
                    }
                    else
                    {
                        token = part2;
                        posLength = 1;
                    }

                    maxPos = Math.Max(maxPos, pos + posLength);
                    minPosLength = Math.Min(minPosLength, posLength);
                    Token t = new Token(token, offset, offset + 2 * posLength - 1);
                    t.SetPositionLength(posLength);
                    t.SetPositionIncrement(firstAtPos ? 1 : 0);
                    firstAtPos = false;
                    // System.out.println("  add token=" + t + " startOff=" + t.startOffset() + " endOff=" +
                    // t.endOffset());
                    tokens.Add(t);
                }

                pos += minPosLength;
                offset = 2 * pos;
            }

            if (Asserts.Enabled && !(maxPos <= pos))
                throw new InvalidOperationException("input string mal-formed: posLength>1 tokens hang over the end");
        }
    }

    public virtual void TestMockGraphTokenFilterBasic()
    {
        for (int iter = 0; iter < 10 * RANDOM_MULTIPLIER; iter++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("\nTEST: iter=" + iter);
            }

            // Make new analyzer each time, because MGTF has fixed
            // seed:
            Analyzer a = new AnonymousAnalyzer();
            CheckAnalysisConsistency(Random(), a, false, "a b c d e f g h i j k");
        }
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer t = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            TokenStream t2 = new MockGraphTokenFilter(Random(), t);
            return new TokenStreamComponents(t, t2);
        }
    }

    public virtual void TestMockGraphTokenFilterOnGraphInput()
    {
        for (int iter = 0; iter < 100 * RANDOM_MULTIPLIER; iter++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("\nTEST: iter=" + iter);
            }

            // Make new analyzer each time, because MGTF has fixed
            // seed:
            Analyzer a = new AnonymousAnalyzer1();
            CheckAnalysisConsistency(Random(), a, false, "a/x:3 c/y:2 d e f/z:4 g h i j k");
        }
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer t = new GraphTokenizer();
            TokenStream t2 = new MockGraphTokenFilter(Random(), t);
            return new TokenStreamComponents(t, t2);
        }
    }

    // Just deletes (leaving hole) token 'a':
    private sealed class RemoveATokens : TokenFilter
    {
        private int pendingPosInc;
        private readonly CharTermAttribute termAtt;
        private readonly PositionIncrementAttribute posIncAtt;
        public RemoveATokens(TokenStream @in) : base(@in)
        {
            termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            posIncAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        }

        public override void Reset()
        {
            base.Reset();
            pendingPosInc = 0;
        }

        public override void End()
        {
            base.End();
            posIncAtt.SetPositionIncrement(pendingPosInc + posIncAtt.GetPositionIncrement());
        }

        public override bool IncrementToken()
        {
            while (true)
            {
                bool gotOne = input.IncrementToken();
                if (!gotOne)
                {
                    return false;
                }
                else if (termAtt.ToString().Equals("a"))
                {
                    pendingPosInc += posIncAtt.GetPositionIncrement();
                }
                else
                {
                    posIncAtt.SetPositionIncrement(pendingPosInc + posIncAtt.GetPositionIncrement());
                    pendingPosInc = 0;
                    return true;
                }
            }
        }
    }

    public virtual void TestMockGraphTokenFilterBeforeHoles()
    {
        for (int iter = 0; iter < 100 * RANDOM_MULTIPLIER; iter++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("\nTEST: iter=" + iter);
            }

            // Make new analyzer each time, because MGTF has fixed
            // seed:
            Analyzer a = new AnonymousAnalyzer2();
            Random random = Random();
            CheckAnalysisConsistency(random, a, false, "a b c d e f g h i j k");
            CheckAnalysisConsistency(random, a, false, "x y a b c d e f g h i j k");
            CheckAnalysisConsistency(random, a, false, "a b c d e f g h i j k a");
            CheckAnalysisConsistency(random, a, false, "a b c d e f g h i j k a x y");
        }
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer t = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            TokenStream t2 = new MockGraphTokenFilter(Random(), t);
            TokenStream t3 = new RemoveATokens(t2);
            return new TokenStreamComponents(t, t3);
        }
    }

    public virtual void TestMockGraphTokenFilterAfterHoles()
    {
        for (int iter = 0; iter < 100 * RANDOM_MULTIPLIER; iter++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("\nTEST: iter=" + iter);
            }

            // Make new analyzer each time, because MGTF has fixed
            // seed:
            Analyzer a = new AnonymousAnalyzer3();
            Random random = Random();
            CheckAnalysisConsistency(random, a, false, "a b c d e f g h i j k");
            CheckAnalysisConsistency(random, a, false, "x y a b c d e f g h i j k");
            CheckAnalysisConsistency(random, a, false, "a b c d e f g h i j k a");
            CheckAnalysisConsistency(random, a, false, "a b c d e f g h i j k a x y");
        }
    }

    private sealed class AnonymousAnalyzer3 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer t = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            TokenStream t2 = new RemoveATokens(t);
            TokenStream t3 = new MockGraphTokenFilter(Random(), t2);
            return new TokenStreamComponents(t, t3);
        }
    }

    public virtual void TestMockGraphTokenFilterRandom()
    {
        for (int iter = 0; iter < 3 * RANDOM_MULTIPLIER; iter++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("\nTEST: iter=" + iter);
            }

            // Make new analyzer each time, because MGTF has fixed
            // seed:
            Analyzer a = new AnonymousAnalyzer4();
            Random random = Random();
            CheckRandomData(random, a, 5, AtLeast(100));
        }
    }

    private sealed class AnonymousAnalyzer4 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer t = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            TokenStream t2 = new MockGraphTokenFilter(Random(), t);
            return new TokenStreamComponents(t, t2);
        }
    }

    // Two MockGraphTokenFilters
    public virtual void TestDoubleMockGraphTokenFilterRandom()
    {
        for (int iter = 0; iter < 3 * RANDOM_MULTIPLIER; iter++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("\nTEST: iter=" + iter);
            }

            // Make new analyzer each time, because MGTF has fixed
            // seed:
            Analyzer a = new AnonymousAnalyzer5();
            Random random = Random();
            CheckRandomData(random, a, 5, AtLeast(100));
        }
    }

    private sealed class AnonymousAnalyzer5 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer t = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            TokenStream t1 = new MockGraphTokenFilter(Random(), t);
            TokenStream t2 = new MockGraphTokenFilter(Random(), t1);
            return new TokenStreamComponents(t, t2);
        }
    }

    public virtual void TestMockGraphTokenFilterBeforeHolesRandom()
    {
        for (int iter = 0; iter < 3 * RANDOM_MULTIPLIER; iter++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("\nTEST: iter=" + iter);
            }

            // Make new analyzer each time, because MGTF has fixed
            // seed:
            Analyzer a = new AnonymousAnalyzer6();
            Random random = Random();
            CheckRandomData(random, a, 5, AtLeast(100));
        }
    }

    private sealed class AnonymousAnalyzer6 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer t = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            TokenStream t1 = new MockGraphTokenFilter(Random(), t);
            TokenStream t2 = new MockHoleInjectingTokenFilter(Random(), t1);
            return new TokenStreamComponents(t, t2);
        }
    }

    public virtual void TestMockGraphTokenFilterAfterHolesRandom()
    {
        for (int iter = 0; iter < 3 * RANDOM_MULTIPLIER; iter++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("\nTEST: iter=" + iter);
            }

            // Make new analyzer each time, because MGTF has fixed
            // seed:
            Analyzer a = new AnonymousAnalyzer7();
            Random random = Random();
            CheckRandomData(random, a, 5, AtLeast(100));
        }
    }

    private sealed class AnonymousAnalyzer7 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer t = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            TokenStream t1 = new MockHoleInjectingTokenFilter(Random(), t);
            TokenStream t2 = new MockGraphTokenFilter(Random(), t1);
            return new TokenStreamComponents(t, t2);
        }
    }

    private static Token Token(string term, int posInc, int posLength)
    {
        Token t = new Token(term, 0, 0);
        t.SetPositionIncrement(posInc);
        t.SetPositionLength(posLength);
        return t;
    }

    private static Token Token(string term, int posInc, int posLength, int startOffset, int endOffset)
    {
        Token t = new Token(term, startOffset, endOffset);
        t.SetPositionIncrement(posInc);
        t.SetPositionLength(posLength);
        return t;
    }

    public virtual void TestSingleToken()
    {
        TokenStream ts = new CannedTokenStream(new Token[] { Token("abc", 1, 1) });
        AssertSameLanguage(S2a("abc"), ts);
    }

    public virtual void TestMultipleHoles()
    {
        TokenStream ts = new CannedTokenStream(new Token[] { Token("a", 1, 1), Token("b", 3, 1) });
        AssertSameLanguage(Join(S2a("a"), SEP_A, HOLE_A, SEP_A, HOLE_A, SEP_A, S2a("b")), ts);
    }

    public virtual void TestSynOverMultipleHoles()
    {
        TokenStream ts = new CannedTokenStream(new Token[] { Token("a", 1, 1), Token("x", 0, 3), Token("b", 3, 1) });
        Lucene.Util.Automaton.Automaton a1 = Join(S2a("a"), SEP_A, HOLE_A, SEP_A, HOLE_A, SEP_A, S2a("b"));
        Lucene.Util.Automaton.Automaton a2 = Join(S2a("x"), SEP_A, S2a("b"));
        AssertSameLanguage(Operations.Union(ListUtils.Of(a1, a2)), ts);
    }

    private static readonly Lucene.Util.Automaton.Automaton SEP_A = Automata.MakeChar(TokenStreamToAutomaton.POS_SEP);
    private static readonly Lucene.Util.Automaton.Automaton HOLE_A = Automata.MakeChar(TokenStreamToAutomaton.HOLE);
    private Lucene.Util.Automaton.Automaton Join(params string[] strings)
    {
        IList<Lucene.Util.Automaton.Automaton> @as = new List<Automaton>();
        foreach (string s in strings)
        {
            @as.Add(S2a(s));
            @as.Add(SEP_A);
        }

        @as.Remove(@as.Count - 1);
        return Operations.Concatenate(@as);
    }

    private Lucene.Util.Automaton.Automaton Join(params Lucene.Util.Automaton.Automaton[] @as)
    {
        return Operations.Concatenate(DummyArrays.AsList(@as));
    }

    private Lucene.Util.Automaton.Automaton S2a(string s)
    {
        return Automata.MakeString(s);
    }

    public virtual void TestTwoTokens()
    {
        TokenStream ts = new CannedTokenStream(new Token[] { Token("abc", 1, 1), Token("def", 1, 1) });
        AssertSameLanguage(Join("abc", "def"), ts);
    }

    public virtual void TestHole()
    {
        TokenStream ts = new CannedTokenStream(new Token[] { Token("abc", 1, 1), Token("def", 2, 1) });
        AssertSameLanguage(Join(S2a("abc"), SEP_A, HOLE_A, SEP_A, S2a("def")), ts);
    }

    public virtual void TestOverlappedTokensSausage()
    {
        // Two tokens on top of each other (sausage):
        TokenStream ts = new CannedTokenStream(new Token[] { Token("abc", 1, 1), Token("xyz", 0, 1) });
        Lucene.Util.Automaton.Automaton a1 = S2a("abc");
        Lucene.Util.Automaton.Automaton a2 = S2a("xyz");
        AssertSameLanguage(Operations.Union(ListUtils.Of(a1, a2)), ts);
    }

    public virtual void TestOverlappedTokensLattice()
    {
        TokenStream ts = new CannedTokenStream(new Token[] { Token("abc", 1, 1), Token("xyz", 0, 2), Token("def", 1, 1) });
        Lucene.Util.Automaton.Automaton a1 = S2a("xyz");
        Lucene.Util.Automaton.Automaton a2 = Join("abc", "def");
        AssertSameLanguage(Operations.Union(ListUtils.Of(a1, a2)), ts);
    }

    public virtual void TestSynOverHole()
    {
        TokenStream ts = new CannedTokenStream(new Token[] { Token("a", 1, 1), Token("X", 0, 2), Token("b", 2, 1) });
        Lucene.Util.Automaton.Automaton a1 = Operations.Union(ListUtils.Of(Join(S2a("a"), SEP_A, HOLE_A), S2a("X")));
        Lucene.Util.Automaton.Automaton expected = Operations.Concatenate(ListUtils.Of(a1, Join(SEP_A, S2a("b"))));
        AssertSameLanguage(expected, ts);
    }

    public virtual void TestSynOverHole2()
    {
        TokenStream ts = new CannedTokenStream(new Token[] { Token("xyz", 1, 1), Token("abc", 0, 3), Token("def", 2, 1) });
        Lucene.Util.Automaton.Automaton expected = Operations.Union(ListUtils.Of(Join(S2a("xyz"), SEP_A, HOLE_A, SEP_A, S2a("def")), S2a("abc")));
        AssertSameLanguage(expected, ts);
    }

    public virtual void TestOverlappedTokensLattice2()
    {
        TokenStream ts = new CannedTokenStream(new Token[] { Token("abc", 1, 1), Token("xyz", 0, 3), Token("def", 1, 1), Token("ghi", 1, 1) });
        Lucene.Util.Automaton.Automaton a1 = S2a("xyz");
        Lucene.Util.Automaton.Automaton a2 = Join("abc", "def", "ghi");
        AssertSameLanguage(Operations.Union(ListUtils.Of(a1, a2)), ts);
    }

    public virtual void TestToDot()
    {
        TokenStream ts = new CannedTokenStream(new Token[] { Token("abc", 1, 1, 0, 4) });
        System.IO.StringWriter w = new System.IO.StringWriter();
        new TokenStreamToDot("abcd", ts, w).ToDot();
        AssertTrue(w.ToString().IndexOf("abc / abcd") != -1);
    }

    public virtual void TestStartsWithHole()
    {
        TokenStream ts = new CannedTokenStream(new Token[] { Token("abc", 2, 1) });
        AssertSameLanguage(Join(HOLE_A, SEP_A, S2a("abc")), ts);
    }

    public virtual void TestEndsWithHole()
    {
        TokenStream ts = new CannedTokenStream(1, 0, new Token[] { Token("abc", 2, 1) });
        AssertSameLanguage(Join(HOLE_A, SEP_A, S2a("abc"), SEP_A, HOLE_A), ts);
    }

    public virtual void TestSynHangingOverEnd()
    {
        TokenStream ts = new CannedTokenStream(new Token[] { Token("a", 1, 1), Token("X", 0, 10) });
        AssertSameLanguage(Operations.Union(ListUtils.Of(S2a("a"), S2a("X"))), ts);
    }

    /// <summary>
    /// Returns all paths
    /// </summary>
    private HashSet<string> ToPathStrings(Lucene.Util.Automaton.Automaton a)
    {
        BytesRefBuilder scratchBytesRefBuilder = new BytesRefBuilder();
        HashSet<string> paths = new HashSet<string>();
        foreach (IntsRef ir in AutomatonTestUtil.GetFiniteStringsRecursive(a, -1))
        {
            paths.Add(Util.Fst.Util.ToBytesRef(ir, scratchBytesRefBuilder).Utf8ToString().Replace((char)(TokenStreamToAutomaton.POS_SEP), ' '));
        }

        return paths;
    }

    private void AssertSameLanguage(Lucene.Util.Automaton.Automaton expected, TokenStream ts)
    {
        AssertSameLanguage(expected, new TokenStreamToAutomaton().ToAutomaton(ts));
    }

    private void AssertSameLanguage(Lucene.Util.Automaton.Automaton expected, Lucene.Util.Automaton.Automaton actual)
    {
        Lucene.Util.Automaton.Automaton expectedDet = Operations.Determinize(Operations.RemoveDeadStates(expected), DEFAULT_DETERMINIZE_WORK_LIMIT);
        Lucene.Util.Automaton.Automaton actualDet = Operations.Determinize(Operations.RemoveDeadStates(actual), DEFAULT_DETERMINIZE_WORK_LIMIT);
        if (AutomatonTestUtil.SameLanguage(expectedDet, actualDet) == false)
        {
            HashSet<string> expectedPaths = ToPathStrings(expectedDet);
            HashSet<string> actualPaths = ToPathStrings(actualDet);
            StringBuilder b = new StringBuilder();
            b.Append("expected:\n");
            foreach (string path in expectedPaths)
            {
                b.Append("  ");
                b.Append(path);
                if (actualPaths.Contains(path) == false)
                {
                    b.Append(" [missing!]");
                }

                b.Append('\n');
            }

            b.Append("actual:\n");
            foreach (string path in actualPaths)
            {
                b.Append("  ");
                b.Append(path);
                if (expectedPaths.Contains(path) == false)
                {
                    b.Append(" [unexpected!]");
                }

                b.Append('\n');
            }

            Fail("accepted language is different:\n\n" + b.ToString());
        }
    }

    public virtual void TestTokenStreamGraphWithHoles()
    {
        TokenStream ts = new CannedTokenStream(new Token[] { Token("abc", 1, 1), Token("xyz", 1, 8), Token("def", 1, 1), Token("ghi", 1, 1) });
        AssertSameLanguage(Operations.Union(ListUtils.Of(Join(S2a("abc"), SEP_A, S2a("xyz")), Join(S2a("abc"), SEP_A, HOLE_A, SEP_A, S2a("def"), SEP_A, S2a("ghi")))), ts);
    }
}