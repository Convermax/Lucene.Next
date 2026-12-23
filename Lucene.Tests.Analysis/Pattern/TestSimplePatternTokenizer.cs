using Lucene.Analysis;
using Lucene.Analysis.Charfilter;
using Lucene.Analysis.Tokenattributes;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Tests.Util.Automaton;
using Lucene.Util;
using Lucene.Util.Automaton;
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
public class TestSimplePatternTokenizer : BaseTokenStreamTestCase
{
    public virtual void TestGreedy()
    {
        Tokenizer t = new SimplePatternTokenizer("(foo)+");
        t.SetReader(new System.IO.StringReader("bar foofoo baz"));
        AssertTokenStreamContents(t, new string[] { "foofoo" }, new int[] { 4 }, new int[] { 10 });
    }

    public virtual void TestBigLookahead()
    {
        StringBuilder b = new StringBuilder();
        for (int i = 0; i < 100; i++)
        {
            b.Append('a');
        }

        b.Append('b');
        Tokenizer t = new SimplePatternTokenizer(b.ToString());
        b = new StringBuilder();
        for (int i = 0; i < 200; i++)
        {
            b.Append('a');
        }

        t.SetReader(new System.IO.StringReader(b.ToString()));
        t.Reset();
        AssertFalse(t.IncrementToken());
    }

    public virtual void TestOneToken()
    {
        Tokenizer t = new SimplePatternTokenizer(".*");
        CharTermAttribute termAtt = t.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        string s;
        do
        {
            s = TestUtil.RandomUnicodeString(Random());
        }
        while (s.IsEmpty());
        t.SetReader(new System.IO.StringReader(s));
        t.Reset();
        AssertTrue(t.IncrementToken());
        AssertEquals(s, termAtt.ToString());
    }

    public virtual void TestEmptyStringPatternNoMatch()
    {
        Tokenizer t = new SimplePatternTokenizer("a*");
        t.SetReader(new System.IO.StringReader("bbb"));
        t.Reset();
        AssertFalse(t.IncrementToken());
    }

    public virtual void TestEmptyStringPatternOneMatch()
    {
        Tokenizer t = new SimplePatternTokenizer("a*");
        CharTermAttribute termAtt = t.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        t.SetReader(new System.IO.StringReader("bbab"));
        t.Reset();
        AssertTrue(t.IncrementToken());
        AssertEquals("a", termAtt.ToString());
        AssertFalse(t.IncrementToken());
    }

    public virtual void TestEndOffset()
    {
        Tokenizer t = new SimplePatternTokenizer("a+");
        CharTermAttribute termAtt = t.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        OffsetAttribute offsetAtt = t.GetAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        t.SetReader(new System.IO.StringReader("aaabbb"));
        t.Reset();
        AssertTrue(t.IncrementToken());
        AssertEquals("aaa", termAtt.ToString());
        AssertFalse(t.IncrementToken());
        t.End();
        AssertEquals(6, offsetAtt.EndOffset());
    }

    public virtual void TestFixedToken()
    {
        Tokenizer t = new SimplePatternTokenizer("aaaa");
        t.SetReader(new System.IO.StringReader("aaaaaaaaaaaaaaa"));
        AssertTokenStreamContents(t, new string[] { "aaaa", "aaaa", "aaaa" }, new int[] { 0, 4, 8 }, new int[] { 4, 8, 12 });
    }

    public virtual void TestBasic()
    {
        // get stuff between "'"
        string qpattern = "\\'([^\\']+)\\'";
        string[][] tests = new[]
        {
            new[]
            {
                ":",
                "boo:and:foo",
                ": :"
            },
            new[]
            {
                qpattern,
                "aaa 'bbb' 'ccc'",
                "'bbb' 'ccc'"
            }
        };
        foreach (string[] test in tests)
        {
            Tokenizer stream = new SimplePatternTokenizer(test[0]);
            stream.SetReader(new System.IO.StringReader(test[1]));
            string @out = TsToString(stream);
            AssertEquals("pattern: " + test[0] + " with input: " + test[1], test[2], @out);
        }
    }

    public virtual void TestNotDeterminized()
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        int start = a.CreateState();
        int mid1 = a.CreateState();
        int mid2 = a.CreateState();
        int end = a.CreateState();
        a.SetAccept(end, true);
        a.AddTransition(start, mid1, 'a', 'z');
        a.AddTransition(start, mid2, 'a', 'z');
        a.AddTransition(mid1, end, 'b');
        a.AddTransition(mid2, end, 'b');
        a.FinishState();
        AssertFalse(a.IsDeterministic());
        Tokenizer t = new SimplePatternTokenizer(a);
        t.SetReader(new System.IO.StringReader("xb ab c"));
        AssertTokenStreamContents(t, new string[] { "xb", "ab" }, new int[] { 0, 3 }, new int[] { 2, 5 });
    }

    public virtual void TestNonDeterministicRegExp()
    {
        AssertFalse(new RegExp("ab|ac").ToAutomaton().IsDeterministic());
        Tokenizer t = new SimplePatternTokenizer("ab|ac");
        t.SetReader(new System.IO.StringReader("ab ac ad"));
        AssertTokenStreamContents(t, new string[] { "ab", "ac" }, new int[] { 0, 3 }, new int[] { 2, 5 });
    }

    public virtual void TestNonDeterministicRegExpGreedy()
    {
        AssertFalse(new RegExp("[a-z]+|[a-z]+\\.[a-z]+").ToAutomaton().IsDeterministic());
        Tokenizer t = new SimplePatternTokenizer("[a-z]+|[a-z]+\\.[a-z]+");
        t.SetReader(new System.IO.StringReader("foo.bar baz"));
        AssertTokenStreamContents(t, new string[] { "foo.bar", "baz" }, new int[] { 0, 8 }, new int[] { 7, 11 });
    }

    public virtual void TestTooComplexToDeterminize()
    {
        string regexp = "(a|b)*a(a|b){20}";
        ExpectThrows<TooComplexToDeterminizeException>(typeof(TooComplexToDeterminizeException), () =>
            Operations.Determinize(new RegExp(regexp).ToAutomaton(), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT));
        string token = "a" + new string('b', 20);
        Tokenizer t = new SimplePatternTokenizer(regexp);
        t.SetReader(new System.IO.StringReader("c " + token + " c"));
        AssertTokenStreamContents(t, new string[] { token }, new int[] { 2 }, new int[] { 23 });
    }

    public virtual void TestRandomNFAMatchesDFA()
    {
        CheckRandomNFAMatchesDFA(Random(), a => new SimplePatternTokenizer(a));
    }

    internal static void CheckRandomNFAMatchesDFA(Random random, Func<Lucene.Util.Automaton.Automaton, Tokenizer> newTokenizer)
    {
        int iters = AtLeast(random, 100);
        for (int iter = 0; iter < iters; iter++)
        {
            Lucene.Util.Automaton.Automaton nfa = new RegExp(AutomatonTestUtil.RandomRegexp(random), RegExp.NONE).ToAutomaton();
            if (nfa.IsDeterministic())
            {
                iter--;
                continue;
            }
            Lucene.Util.Automaton.Automaton dfa;
            AutomatonTestUtil.RandomAcceptedStrings acceptedStrings;
            try
            {
                dfa = Operations.Determinize(nfa, Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
                acceptedStrings = Operations.IsEmpty(dfa) ? null : new AutomatonTestUtil.RandomAcceptedStrings(dfa);
            }
            catch (TooComplexToDeterminizeException)
            {
                iter--;
                continue;
            }
            // reuse the same NFA tokenizer for several inputs, to exercise its lazily built states
            Tokenizer nfaTokenizer = newTokenizer(nfa);
            for (int round = 0; round < 10; round++)
            {
                StringBuilder input = new StringBuilder();
                int pieces = TestUtil.NextInt(random, 1, 5);
                for (int piece = 0; piece < pieces; piece++)
                {
                    input.Append(TestUtil.RandomUnicodeString(random, 3));
                    if (acceptedStrings != null)
                    {
                        int[] codePoints = acceptedStrings.GetRandomAcceptedString(random);
                        input.Append(UnicodeUtil.NewString(codePoints, 0, codePoints.Length));
                    }
                }
                AssertSameTokens(newTokenizer(dfa), nfaTokenizer, input.ToString());
            }
        }
    }

    private static void AssertSameTokens(Tokenizer expected, Tokenizer actual, string input)
    {
        CharTermAttribute termAtt = expected.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        OffsetAttribute offsetAtt = expected.AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        List<string> terms = new List<string>();
        List<int> startOffsets = new List<int>();
        List<int> endOffsets = new List<int>();
        expected.SetReader(new System.IO.StringReader(input));
        expected.Reset();
        while (expected.IncrementToken())
        {
            terms.Add(termAtt.ToString());
            startOffsets.Add(offsetAtt.StartOffset());
            endOffsets.Add(offsetAtt.EndOffset());
        }
        expected.End();
        int finalOffset = offsetAtt.EndOffset();
        expected.Dispose();

        actual.SetReader(new System.IO.StringReader(input));
        AssertTokenStreamContents(
            actual,
            terms.ToArray(),
            startOffsets.ToArray(),
            endOffsets.ToArray(),
            finalOffset);
    }

    public virtual void TestOffsetCorrection()
    {
        string INPUT = "G&uuml;nther G&uuml;nther is here";
        // create MappingCharFilter
        NormalizeCharMap.Builder builder = new NormalizeCharMap.Builder();
        builder.Add("&uuml;", "ü");
        NormalizeCharMap normMap = builder.Build();
        CharFilter charStream = new MappingCharFilter(normMap, new System.IO.StringReader(INPUT));
        // create SimplePatternTokenizer
        Tokenizer stream = new SimplePatternTokenizer("Günther");
        stream.SetReader(charStream);
        AssertTokenStreamContents(stream, new string[] { "Günther", "Günther" }, new int[] { 0, 13 }, new int[] { 12, 25 }, INPUT.Length);
    }

    /// <summary>
    /// TODO: rewrite tests not to use string comparison.
    /// </summary>
    private static string TsToString(TokenStream @in)
    {
        StringBuilder @out = new StringBuilder();
        CharTermAttribute termAtt = @in.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        // extra safety to enforce, that the state is not preserved and also
        // assign bogus values
        @in.ClearAttributes();
        termAtt.SetEmpty().Append("bogusTerm");
        @in.Reset();
        while (@in.IncrementToken())
        {
            if (@out.Length > 0)
            {
                @out.Append(' ');
            }

            @out.Append(termAtt);
            @in.ClearAttributes();
            termAtt.SetEmpty().Append("bogusTerm");
        }

        @in.Dispose();
        return @out.ToString();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer a = new AnonymousAnalyzer();
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
        a.Dispose();
        Analyzer b = new AnonymousAnalyzer1();
        CheckRandomData(Random(), b, 200 * RANDOM_MULTIPLIER);
        b.Dispose();
        AssertFalse(new RegExp("[a-z]+|[a-z]+\\.[a-z]+").ToAutomaton().IsDeterministic());
        Analyzer c = new AnonymousAnalyzer2();
        CheckRandomData(Random(), c, 200 * RANDOM_MULTIPLIER);
        c.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new SimplePatternTokenizer("a");
            return new TokenStreamComponents(tokenizer);
        }
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new SimplePatternTokenizer("a");
            return new TokenStreamComponents(tokenizer);
        }
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new SimplePatternTokenizer("[a-z]+|[a-z]+\\.[a-z]+");
            return new TokenStreamComponents(tokenizer);
        }
    }

    public virtual void TestEndLookahead()
    {
        Tokenizer t = new SimplePatternTokenizer("(ab)+");
        t.SetReader(new System.IO.StringReader("aba"));
        AssertTokenStreamContents(t, new string[] { "ab" }, new int[] { 0 }, new int[] { 2 }, 3);
    }
}