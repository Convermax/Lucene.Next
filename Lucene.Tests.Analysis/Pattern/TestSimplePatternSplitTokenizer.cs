using Lucene.Analysis;
using Lucene.Analysis.Charfilter;
using Lucene.Analysis.Tokenattributes;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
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
public class TestSimplePatternSplitTokenizer : BaseTokenStreamTestCase
{
    public virtual void TestGreedy()
    {
        Tokenizer t = new SimplePatternSplitTokenizer("(foo)+");
        t.SetReader(new System.IO.StringReader("bar foofoo baz"));
        AssertTokenStreamContents(t, new string[] { "bar ", " baz" }, new int[] { 0, 10 }, new int[] { 4, 14 });
    }

    public virtual void TestBackToBack()
    {
        Tokenizer t = new SimplePatternSplitTokenizer("foo");
        t.SetReader(new System.IO.StringReader("bar foofoo baz"));
        AssertTokenStreamContents(t, new string[] { "bar ", " baz" }, new int[] { 0, 10 }, new int[] { 4, 14 });
    }

    public virtual void TestBigLookahead()
    {
        StringBuilder b = new StringBuilder();
        for (int i = 0; i < 100; i++)
        {
            b.Append('a');
        }

        b.Append('b');
        Tokenizer t = new SimplePatternSplitTokenizer(b.ToString());
        CharTermAttribute termAtt = t.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        b = new StringBuilder();
        for (int i = 0; i < 200; i++)
        {
            b.Append('a');
        }

        t.SetReader(new System.IO.StringReader(b.ToString()));
        t.Reset();
        AssertTrue(t.IncrementToken());
        AssertEquals(b.ToString(), termAtt.ToString());
        AssertFalse(t.IncrementToken());
    }

    public virtual void TestNoTokens()
    {
        Tokenizer t = new SimplePatternSplitTokenizer(".*");
        t.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        string s;
        do
        {
            s = TestUtil.RandomUnicodeString(Random());
        }
        while (s.IsEmpty());
        t.SetReader(new System.IO.StringReader(s));
        t.Reset();
        AssertFalse(t.IncrementToken());
    }

    public virtual void TestEmptyStringPatternNoMatch()
    {
        Tokenizer t = new SimplePatternSplitTokenizer("a*");
        CharTermAttribute termAtt = t.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        t.SetReader(new System.IO.StringReader("bbb"));
        t.Reset();
        AssertTrue(t.IncrementToken());
        AssertEquals("bbb", termAtt.ToString());
        AssertFalse(t.IncrementToken());
    }

    public virtual void TestSplitSingleCharWhitespace()
    {
        Tokenizer t = new SimplePatternSplitTokenizer("[ \t\r\n]");
        t.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        t.SetReader(new System.IO.StringReader("a \tb   c"));
        AssertTokenStreamContents(t, new string[] { "a", "b", "c" }, new int[] { 0, 3, 7 }, new int[] { 1, 4, 8 });
    }

    public virtual void TestSplitMultiCharWhitespace()
    {
        Tokenizer t = new SimplePatternSplitTokenizer("[ \t\r\n]*");
        t.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        t.SetReader(new System.IO.StringReader("a \tb   c"));
        AssertTokenStreamContents(t, new string[] { "a", "b", "c" }, new int[] { 0, 3, 7 }, new int[] { 1, 4, 8 });
    }

    public virtual void TestLeadingNonToken()
    {
        Tokenizer t = new SimplePatternSplitTokenizer("[ \t\r\n]*");
        t.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        t.SetReader(new System.IO.StringReader("    a c"));
        AssertTokenStreamContents(t, new string[] { "a", "c" }, new int[] { 4, 6 }, new int[] { 5, 7 });
    }

    public virtual void TestTrailingNonToken()
    {
        Tokenizer t = new SimplePatternSplitTokenizer("[ \t\r\n]*");
        t.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        t.SetReader(new System.IO.StringReader("a c   "));
        AssertTokenStreamContents(t, new string[] { "a", "c" }, new int[] { 0, 2 }, new int[] { 1, 3 });
    }

    public virtual void TestEmptyStringPatternOneMatch()
    {
        Tokenizer t = new SimplePatternSplitTokenizer("a*");
        t.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        t.SetReader(new System.IO.StringReader("bbab"));
        AssertTokenStreamContents(t, new string[] { "bb", "b" }, new int[] { 0, 3 }, new int[] { 2, 4 });
    }

    public virtual void TestEndOffset()
    {
        Tokenizer t = new SimplePatternSplitTokenizer("a+");
        CharTermAttribute termAtt = t.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        OffsetAttribute offsetAtt = t.GetAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        t.SetReader(new System.IO.StringReader("aaabbb"));
        t.Reset();
        AssertTrue(t.IncrementToken());
        AssertEquals("bbb", termAtt.ToString());
        AssertFalse(t.IncrementToken());
        t.End();
        AssertEquals(6, offsetAtt.EndOffset());
    }

    public virtual void TestFixedToken()
    {
        Tokenizer t = new SimplePatternSplitTokenizer("aaaa");
        t.SetReader(new System.IO.StringReader("aaaaaaaaaaaaaaa"));
        AssertTokenStreamContents(t, new string[] { "aaa" }, new int[] { 12 }, new int[] { 15 });
    }

    public virtual void TestBasic()
    {
        string[][] tests = new[]
        {
            new[]
            {
                "--",
                "aaa--bbb--ccc",
                "aaa bbb ccc"
            },
            new[]
            {
                ":",
                "aaa:bbb:ccc",
                "aaa bbb ccc"
            },
            new[]
            {
                ":",
                "boo:and:foo",
                "boo and foo"
            },
            new[]
            {
                "o",
                "boo:and:foo",
                "b :and:f"
            }
        };
        foreach (string[] test in tests)
        {
            Tokenizer stream = new SimplePatternSplitTokenizer(test[0]);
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
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new SimplePatternSplitTokenizer(a)));
    }

    public virtual void TestOffsetCorrection()
    {
        string INPUT = "G&uuml;nther G&uuml;nther is here";
        // create MappingCharFilter
        NormalizeCharMap.Builder builder = new NormalizeCharMap.Builder();
        builder.Add("&uuml;", "ü");
        NormalizeCharMap normMap = builder.Build();
        CharFilter charStream = new MappingCharFilter(normMap, new System.IO.StringReader(INPUT));
        // create SimplePatternSplitTokenizer
        Tokenizer stream = new SimplePatternSplitTokenizer("Günther");
        stream.SetReader(charStream);
        AssertTokenStreamContents(stream, new string[] { " ", " is here" }, new int[] { 12, 25 }, new int[] { 13, 33 }, INPUT.Length);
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
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new SimplePatternSplitTokenizer("a");
            return new TokenStreamComponents(tokenizer);
        }
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new SimplePatternSplitTokenizer("a");
            return new TokenStreamComponents(tokenizer);
        }
    }

    public virtual void TestEndLookahead()
    {
        Tokenizer t = new SimplePatternSplitTokenizer("(ab)+");
        t.SetReader(new System.IO.StringReader("aba"));
        AssertTokenStreamContents(t, new string[] { "a" }, new int[] { 2 }, new int[] { 3 }, 3);
    }
}