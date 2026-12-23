using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Analysis.Tokenattributes;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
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
using Lucene.Analysis.Tokenattributes;

namespace Lucene.Analysis.Synonym;
public class TestSynonymGraphFilter : BaseTokenStreamTestCase
{
    /// <summary>
    /// Set as a side effect by {@link #getAnalyzer} and {@link #getFlattenAnalyzer}.
    /// </summary>
    private SynonymGraphFilter synFilter;
    private FlattenGraphFilter flattenFilter;
    public virtual void TestBasicKeepOrigOneOutput()
    {
        SynonymMap.Builder b = new SynonymMap.Builder();
        Add(b, "a b", "x", true);
        Analyzer a = GetAnalyzer(b, true);
        AssertAnalyzesTo(a, "c a b", new string[] { "c", "x", "a", "b" }, new int[] { 0, 2, 2, 4 }, new int[] { 1, 5, 3, 5 }, new string[] { "word", "SYNONYM", "word", "word" }, new int[] { 1, 1, 0, 1 }, new int[] { 1, 2, 1, 1 });
        a.Dispose();
    }

    public virtual void TestMixedKeepOrig()
    {
        SynonymMap.Builder b = new SynonymMap.Builder();
        Add(b, "a b", "x", true);
        Add(b, "e f", "y", false);
        Analyzer a = GetAnalyzer(b, true);
        AssertAnalyzesTo(a, "c a b c e f g", new string[] { "c", "x", "a", "b", "c", "y", "g" }, new int[] { 0, 2, 2, 4, 6, 8, 12 }, new int[] { 1, 5, 3, 5, 7, 11, 13 }, new string[] { "word", "SYNONYM", "word", "word", "word", "SYNONYM", "word" }, new int[] { 1, 1, 0, 1, 1, 1, 1 }, new int[] { 1, 2, 1, 1, 1, 1, 1 });
        a.Dispose();
    }

    public virtual void TestNoParseAfterBuffer()
    {
        SynonymMap.Builder b = new SynonymMap.Builder();
        Add(b, "b a", "x", true);
        Analyzer a = GetAnalyzer(b, true);
        AssertAnalyzesTo(a, "b b b", new string[] { "b", "b", "b" }, new int[] { 0, 2, 4 }, new int[] { 1, 3, 5 }, new string[] { "word", "word", "word" }, new int[] { 1, 1, 1 }, new int[] { 1, 1, 1 });
        a.Dispose();
    }

    public virtual void TestOneInputMultipleOutputKeepOrig()
    {
        SynonymMap.Builder b = new SynonymMap.Builder();
        Add(b, "a b", "x", true);
        Add(b, "a b", "y", true);
        Analyzer a = GetAnalyzer(b, true);
        AssertAnalyzesTo(a, "c a b c", new string[] { "c", "x", "y", "a", "b", "c" }, new int[] { 0, 2, 2, 2, 4, 6 }, new int[] { 1, 5, 5, 3, 5, 7 }, new string[] { "word", "SYNONYM", "SYNONYM", "word", "word", "word" }, new int[] { 1, 1, 0, 0, 1, 1, 1, 1 }, new int[] { 1, 2, 2, 1, 1, 1, 1, 1 });
        a.Dispose();
    }

    /// <summary>
    /// Verify type of token and positionLength after analyzer.
    /// </summary>
    public virtual void TestPositionLengthAndTypeSimple()
    {
        string testFile = "spider man, spiderman";
        Analyzer analyzer = SolrSynsToAnalyzer(testFile);
        AssertAnalyzesToPositions(analyzer, "spider man", new string[] { "spiderman", "spider", "man" }, new string[] { "SYNONYM", "word", "word" }, new int[] { 1, 0, 1 }, new int[] { 2, 1, 1 });
    }

    /// <summary>
    /// parse a syn file with some escaped syntax chars
    /// </summary>
    public virtual void TestEscapedStuff()
    {
        string testFile = "a\\=>a => b\\=>b\n" + "a\\,a => b\\,b";
        Analyzer analyzer = SolrSynsToAnalyzer(testFile);
        AssertAnalyzesTo(analyzer, "ball", new string[] { "ball" }, new int[] { 1 });
        AssertAnalyzesTo(analyzer, "a=>a", new string[] { "b=>b" }, new int[] { 1 });
        AssertAnalyzesTo(analyzer, "a,a", new string[] { "b,b" }, new int[] { 1 });
        analyzer.Dispose();
    }

    /// <summary>
    /// parse a syn file with bad syntax
    /// </summary>
    public virtual void TestInvalidAnalyzesToNothingOutput()
    {
        string testFile = "a => 1";
        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.SIMPLE, false);
        SolrSynonymParser parser = new SolrSynonymParser(true, true, analyzer);
        ExpectThrows<ParseException>(typeof(ParseException), (() => parser.Parse(new System.IO.StringReader(testFile))));
        analyzer.Dispose();
    }

    /// <summary>
    /// parse a syn file with bad syntax
    /// </summary>
    public virtual void TestInvalidDoubleMap()
    {
        string testFile = "a => b => c";
        Analyzer analyzer = new MockAnalyzer(Random());
        SolrSynonymParser parser = new SolrSynonymParser(true, true, analyzer);
        ExpectThrows<ParseException>(typeof(ParseException), (() => parser.Parse(new System.IO.StringReader(testFile))));
        analyzer.Dispose();
    }

    /// <summary>
    /// Tests some simple examples from the solr wiki
    /// </summary>
    public virtual void TestSimple()
    {
        string testFile = "i-pod, ipod, ipoooood\n" + "foo => foo bar\n" + "foo => baz\n" + "this test, that testing";
        Analyzer analyzer = SolrSynsToAnalyzer(testFile);
        AssertAnalyzesTo(analyzer, "ball", new string[] { "ball" }, new int[] { 1 });
        AssertAnalyzesTo(analyzer, "i-pod", new string[] { "ipod", "ipoooood", "i-pod" }, new int[] { 1, 0, 0 });
        AssertAnalyzesTo(analyzer, "foo", new string[] { "foo", "baz", "bar" }, new int[] { 1, 0, 1 });
        AssertAnalyzesTo(analyzer, "this test", new string[] { "that", "this", "testing", "test" }, new int[] { 1, 0, 1, 0 });
        analyzer.Dispose();
    }

    public virtual void TestBufferLength()
    {
        string testFile = "c => 8 2 5 6 7\n" + "f c e d f, 1\n" + "c g a f d, 6 5 5\n" + "e c => 4\n" + "g => 5\n" + "a g b f e => 5 0 7 7\n" + "b => 1";
        Analyzer analyzer = SolrSynsToAnalyzer(testFile);
        string doc = "b c g a f b d";
        string[] expected = new string[]
        {
            "1",
            "8",
            "2",
            "5",
            "6",
            "7",
            "5",
            "a",
            "f",
            "1",
            "d"
        };
        AssertAnalyzesTo(analyzer, doc, expected);
    }

    private Analyzer SolrSynsToAnalyzer(string syns)
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        SolrSynonymParser parser = new SolrSynonymParser(true, true, analyzer);
        parser.Parse(new System.IO.StringReader(syns));
        analyzer.Dispose();
        return GetFlattenAnalyzer(parser, true);
    }

    public virtual void TestMoreThanOneLookAhead()
    {
        SynonymMap.Builder b = new SynonymMap.Builder();
        Add(b, "a b c d", "x", true);
        Analyzer a = GetAnalyzer(b, true);
        AssertAnalyzesTo(a, "a b c e", new string[] { "a", "b", "c", "e" }, new int[] { 0, 2, 4, 6 }, new int[] { 1, 3, 5, 7 }, new string[] { "word", "word", "word", "word" }, new int[] { 1, 1, 1, 1 }, new int[] { 1, 1, 1, 1 });
        a.Dispose();
    }

    public virtual void TestLookaheadAfterParse()
    {
        SynonymMap.Builder b = new SynonymMap.Builder();
        Add(b, "b b", "x", true);
        Add(b, "b", "y", true);
        Analyzer a = GetAnalyzer(b, true);
        AssertAnalyzesTo(a, "b a b b", new string[] { "y", "b", "a", "x", "b", "b" }, new int[] { 0, 0, 2, 4, 4, 6 }, new int[] { 1, 1, 3, 7, 5, 7 }, null, new int[] { 1, 0, 1, 1, 0, 1 }, new int[] { 1, 1, 1, 2, 1, 1 }, true);
    }

    public virtual void TestLookaheadSecondParse()
    {
        SynonymMap.Builder b = new SynonymMap.Builder();
        Add(b, "b b b", "x", true);
        Add(b, "b", "y", true);
        Analyzer a = GetAnalyzer(b, true);
        AssertAnalyzesTo(a, "b b", new string[] { "y", "b", "y", "b" }, new int[] { 0, 0, 2, 2 }, new int[] { 1, 1, 3, 3 }, null, new int[] { 1, 0, 1, 0 }, new int[] { 1, 1, 1, 1 }, true);
    }

    public virtual void TestOneInputMultipleOutputNoKeepOrig()
    {
        SynonymMap.Builder b = new SynonymMap.Builder();
        Add(b, "a b", "x", false);
        Add(b, "a b", "y", false);
        Analyzer a = GetAnalyzer(b, true);
        AssertAnalyzesTo(a, "c a b c", new string[] { "c", "x", "y", "c" }, new int[] { 0, 2, 2, 6 }, new int[] { 1, 5, 5, 7 }, new string[] { "word", "SYNONYM", "SYNONYM", "word" }, new int[] { 1, 1, 0, 1 }, new int[] { 1, 1, 1, 1 });
        a.Dispose();
    }

    public virtual void TestOneInputMultipleOutputMixedKeepOrig()
    {
        SynonymMap.Builder b = new SynonymMap.Builder();
        Add(b, "a b", "x", true);
        Add(b, "a b", "y", false);
        Analyzer a = GetAnalyzer(b, true);
        AssertAnalyzesTo(a, "c a b c", new string[] { "c", "x", "y", "a", "b", "c" }, new int[] { 0, 2, 2, 2, 4, 6 }, new int[] { 1, 5, 5, 3, 5, 7 }, new string[] { "word", "SYNONYM", "SYNONYM", "word", "word", "word" }, new int[] { 1, 1, 0, 0, 1, 1, 1, 1 }, new int[] { 1, 2, 2, 1, 1, 1, 1, 1 });
        a.Dispose();
    }

    public virtual void TestSynAtEnd()
    {
        SynonymMap.Builder b = new SynonymMap.Builder();
        Add(b, "a b", "x", true);
        Analyzer a = GetAnalyzer(b, true);
        AssertAnalyzesTo(a, "c d e a b", new string[] { "c", "d", "e", "x", "a", "b" }, new int[] { 0, 2, 4, 6, 6, 8 }, new int[] { 1, 3, 5, 9, 7, 9 }, new string[] { "word", "word", "word", "SYNONYM", "word", "word" }, new int[] { 1, 1, 1, 1, 0, 1 }, new int[] { 1, 1, 1, 2, 1, 1 });
        a.Dispose();
    }

    public virtual void TestTwoSynsInARow()
    {
        SynonymMap.Builder b = new SynonymMap.Builder();
        Add(b, "a", "x", false);
        Analyzer a = GetAnalyzer(b, true);
        AssertAnalyzesTo(a, "c a a b", new string[] { "c", "x", "x", "b" }, new int[] { 0, 2, 4, 6 }, new int[] { 1, 3, 5, 7 }, new string[] { "word", "SYNONYM", "SYNONYM", "word" }, new int[] { 1, 1, 1, 1 }, new int[] { 1, 1, 1, 1 });
        a.Dispose();
    }

    public virtual void TestBasicKeepOrigTwoOutputs()
    {
        SynonymMap.Builder b = new SynonymMap.Builder();
        Add(b, "a b", "x y", true);
        Add(b, "a b", "m n o", true);
        Analyzer a = GetAnalyzer(b, true);
        AssertAnalyzesTo(a, "c a b d", new string[] { "c", "x", "m", "a", "y", "n", "o", "b", "d" }, new int[] { 0, 2, 2, 2, 2, 2, 2, 4, 6 }, new int[] { 1, 5, 5, 3, 5, 5, 5, 5, 7 }, new string[] { "word", "SYNONYM", "SYNONYM", "word", "SYNONYM", "SYNONYM", "SYNONYM", "word", "word" }, new int[] { 1, 1, 0, 0, 1, 1, 1, 1, 1 }, new int[] { 1, 1, 2, 4, 4, 1, 2, 1, 1 });
        a.Dispose();
    }

    public virtual void TestNoCaptureIfNoMatch()
    {
        SynonymMap.Builder b = new SynonymMap.Builder();
        Add(b, "a b", "x y", true);
        Analyzer a = GetAnalyzer(b, true);
        AssertAnalyzesTo(a, "c d d", new string[] { "c", "d", "d" }, new int[] { 0, 2, 4 }, new int[] { 1, 3, 5 }, new string[] { "word", "word", "word" }, new int[] { 1, 1, 1 }, new int[] { 1, 1, 1 });
        AssertEquals(0, synFilter.GetCaptureCount());
        a.Dispose();
    }

    public virtual void TestBasicNotKeepOrigOneOutput()
    {
        SynonymMap.Builder b = new SynonymMap.Builder();
        Add(b, "a b", "x", false);
        Analyzer a = GetAnalyzer(b, true);
        AssertAnalyzesTo(a, "c a b", new string[] { "c", "x" }, new int[] { 0, 2 }, new int[] { 1, 5 }, new string[] { "word", "SYNONYM" }, new int[] { 1, 1 }, new int[] { 1, 1 });
        a.Dispose();
    }

    public virtual void TestBasicNoKeepOrigTwoOutputs()
    {
        SynonymMap.Builder b = new SynonymMap.Builder();
        Add(b, "a b", "x y", false);
        Add(b, "a b", "m n o", false);
        Analyzer a = GetAnalyzer(b, true);
        AssertAnalyzesTo(a, "c a b d", new string[] { "c", "x", "m", "y", "n", "o", "d" }, new int[] { 0, 2, 2, 2, 2, 2, 6 }, new int[] { 1, 5, 5, 5, 5, 5, 7 }, new string[] { "word", "SYNONYM", "SYNONYM", "SYNONYM", "SYNONYM", "SYNONYM", "word" }, new int[] { 1, 1, 0, 1, 1, 1, 1 }, new int[] { 1, 1, 2, 3, 1, 1, 1 });
        a.Dispose();
    }

    public virtual void TestIgnoreCase()
    {
        SynonymMap.Builder b = new SynonymMap.Builder();
        Add(b, "a b", "x y", false);
        Add(b, "a b", "m n o", false);
        Analyzer a = GetAnalyzer(b, true);
        AssertAnalyzesTo(a, "c A B D", new string[] { "c", "x", "m", "y", "n", "o", "D" }, new int[] { 0, 2, 2, 2, 2, 2, 6 }, new int[] { 1, 5, 5, 5, 5, 5, 7 }, new string[] { "word", "SYNONYM", "SYNONYM", "SYNONYM", "SYNONYM", "SYNONYM", "word" }, new int[] { 1, 1, 0, 1, 1, 1, 1 }, new int[] { 1, 1, 2, 3, 1, 1, 1 });
        a.Dispose();
    }

    public virtual void TestDoNotIgnoreCase()
    {
        SynonymMap.Builder b = new SynonymMap.Builder();
        Add(b, "a b", "x y", false);
        Add(b, "a b", "m n o", false);
        Analyzer a = GetAnalyzer(b, false);
        AssertAnalyzesTo(a, "c A B D", new string[] { "c", "A", "B", "D" }, new int[] { 0, 2, 4, 6 }, new int[] { 1, 3, 5, 7 }, new string[] { "word", "word", "word", "word" }, new int[] { 1, 1, 1, 1 }, new int[] { 1, 1, 1, 1 });
        a.Dispose();
    }

    public virtual void TestBufferedFinish1()
    {
        SynonymMap.Builder b = new SynonymMap.Builder();
        Add(b, "a b c", "m n o", false);
        Analyzer a = GetAnalyzer(b, true);
        AssertAnalyzesTo(a, "c a b", new string[] { "c", "a", "b" }, new int[] { 0, 2, 4 }, new int[] { 1, 3, 5 }, new string[] { "word", "word", "word" }, new int[] { 1, 1, 1 }, new int[] { 1, 1, 1 });
        a.Dispose();
    }

    public virtual void TestBufferedFinish2()
    {
        SynonymMap.Builder b = new SynonymMap.Builder();
        Add(b, "a b", "m n o", false);
        Add(b, "d e", "m n o", false);
        Analyzer a = GetAnalyzer(b, true);
        AssertAnalyzesTo(a, "c a d", new string[] { "c", "a", "d" }, new int[] { 0, 2, 4 }, new int[] { 1, 3, 5 }, new string[] { "word", "word", "word" }, new int[] { 1, 1, 1 }, new int[] { 1, 1, 1 });
        a.Dispose();
    }

    public virtual void TestCanReuse()
    {
        SynonymMap.Builder b = new SynonymMap.Builder();
        Add(b, "a b", "x", true);
        Analyzer a = GetAnalyzer(b, true);
        for (int i = 0; i < 10; i++)
        {
            AssertAnalyzesTo(a, "c a b", new string[] { "c", "x", "a", "b" }, new int[] { 0, 2, 2, 4 }, new int[] { 1, 5, 3, 5 }, new string[] { "word", "SYNONYM", "word", "word" }, new int[] { 1, 1, 0, 1 }, new int[] { 1, 2, 1, 1 });
        }

        a.Dispose();
    }

    /// <summary>
    /// Multiple input tokens map to a single output token
    /// </summary>
    public virtual void TestManyToOne()
    {
        SynonymMap.Builder b = new SynonymMap.Builder();
        Add(b, "a b c", "z", true);
        Analyzer a = GetAnalyzer(b, true);
        AssertAnalyzesTo(a, "a b c d", new string[] { "z", "a", "b", "c", "d" }, new int[] { 0, 0, 2, 4, 6 }, new int[] { 5, 1, 3, 5, 7 }, new string[] { "SYNONYM", "word", "word", "word", "word" }, new int[] { 1, 0, 1, 1, 1 }, new int[] { 3, 1, 1, 1, 1 });
        a.Dispose();
    }

    public virtual void TestBufferAfterMatch()
    {
        SynonymMap.Builder b = new SynonymMap.Builder();
        Add(b, "a b c d", "x", true);
        Add(b, "a b", "y", false);
        // The 'c' token has to be buffered because SynGraphFilter
        // needs to know whether a b c d -> x matches:
        Analyzer a = GetAnalyzer(b, true);
        AssertAnalyzesTo(a, "f a b c e", new string[] { "f", "y", "c", "e" }, new int[] { 0, 2, 6, 8 }, new int[] { 1, 5, 7, 9 }, new string[] { "word", "SYNONYM", "word", "word" }, new int[] { 1, 1, 1, 1 }, new int[] { 1, 1, 1, 1 });
        a.Dispose();
    }

    public virtual void TestZeroSyns()
    {
        Tokenizer tokenizer = new MockTokenizer();
        tokenizer.SetReader(new System.IO.StringReader("aa bb"));
        ArgumentException ex = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new SynonymGraphFilter(tokenizer, new SynonymMap.Builder(true).Build(), true)));
        AssertEquals("fst must be non-null", ex.GetMessage());
    }

    public virtual void TestOutputHangsOffEnd()
    {
        SynonymMap.Builder b = new SynonymMap.Builder(true);
        bool keepOrig = false;
        // b hangs off the end (no input token under it):
        Add(b, "a", "a b", keepOrig);
        Analyzer a = GetFlattenAnalyzer(b, true);
        AssertAnalyzesTo(a, "a", new string[] { "a", "b" }, new int[] { 0, 0 }, new int[] { 1, 1 }, null, new int[] { 1, 1 }, new int[] { 1, 1 }, true);
        a.Dispose();
    }

    public virtual void TestDedup()
    {
        SynonymMap.Builder b = new SynonymMap.Builder(true);
        bool keepOrig = false;
        Add(b, "a b", "ab", keepOrig);
        Add(b, "a b", "ab", keepOrig);
        Add(b, "a b", "ab", keepOrig);
        Analyzer a = GetFlattenAnalyzer(b, true);
        AssertAnalyzesTo(a, "a b", new string[] { "ab" }, new int[] { 1 });
        a.Dispose();
    }

    public virtual void TestNoDedup()
    {
        // dedup is false:
        SynonymMap.Builder b = new SynonymMap.Builder(false);
        bool keepOrig = false;
        Add(b, "a b", "ab", keepOrig);
        Add(b, "a b", "ab", keepOrig);
        Add(b, "a b", "ab", keepOrig);
        Analyzer a = GetFlattenAnalyzer(b, true);
        AssertAnalyzesTo(a, "a b", new string[] { "ab", "ab", "ab" }, new int[] { 1, 0, 0 });
        a.Dispose();
    }

    public virtual void TestMatching()
    {
        SynonymMap.Builder b = new SynonymMap.Builder(true);
        bool keepOrig = false;
        Add(b, "a b", "ab", keepOrig);
        Add(b, "a c", "ac", keepOrig);
        Add(b, "a", "aa", keepOrig);
        Add(b, "b", "bb", keepOrig);
        Add(b, "z x c v", "zxcv", keepOrig);
        Add(b, "x c", "xc", keepOrig);
        Analyzer a = GetFlattenAnalyzer(b, true);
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

    public virtual void TestBasic1()
    {
        SynonymMap.Builder b = new SynonymMap.Builder(true);
        Add(b, "a", "foo", true);
        Add(b, "a b", "bar fee", true);
        Add(b, "b c", "dog collar", true);
        Add(b, "c d", "dog harness holder extras", true);
        Add(b, "m c e", "dog barks loudly", false);
        Add(b, "i j k", "feep", true);
        Add(b, "e f", "foo bar", false);
        Add(b, "e f", "baz bee", false);
        Add(b, "z", "boo", false);
        Add(b, "y", "bee", true);
        Analyzer a = GetFlattenAnalyzer(b, true);
        AssertAnalyzesTo(a, "a b c", new string[] { "bar", "a", "fee", "b", "c" }, new int[] { 1, 0, 1, 0, 1 });
        AssertAnalyzesTo(a, "x a b c d", new string[] { "x", "bar", "a", "fee", "b", "dog", "c", "harness", "d", "holder", "extras" }, new int[] { 1, 1, 0, 1, 0, 1, 0, 1, 0, 1, 1 });
        AssertAnalyzesTo(a, "a b a", new string[] { "bar", "a", "fee", "b", "foo", "a" }, new int[] { 1, 0, 1, 0, 1, 0 });
        // outputs no longer add to one another:
        AssertAnalyzesTo(a, "c d c d", new string[] { "dog", "c", "harness", "d", "holder", "extras", "dog", "c", "harness", "d", "holder", "extras" }, new int[] { 1, 0, 1, 0, 1, 1, 1, 0, 1, 0, 1, 1 });
        // two outputs for same input
        AssertAnalyzesTo(a, "e f", new string[] { "foo", "baz", "bar", "bee" }, new int[] { 1, 0, 1, 0 });
        // verify multi-word / single-output offsets:
        AssertAnalyzesTo(a, "g i j k g", new string[] { "g", "feep", "i", "j", "k", "g" }, new int[] { 1, 1, 0, 1, 1, 1 });
        // mixed keepOrig true/false:
        AssertAnalyzesTo(a, "a m c e x", new string[] { "foo", "a", "dog", "barks", "loudly", "x" }, new int[] { 1, 0, 1, 1, 1, 1 });
        AssertAnalyzesTo(a, "c d m c e x", new string[] { "dog", "c", "harness", "d", "holder", "extras", "dog", "barks", "loudly", "x" }, new int[] { 1, 0, 1, 0, 1, 1, 1, 1, 1, 1 });
        AssertTrue(synFilter.GetCaptureCount() > 0);
        // no captureStates when no syns matched
        AssertAnalyzesTo(a, "p q r s t", new string[] { "p", "q", "r", "s", "t" }, new int[] { 1, 1, 1, 1, 1 });
        AssertEquals(0, synFilter.GetCaptureCount());
        // captureStates are necessary for the single-token syn case:
        AssertAnalyzesTo(a, "p q z y t", new string[] { "p", "q", "boo", "bee", "y", "t" }, new int[] { 1, 1, 1, 1, 0, 1 });
        AssertTrue(synFilter.GetCaptureCount() > 0);
    }

    public virtual void TestBasic2()
    {
        bool keepOrig = true;
        do
        {
            keepOrig = !keepOrig;
            SynonymMap.Builder b = new SynonymMap.Builder(true);
            Add(b, "aaa", "aaaa1 aaaa2 aaaa3", keepOrig);
            Add(b, "bbb", "bbbb1 bbbb2", keepOrig);
            Analyzer a = GetFlattenAnalyzer(b, true);
            if (keepOrig)
            {
                AssertAnalyzesTo(a, "xyzzy bbb pot of gold", new string[] { "xyzzy", "bbbb1", "bbb", "bbbb2", "pot", "of", "gold" }, new int[] { 1, 1, 0, 1, 1, 1, 1 });
                AssertAnalyzesTo(a, "xyzzy aaa pot of gold", new string[] { "xyzzy", "aaaa1", "aaa", "aaaa2", "aaaa2", "pot", "of", "gold" }, new int[] { 1, 1, 0, 1, 1, 1, 1, 1 });
            }
            else
            {
                AssertAnalyzesTo(a, "xyzzy bbb pot of gold", new string[] { "xyzzy", "bbbb1", "bbbb2", "pot", "of", "gold" }, new int[] { 1, 1, 1, 1, 1, 1 });
                AssertAnalyzesTo(a, "xyzzy aaa pot of gold", new string[] { "xyzzy", "aaaa1", "aaaa2", "aaaa3", "pot", "of", "gold" }, new int[] { 1, 1, 1, 1, 1, 1, 1 });
            }
        }
        while (keepOrig);
    }

    /// <summary>
    /// If we expand synonyms during indexing, it's a bit better than SynonymFilter is today, but still
    /// necessarily has false positive and negative PhraseQuery matches because we do not index
    /// posLength, so we lose information.
    /// </summary>
    public virtual void TestFlattenedGraph()
    {
        SynonymMap.Builder b = new SynonymMap.Builder();
        Add(b, "wtf", "what the fudge", true);
        Analyzer a = GetFlattenAnalyzer(b, true);
        AssertAnalyzesTo(a, "wtf happened", new string[] { "what", "wtf", "the", "fudge", "happened" }, new int[] { 0, 0, 0, 0, 4 }, new int[] { 3, 3, 3, 3, 12 }, null, new int[] { 1, 0, 1, 1, 1 }, new int[] { 1, 3, 1, 1, 1 }, true);
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, a);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("field", "wtf happened", Field.Store.NO));
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher s = NewSearcher(r);
        // Good (this should not match, and doesn't):
        AssertEquals(0, s.Count(new PhraseQuery("field", "what", "happened")));
        // Bad (this should match, but doesn't):
        AssertEquals(0, s.Count(new PhraseQuery("field", "wtf", "happened")));
        // Good (this should match, and does):
        AssertEquals(1, s.Count(new PhraseQuery("field", "what", "the", "fudge", "happened")));
        // Bad (this should not match, but does):
        AssertEquals(1, s.Count(new PhraseQuery("field", "wtf", "the")));
        IOUtils.Dispose(r, dir);
    }

    private string RandomNonEmptyString()
    {
        while (true)
        {
            string s = TestUtil.RandomUnicodeString(Random()).Trim();
            // String s = TestUtil.randomSimpleString(random()).trim();
            if (s.Length != 0 && s.IndexOf('\0') == -1)
            {
                return s;
            }
        }
    }

    // Adds MockGraphTokenFilter after SynFilter:
    public virtual void TestRandomGraphAfter()
    {
        int numIters = AtLeast(3);
        for (int i = 0; i < numIters; i++)
        {
            SynonymMap.Builder b = new SynonymMap.Builder(Random().NextBoolean());
            int numEntries = AtLeast(10);
            for (int j = 0; j < numEntries; j++)
            {
                Add(b, RandomNonEmptyString(), RandomNonEmptyString(), Random().NextBoolean());
            }

            SynonymMap map = b.Build();
            bool ignoreCase = Random().NextBoolean();
            bool doFlatten = Random().NextBoolean();
            Analyzer analyzer = new AnonymousAnalyzer(map, ignoreCase, doFlatten);
            CheckRandomData(Random(), analyzer, 100);
            analyzer.Dispose();
        }
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.SIMPLE, true);
            TokenStream syns = new SynonymGraphFilter(tokenizer, map, ignoreCase);
            TokenStream graph = new MockGraphTokenFilter(Random(), syns);
            if (doFlatten)
            {
                graph = new FlattenGraphFilter(graph);
            }

            return new TokenStreamComponents(tokenizer, graph);
        }

        private readonly SynonymMap map;
        private readonly bool ignoreCase;
        private readonly bool doFlatten;
        public AnonymousAnalyzer(SynonymMap map, bool ignoreCase, bool doFlatten)
        {
            this.map = map;
            this.ignoreCase = ignoreCase;
            this.doFlatten = doFlatten;
        }
    }

    public virtual void TestEmptyStringInput()
    {
        int numIters = AtLeast(10);
        for (int i = 0; i < numIters; i++)
        {
            SynonymMap.Builder b = new SynonymMap.Builder(Random().NextBoolean());
            int numEntries = AtLeast(10);
            for (int j = 0; j < numEntries; j++)
            {
                Add(b, RandomNonEmptyString(), RandomNonEmptyString(), Random().NextBoolean());
            }

            bool ignoreCase = Random().NextBoolean();
            Analyzer analyzer = GetAnalyzer(b, ignoreCase);
            CheckAnalysisConsistency(Random(), analyzer, Random().NextBoolean(), "");
            analyzer.Dispose();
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
            SynonymMap.Builder b = new SynonymMap.Builder(Random().NextBoolean());
            int numEntries = AtLeast(10);
            for (int j = 0; j < numEntries; j++)
            {
                Add(b, RandomNonEmptyString(), RandomNonEmptyString(), Random().NextBoolean());
            }

            bool ignoreCase = Random().NextBoolean();
            bool doFlatten = Random().NextBoolean();
            Analyzer analyzer;
            if (doFlatten)
            {
                analyzer = GetFlattenAnalyzer(b, ignoreCase);
            }
            else
            {
                analyzer = GetAnalyzer(b, ignoreCase);
            }

            CheckRandomData(Random(), analyzer, 100);
            analyzer.Dispose();
        }
    }

    /// <summary>
    /// simple random test like testRandom2, but for larger docs
    /// </summary>
    public virtual void TestRandomHuge()
    {
        int numIters = AtLeast(1);
        for (int i = 0; i < numIters; i++)
        {
            SynonymMap.Builder b = new SynonymMap.Builder(Random().NextBoolean());
            int numEntries = AtLeast(10);
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: iter=" + i + " numEntries=" + numEntries);
            }

            for (int j = 0; j < numEntries; j++)
            {
                Add(b, RandomNonEmptyString(), RandomNonEmptyString(), Random().NextBoolean());
            }

            bool ignoreCase = Random().NextBoolean();
            bool doFlatten = Random().NextBoolean();
            Analyzer analyzer;
            if (doFlatten)
            {
                analyzer = GetFlattenAnalyzer(b, ignoreCase);
            }
            else
            {
                analyzer = GetAnalyzer(b, ignoreCase);
            }

            CheckRandomData(Random(), analyzer, 100, 1024);
            analyzer.Dispose();
        }
    }

    public virtual void TestEmptyTerm()
    {
        int numIters = AtLeast(10);
        for (int i = 0; i < numIters; i++)
        {
            SynonymMap.Builder b = new SynonymMap.Builder(Random().NextBoolean());
            int numEntries = AtLeast(10);
            for (int j = 0; j < numEntries; j++)
            {
                Add(b, RandomNonEmptyString(), RandomNonEmptyString(), Random().NextBoolean());
            }

            bool ignoreCase = Random().NextBoolean();
            Analyzer analyzer = GetAnalyzer(b, ignoreCase);
            CheckAnalysisConsistency(Random(), analyzer, Random().NextBoolean(), "");
            analyzer.Dispose();
        }
    }

    // LUCENE-3375
    public virtual void TestVanishingTermsNoFlatten()
    {
        string testFile = "aaa => aaaa1 aaaa2 aaaa3\n" + "bbb => bbbb1 bbbb2\n";
        Analyzer analyzer = SolrSynsToAnalyzer(testFile);
        AssertAnalyzesTo(analyzer, "xyzzy bbb pot of gold", new string[] { "xyzzy", "bbbb1", "bbbb2", "pot", "of", "gold" });
        // xyzzy aaa pot of gold -> xyzzy aaaa1 aaaa2 aaaa3 gold
        AssertAnalyzesTo(analyzer, "xyzzy aaa pot of gold", new string[] { "xyzzy", "aaaa1", "aaaa2", "aaaa3", "pot", "of", "gold" });
        analyzer.Dispose();
    }

    // LUCENE-3375
    public virtual void TestVanishingTermsWithFlatten()
    {
        string testFile = "aaa => aaaa1 aaaa2 aaaa3\n" + "bbb => bbbb1 bbbb2\n";
        Analyzer analyzer = SolrSynsToAnalyzer(testFile);
        AssertAnalyzesTo(analyzer, "xyzzy bbb pot of gold", new string[] { "xyzzy", "bbbb1", "bbbb2", "pot", "of", "gold" });
        // xyzzy aaa pot of gold -> xyzzy aaaa1 aaaa2 aaaa3 gold
        AssertAnalyzesTo(analyzer, "xyzzy aaa pot of gold", new string[] { "xyzzy", "aaaa1", "aaaa2", "aaaa3", "pot", "of", "gold" });
        analyzer.Dispose();
    }

    public virtual void TestBuilderDedup()
    {
        SynonymMap.Builder b = new SynonymMap.Builder(true);
        bool keepOrig = false;
        Add(b, "a b", "ab", keepOrig);
        Add(b, "a b", "ab", keepOrig);
        Add(b, "a b", "ab", keepOrig);
        Analyzer a = GetAnalyzer(b, true);
        AssertAnalyzesTo(a, "a b", new string[] { "ab" }, new int[] { 1 });
        a.Dispose();
    }

    public virtual void TestBuilderNoDedup()
    {
        SynonymMap.Builder b = new SynonymMap.Builder(false);
        bool keepOrig = false;
        Add(b, "a b", "ab", keepOrig);
        Add(b, "a b", "ab", keepOrig);
        Add(b, "a b", "ab", keepOrig);
        Analyzer a = GetAnalyzer(b, true);
        AssertAnalyzesTo(a, "a b", new string[] { "ab", "ab", "ab" }, new int[] { 1, 0, 0 });
        a.Dispose();
    }

    public virtual void TestRecursion1()
    {
        SynonymMap.Builder b = new SynonymMap.Builder(true);
        bool keepOrig = false;
        Add(b, "zoo", "zoo", keepOrig);
        Analyzer a = GetAnalyzer(b, true);
        AssertAnalyzesTo(a, "zoo zoo $ zoo", new string[] { "zoo", "zoo", "$", "zoo" }, new int[] { 1, 1, 1, 1 });
        a.Dispose();
    }

    public virtual void TestRecursion2()
    {
        SynonymMap.Builder b = new SynonymMap.Builder(true);
        bool keepOrig = false;
        Add(b, "zoo", "zoo", keepOrig);
        Add(b, "zoo", "zoo zoo", keepOrig);
        Analyzer a = GetAnalyzer(b, true);
        // verify("zoo zoo $ zoo", "zoo/zoo zoo/zoo/zoo $/zoo zoo/zoo zoo");
        AssertAnalyzesTo(a, "zoo zoo $ zoo", new string[] { "zoo", "zoo", "zoo", "zoo", "zoo", "zoo", "$", "zoo", "zoo", "zoo" }, new int[] { 1, 0, 1, 1, 0, 1, 1, 1, 0, 1 });
        a.Dispose();
    }

    public virtual void TestRecursion3()
    {
        SynonymMap.Builder b = new SynonymMap.Builder(true);
        bool keepOrig = true;
        Add(b, "zoo zoo", "zoo", keepOrig);
        Analyzer a = GetFlattenAnalyzer(b, true);
        AssertAnalyzesTo(a, "zoo zoo $ zoo", new string[] { "zoo", "zoo", "zoo", "$", "zoo" }, new int[] { 1, 0, 1, 1, 1 });
        a.Dispose();
    }

    public virtual void TestRecursion4()
    {
        SynonymMap.Builder b = new SynonymMap.Builder(true);
        bool keepOrig = true;
        Add(b, "zoo zoo", "zoo", keepOrig);
        Add(b, "zoo", "zoo zoo", keepOrig);
        Analyzer a = GetFlattenAnalyzer(b, true);
        AssertAnalyzesTo(a, "zoo zoo $ zoo", new string[] { "zoo", "zoo", "zoo", "$", "zoo", "zoo", "zoo" }, new int[] { 1, 0, 1, 1, 1, 0, 1 });
        a.Dispose();
    }

    public virtual void TestKeepOrig()
    {
        SynonymMap.Builder b = new SynonymMap.Builder(true);
        bool keepOrig = true;
        Add(b, "a b", "ab", keepOrig);
        Add(b, "a c", "ac", keepOrig);
        Add(b, "a", "aa", keepOrig);
        Add(b, "b", "bb", keepOrig);
        Add(b, "z x c v", "zxcv", keepOrig);
        Add(b, "x c", "xc", keepOrig);
        Analyzer a = GetAnalyzer(b, true);
        AssertAnalyzesTo(a, "$", new string[] { "$" }, new int[] { 1 });
        AssertAnalyzesTo(a, "a", new string[] { "aa", "a" }, new int[] { 1, 0 });
        AssertAnalyzesTo(a, "a", new string[] { "aa", "a" }, new int[] { 1, 0 });
        AssertAnalyzesTo(a, "$ a", new string[] { "$", "aa", "a" }, new int[] { 1, 1, 0 });
        AssertAnalyzesTo(a, "a $", new string[] { "aa", "a", "$" }, new int[] { 1, 0, 1 });
        AssertAnalyzesTo(a, "$ a !", new string[] { "$", "aa", "a", "!" }, new int[] { 1, 1, 0, 1 });
        AssertAnalyzesTo(a, "a a", new string[] { "aa", "a", "aa", "a" }, new int[] { 1, 0, 1, 0 });
        AssertAnalyzesTo(a, "b", new string[] { "bb", "b" }, new int[] { 1, 0 });
        AssertAnalyzesTo(a, "z x c v", new string[] { "zxcv", "z", "x", "c", "v" }, new int[] { 1, 0, 1, 1, 1 });
        AssertAnalyzesTo(a, "z x c $", new string[] { "z", "xc", "x", "c", "$" }, new int[] { 1, 1, 0, 1, 1 });
        a.Dispose();
    }

    /// <summary>
    /// verify type of token and positionLengths on synonyms of different word counts, with non
    /// preserving, explicit rules.
    /// </summary>
    public virtual void TestNonPreservingMultiwordSynonyms()
    {
        string testFile = "aaa => two words\n" + "bbb => one two, very many multiple words\n" + "ee ff, gg, h i j k, h i => one\n" + "cc dd => usa,united states,u s a,united states of america";
        Analyzer analyzer = SolrSynsToAnalyzer(testFile);
        AssertAnalyzesTo(analyzer, "aaa", new string[] { "two", "words" }, new int[] { 0, 0 }, new int[] { 3, 3 }, new string[] { "SYNONYM", "SYNONYM" }, new int[] { 1, 1 }, new int[] { 1, 1 });
        AssertAnalyzesToPositions(analyzer, "amazing aaa", new string[] { "amazing", "two", "words" }, new string[] { "word", "SYNONYM", "SYNONYM" }, new int[] { 1, 1, 1 }, new int[] { 1, 1, 1 });
        AssertAnalyzesTo(analyzer, "p bbb s", new string[] { "p", "one", "very", "two", "many", "multiple", "words", "s" }, new int[] { 0, 2, 2, 2, 2, 2, 2, 6 }, new int[] { 1, 5, 5, 5, 5, 5, 5, 7 }, new string[] { "word", "SYNONYM", "SYNONYM", "SYNONYM", "SYNONYM", "SYNONYM", "SYNONYM", "word" }, new int[] { 1, 1, 0, 1, 0, 1, 1, 1 }, new int[] { 1, 1, 1, 3, 1, 1, 1, 1 });
        AssertAnalyzesTo(analyzer, "p ee ff s", new string[] { "p", "one", "s" }, new int[] { 0, 2, 8 }, new int[] { 1, 7, 9 }, new string[] { "word", "SYNONYM", "word" }, new int[] { 1, 1, 1 }, new int[] { 1, 1, 1 });
        AssertAnalyzesTo(analyzer, "p h i j s", new string[] { "p", "one", "j", "s" }, new int[] { 0, 2, 6, 8 }, new int[] { 1, 5, 7, 9 }, new string[] { "word", "SYNONYM", "word", "word" }, new int[] { 1, 1, 1, 1 }, new int[] { 1, 1, 1, 1 });
        analyzer.Dispose();
    }

    private Analyzer GetAnalyzer(SynonymMap.Builder b, bool ignoreCase)
    {
        SynonymMap map = b.Build();
        return new AnonymousAnalyzer1(this, map, ignoreCase);
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false, IndexWriter.MAX_TERM_LENGTH / 2);
            // Make a local variable so testRandomHuge doesn't share it across threads!
            SynonymGraphFilter synFilter = new SynonymGraphFilter(tokenizer, map, ignoreCase);
            this.pclass.flattenFilter = null;
            this.pclass.synFilter = synFilter;
            return new TokenStreamComponents(tokenizer, synFilter);
        }

        private readonly SynonymMap map;
        private readonly bool ignoreCase;
        private readonly TestSynonymGraphFilter pclass;
        public AnonymousAnalyzer1(TestSynonymGraphFilter pclass, SynonymMap map, bool ignoreCase)
        {
            this.pclass = pclass;
            this.map = map;
            this.ignoreCase = ignoreCase;
        }
    }

    /// <summary>
    /// Appends FlattenGraphFilter too
    /// </summary>
    private Analyzer GetFlattenAnalyzer(SynonymMap.Builder b, bool ignoreCase)
    {
        SynonymMap map = b.Build();
        return new AnonymousAnalyzer2(this, map, ignoreCase);
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, true, IndexWriter.MAX_TERM_LENGTH / 2);
            // Make a local variable so testRandomHuge doesn't share it across threads!
            SynonymGraphFilter synFilter = new SynonymGraphFilter(tokenizer, map, ignoreCase);
            FlattenGraphFilter flattenFilter = new FlattenGraphFilter(synFilter);
            this.pclass.synFilter = synFilter;
            this.pclass.flattenFilter = flattenFilter;
            return new TokenStreamComponents(tokenizer, flattenFilter);
        }

        private readonly SynonymMap map;
        private readonly bool ignoreCase;
        private readonly TestSynonymGraphFilter pclass;
        public AnonymousAnalyzer2(TestSynonymGraphFilter pclass, SynonymMap map, bool ignoreCase)
        {
            this.pclass = pclass;
            this.map = map;
            this.ignoreCase = ignoreCase;
        }
    }

    private void Add(SynonymMap.Builder b, string input, string output, bool keepOrig)
    {
        if (VERBOSE)
        {
        }

        CharsRefBuilder inputCharsRef = new CharsRefBuilder();
        SynonymMap.Builder.Join(input.SplitRegex(" +"), inputCharsRef);
        CharsRefBuilder outputCharsRef = new CharsRefBuilder();
        SynonymMap.Builder.Join(output.SplitRegex(" +"), outputCharsRef);
        b.Add(inputCharsRef.Get(), outputCharsRef.Get(), keepOrig);
    }

    private char[] RandomBinaryChars(int minLen, int maxLen, double bias, char @base)
    {
        int len = TestUtil.NextInt(Random(), minLen, maxLen);
        char[] chars = new char[len];
        for (int i = 0; i < len; i++)
        {
            char ch;
            if (Random().NextDouble() < bias)
            {
                ch = @base;
            }
            else
            {
                ch = (char)((@base + 1));
            }

            chars[i] = ch;
        }

        return chars;
    }

    private static string ToTokenString(char[] chars)
    {
        StringBuilder b = new StringBuilder();
        foreach (char c in chars)
        {
            if (b.Length > 0)
            {
                b.Append(' ');
            }

            b.Append(c);
        }

        return b.ToString();
    }

    private class OneSyn
    {
        internal char[] @in;
        internal char[] @out;
        internal bool keepOrig;
        public override string ToString()
        {
            return ToTokenString(@in) + " --> " + ToTokenString(@out) + " (keepOrig=" + keepOrig + ")";
        }
    }

    public virtual void TestRandomSyns()
    {
        int synCount = AtLeast(10);
        double bias = Random().NextDouble();
        bool dedup = Random().NextBoolean();
        bool flatten = Random().NextBoolean();
        SynonymMap.Builder b = new SynonymMap.Builder(dedup);
        IList<OneSyn> syns = new List<OneSyn>();
        // Makes random syns from random a / b tokens, mapping to random x / y tokens
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: make " + synCount + " syns");
            DummySystem.@out.Println("  bias for a over b=" + bias);
            DummySystem.@out.Println("  dedup=" + dedup);
            DummySystem.@out.Println("  flatten=" + flatten);
        }

        int maxSynLength = 0;
        for (int i = 0; i < synCount; i++)
        {
            OneSyn syn = new OneSyn();
            syn.@in = RandomBinaryChars(1, 5, bias, 'a');
            syn.@out = RandomBinaryChars(1, 5, 0.5, 'x');
            syn.keepOrig = Random().NextBoolean();
            syns.Add(syn);
            maxSynLength = Math.Max(maxSynLength, syn.@in.Length);
            if (VERBOSE)
            {
                DummySystem.@out.Println("  " + syn);
            }

            Add(b, ToTokenString(syn.@in), ToTokenString(syn.@out), syn.keepOrig);
        }

        // Compute max allowed lookahead for flatten filter:
        int maxFlattenLookahead = 0;
        if (flatten)
        {
            for (int i = 0; i < synCount; i++)
            {
                OneSyn syn1 = syns[i];
                int count = syn1.@out.Length;
                bool keepOrig = syn1.keepOrig;
                for (int j = 0; j < synCount; j++)
                {
                    OneSyn syn2 = syns[i];
                    keepOrig |= syn2.keepOrig;
                    if (DummyArrays.Equals(syn1.@in, syn2.@in))
                    {
                        count += syn2.@out.Length;
                    }
                }

                if (keepOrig)
                {
                    count += syn1.@in.Length;
                }

                maxFlattenLookahead = Math.Max(maxFlattenLookahead, count);
            }
        }

        // Only used w/ VERBOSE:
        Analyzer aNoFlattened;
        if (VERBOSE)
        {
            aNoFlattened = GetAnalyzer(b, true);
        }
        else
        {
            aNoFlattened = null;
        }

        Analyzer a;
        if (flatten)
        {
            a = GetFlattenAnalyzer(b, true);
        }
        else
        {
            a = GetAnalyzer(b, true);
        }

        int iters = AtLeast(1);
        for (int iter = 0; iter < iters; iter++)
        {
            string doc = ToTokenString(RandomBinaryChars(50, 100, bias, 'a'));
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: iter=" + iter + " doc=" + doc);
            }

            Lucene.Util.Automaton.Automaton expected = SlowSynFilter(doc, syns, flatten);
            if (VERBOSE)
            {
                DummySystem.@out.Println("  expected:\n" + expected.ToDot());
                if (flatten)
                {
                    Lucene.Util.Automaton.Automaton unflattened = ToAutomaton(aNoFlattened.TokenStream("field", new System.IO.StringReader(doc)));
                    DummySystem.@out.Println("  actual unflattened:\n" + unflattened.ToDot());
                }
            }

            Lucene.Util.Automaton.Automaton actual = ToAutomaton(a.TokenStream("field", new System.IO.StringReader(doc)));
            if (VERBOSE)
            {
                DummySystem.@out.Println("  actual:\n" + actual.ToDot());
            }

            AssertTrue("maxLookaheadUsed=" + synFilter.GetMaxLookaheadUsed() + " maxSynLength=" + maxSynLength, synFilter.GetMaxLookaheadUsed() <= maxSynLength);
            if (flatten)
            {
                AssertTrue("flatten maxLookaheadUsed=" + flattenFilter.GetMaxLookaheadUsed() + " maxFlattenLookahead=" + maxFlattenLookahead, flattenFilter.GetMaxLookaheadUsed() <= maxFlattenLookahead);
            }

            CheckAnalysisConsistency(Random(), a, Random().NextBoolean(), doc);
            // We can easily have a non-deterministic automaton at this point, e.g. if
            // more than one syn matched at given point, or if the syn mapped to an
            // output token that also happens to be in the input:
            try
            {
                actual = Operations.Determinize(actual, 50000);
            }
            catch (TooComplexToDeterminizeException _)
            {
                // Unfortunately the syns can easily create difficult-to-determinize graphs:
                AssertTrue(ApproxEquals(actual, expected));
                continue;
            }

            try
            {
                expected = Operations.Determinize(expected, 50000);
            }
            catch (TooComplexToDeterminizeException _)
            {
                // Unfortunately the syns can easily create difficult-to-determinize graphs:
                AssertTrue(ApproxEquals(actual, expected));
                continue;
            }

            AssertTrue(ApproxEquals(actual, expected));
            AssertTrue(AutomatonTestUtil.SameLanguage(actual, expected));
        }

        a.Dispose();
    }

    /// <summary>
    /// Only used when true equality is too costly to check!
    /// </summary>
    private bool ApproxEquals(Lucene.Util.Automaton.Automaton actual, Lucene.Util.Automaton.Automaton expected)
    {
        // Don't collapse these into one line else the thread stack won't say which direction failed!:
        bool b1 = ApproxSubsetOf(actual, expected);
        bool b2 = ApproxSubsetOf(expected, actual);
        return b1 && b2;
    }

    private bool ApproxSubsetOf(Lucene.Util.Automaton.Automaton a1, Lucene.Util.Automaton.Automaton a2)
    {
        AutomatonTestUtil.RandomAcceptedStrings ras = new AutomatonTestUtil.RandomAcceptedStrings(a1);
        for (int i = 0; i < 2000; i++)
        {
            int[] ints = ras.GetRandomAcceptedString(Random());
            IntsRef path = new IntsRef(ints, 0, ints.Length);
            if (Accepts(a2, path) == false)
            {
                throw new Exception("a2 does not accept " + path);
            }
        }

        // Presumed true
        return true;
    }

    /// <summary>
    /// Like {@link Operations#run} except the incoming automaton is allowed to be non-deterministic.
    /// </summary>
    private static bool Accepts(Lucene.Util.Automaton.Automaton a, IntsRef path)
    {
        HashSet<int> states = new HashSet<int>();
        states.Add(0);
        Transition t = new Transition();
        for (int i = 0; i < path.length; i++)
        {
            int digit = path.ints[path.offset + i];
            HashSet<int> nextStates = new HashSet<int>();
            foreach (int state in states)
            {
                int count = a.InitTransition(state, t);
                for (int j = 0; j < count; j++)
                {
                    a.GetNextTransition(t);
                    if (digit >= t.min && digit <= t.max)
                    {
                        nextStates.Add(t.dest);
                    }
                }
            }

            states = nextStates;
            if (states.IsEmpty())
            {
                return false;
            }
        }

        foreach (int state in states)
        {
            if (a.IsAccept(state))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Stupid, slow brute-force, yet hopefully bug-free, synonym filter.
    /// </summary>
    private Lucene.Util.Automaton.Automaton SlowSynFilter(string doc, IList<OneSyn> syns, bool flatten)
    {
        string[] tokens = doc.SplitRegex(" +");
        if (VERBOSE)
        {
            DummySystem.@out.Println("  doc has " + tokens.Length + " tokens");
        }

        int i = 0;
        Automaton.Builder a = new Automaton.Builder();
        int lastState = a.CreateState();
        while (i < tokens.Length)
        {
            // Consider all possible syn matches starting at this point:
            if (Asserts.Enabled && !(tokens[i].Length == 1))
                throw new InvalidOperationException("tokens[i].Length==1");
            if (VERBOSE)
            {
                DummySystem.@out.Println("    i=" + i);
            }

            IList<OneSyn> matches = new List<OneSyn>();
            foreach (OneSyn syn in syns)
            {
                if (i + syn.@in.Length <= tokens.Length)
                {
                    bool match = true;
                    for (int j = 0; j < syn.@in.Length; j++)
                    {
                        if (tokens[i + j].CharAt(0) != syn.@in[j])
                        {
                            match = false;
                            break;
                        }
                    }

                    if (match)
                    {
                        if (matches.IsEmpty() == false)
                        {
                            if (syn.@in.Length < matches[0].@in.Length)
                            {
                                // Greedy matching: we already found longer syns matching here
                                continue;
                            }
                            else if (syn.@in.Length > matches[0].@in.Length)
                            {
                                // Greedy matching: all previous matches were shorter, so we drop them
                                matches.Clear();
                            }
                            else
                            {
                            }
                        }

                        matches.Add(syn);
                    }
                }
            }

            int nextState = a.CreateState();
            if (matches.IsEmpty() == false)
            {
                // We have match(es) starting at this token
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  matches @ i=" + i + ": " + matches);
                }

                // We keepOrig if any of the matches said to:
                bool keepOrig = false;
                foreach (OneSyn syn in matches)
                {
                    keepOrig |= syn.keepOrig;
                }

                IList<int> flatStates;
                if (flatten)
                {
                    flatStates = new List<int>();
                }
                else
                {
                    flatStates = null;
                }

                if (keepOrig)
                {
                    // Add path for the original tokens
                    AddSidePath(a, lastState, nextState, matches[0].@in, flatStates);
                }

                foreach (OneSyn syn in matches)
                {
                    AddSidePath(a, lastState, nextState, syn.@out, flatStates);
                }

                i += matches[0].@in.Length;
            }
            else
            {
                a.AddTransition(lastState, nextState, tokens[i].CharAt(0));
                i++;
            }

            lastState = nextState;
        }

        a.SetAccept(lastState, true);
        return TopoSort(a.Finish());
    }

    /// <summary>
    /// Just creates a side path from startState to endState with the provided tokens.
    /// </summary>
    private static void AddSidePath(Automaton.Builder a, int startState, int endState, char[] tokens, IList<int> flatStates)
    {
        int lastState = startState;
        for (int i = 0; i < tokens.Length; i++)
        {
            int nextState;
            if (i == tokens.Length - 1)
            {
                nextState = endState;
            }
            else if (flatStates == null || i >= flatStates.Count)
            {
                nextState = a.CreateState();
                if (flatStates != null)
                {
                    if (Asserts.Enabled && !(i == flatStates.Count))
                        throw new InvalidOperationException("i==flatStates.Count");
                    flatStates.Add(nextState);
                }
            }
            else
            {
                nextState = flatStates[i];
            }

            a.AddTransition(lastState, nextState, tokens[i]);
            lastState = nextState;
        }
    }

    private Lucene.Util.Automaton.Automaton ToAutomaton(TokenStream ts)
    {
        PositionIncrementAttribute posIncAtt = ts.AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        PositionLengthAttribute posLenAtt = ts.AddAttribute<PositionLengthAttribute>(typeof(PositionLengthAttribute));
        CharTermAttribute termAtt = ts.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        ts.Reset();
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        int srcNode = -1;
        int destNode = -1;
        int state = a.CreateState();
        while (ts.IncrementToken())
        {
            if (Asserts.Enabled && !(termAtt.Length == 1))
                throw new InvalidOperationException("termAtt.Length()==1");
            char c = termAtt.CharAt(0);
            int posInc = posIncAtt.GetPositionIncrement();
            if (posInc != 0)
            {
                srcNode += posInc;
                while (state < srcNode)
                {
                    state = a.CreateState();
                }
            }

            destNode = srcNode + posLenAtt.GetPositionLength();
            while (state < destNode)
            {
                state = a.CreateState();
            }

            a.AddTransition(srcNode, destNode, c);
        }

        ts.End();
        ts.Dispose();
        a.FinishState();
        a.SetAccept(destNode, true);
        return a;
    }

    /*
     private String toDot(TokenStream ts) throws IOException {
     PositionIncrementAttribute posIncAtt = ts.addAttribute(PositionIncrementAttribute.class);
     PositionLengthAttribute posLenAtt = ts.addAttribute(PositionLengthAttribute.class);
     CharTermAttribute termAtt = ts.addAttribute(CharTermAttribute.class);
     TypeAttribute typeAtt = ts.addAttribute(TypeAttribute.class);
     ts.reset();
     int srcNode = -1;
     int destNode = -1;
     
     StringBuilder b = new StringBuilder();
     b.append("digraph Automaton {\n");
     b.append("  rankdir = LR\n");
     b.append("  node [width=0.2, height=0.2, fontsize=8]\n");
     b.append("  initial [shape=plaintext,label=\"\"]\n");
     b.append("  initial -> 0\n");
     
     while (ts.incrementToken()) {
     int posInc = posIncAtt.getPositionIncrement();
     if (posInc != 0) {
     srcNode += posInc;
     b.append("  ");
     b.append(srcNode);
     b.append(" [shape=circle,label=\"" + srcNode + "\"]\n");
     }
     destNode = srcNode + posLenAtt.getPositionLength();
     b.append("  ");
     b.append(srcNode);
     b.append(" -> ");
     b.append(destNode);
     b.append(" [label=\"");
     b.append(termAtt);
     b.append("\"");
     if (typeAtt.type().equals("word") == false) {
     b.append(" color=red");
     }
     b.append("]\n");
     }
     ts.end();
     ts.close();
     
     b.append('}');
     return b.toString();
     }
     */
    /// <summary>
    /// Renumbers nodes according to their topo sort
    /// </summary>
    private Lucene.Util.Automaton.Automaton TopoSort(Lucene.Util.Automaton.Automaton @in)
    {
        int[] newToOld = Operations.TopoSortStates(@in);
        int[] oldToNew = new int[newToOld.Length];
        Automaton.Builder a = new Automaton.Builder();
        // System.out.println("remap:");
        for (int i = 0; i < newToOld.Length; i++)
        {
            a.CreateState();
            oldToNew[newToOld[i]] = i;
            // System.out.println("  " + newToOld[i] + " -> " + i);
            if (@in.IsAccept(newToOld[i]))
            {
                a.SetAccept(i, true); // System.out.println("    **");
            }
        }

        Transition t = new Transition();
        for (int i = 0; i < newToOld.Length; i++)
        {
            int count = @in.InitTransition(newToOld[i], t);
            for (int j = 0; j < count; j++)
            {
                @in.GetNextTransition(t);
                a.AddTransition(i, oldToNew[t.dest], t.min, t.max);
            }
        }

        return a.Finish();
    }

    /// <summary>
    /// verify type of token and positionLengths on synonyms of different word counts.
    /// </summary>
    public virtual void TestPositionLengthAndType()
    {
        string testFile = "spider man, spiderman\n" + "usa,united states,u s a,united states of america";
        Analyzer analyzer = new MockAnalyzer(Random());
        SolrSynonymParser parser = new SolrSynonymParser(true, true, analyzer);
        parser.Parse(new System.IO.StringReader(testFile));
        analyzer.Dispose();
        SynonymMap map = parser.Build();
        analyzer = GetFlattenAnalyzer(parser, true);
        BytesRef value = Lucene.Util.Fst.Util.Get(map.fst, Lucene.Util.Fst.Util.ToUTF32(new CharsRef("usa"), new IntsRefBuilder()));
        ByteArrayDataInput bytesReader = new ByteArrayDataInput(value.bytes, value.offset, value.length);
        int code = bytesReader.ReadVInt();
        int count = code >>> 1;
        int[] synonymsIdxs = new int[count];
        for (int i = 0; i < count; i++)
        {
            synonymsIdxs[i] = bytesReader.ReadVInt();
        }

        BytesRef scratchBytes = new BytesRef();
        map.words.Get(synonymsIdxs[2], scratchBytes);
        int synonymLength = 1;
        for (int i = scratchBytes.offset; i < scratchBytes.offset + scratchBytes.length; i++)
        {
            if (scratchBytes.bytes[i] == SynonymMap.WORD_SEPARATOR)
            {
                synonymLength++;
            }
        }

        AssertEquals(count, 3);
        AssertEquals(synonymLength, 4);
        AssertAnalyzesTo(analyzer, "spider man", new string[] { "spiderman", "spider", "man" }, new int[] { 0, 0, 7 }, new int[] { 10, 6, 10 }, new string[] { "SYNONYM", "word", "word" }, new int[] { 1, 0, 1 }, new int[] { 2, 1, 1 });
        AssertAnalyzesToPositions(analyzer, "amazing spider man", new string[] { "amazing", "spiderman", "spider", "man" }, new string[] { "word", "SYNONYM", "word", "word" }, new int[] { 1, 1, 0, 1 }, new int[] { 1, 2, 1, 1 });
        AssertAnalyzesTo(analyzer, "the united states of america is wealthy", new string[] { "the", "usa", "united", "u", "united", "states", "s", "states", "a", "of", "america", "is", "wealthy" }, new int[] { 0, 4, 4, 4, 4, 11, 11, 11, 18, 18, 21, 29, 32 }, new int[] { 3, 28, 10, 10, 10, 28, 17, 17, 28, 20, 28, 31, 39 }, new string[] { "word", "SYNONYM", "SYNONYM", "SYNONYM", "word", "SYNONYM", "SYNONYM", "word", "SYNONYM", "word", "word", "word", "word" }, new int[] { 1, 1, 0, 0, 0, 1, 0, 0, 1, 0, 1, 1, 1 }, new int[] { 1, 4, 1, 1, 1, 3, 1, 1, 2, 1, 1, 1, 1 });
        AssertAnalyzesToPositions(analyzer, "spiderman", new string[] { "spider", "spiderman", "man" }, new string[] { "SYNONYM", "word", "SYNONYM" }, new int[] { 1, 0, 1 }, new int[] { 1, 2, 1 });
        AssertAnalyzesTo(analyzer, "spiderman enemies", new string[] { "spider", "spiderman", "man", "enemies" }, new int[] { 0, 0, 0, 10 }, new int[] { 9, 9, 9, 17 }, new string[] { "SYNONYM", "word", "SYNONYM", "word" }, new int[] { 1, 0, 1, 1 }, new int[] { 1, 2, 1, 1 });
        AssertAnalyzesTo(analyzer, "the usa is wealthy", new string[] { "the", "united", "u", "united", "usa", "states", "s", "states", "a", "of", "america", "is", "wealthy" }, new int[] { 0, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 8, 11 }, new int[] { 3, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 10, 18 }, new string[] { "word", "SYNONYM", "SYNONYM", "SYNONYM", "word", "SYNONYM", "SYNONYM", "SYNONYM", "SYNONYM", "SYNONYM", "SYNONYM", "word", "word" }, new int[] { 1, 1, 0, 0, 0, 1, 0, 0, 1, 0, 1, 1, 1 }, new int[] { 1, 1, 1, 1, 4, 3, 1, 1, 2, 1, 1, 1, 1 });
        AssertGraphStrings(analyzer, "the usa is wealthy", new string[] { "the usa is wealthy", "the united states is wealthy", "the u s a is wealthy", "the united states of america is wealthy", "the u states is wealthy", "the u states a is wealthy", "the u s of america is wealthy", "the u states of america is wealthy", "the united s a is wealthy", "the united states a is wealthy", "the united s of america is wealthy" });
        AssertAnalyzesTo(analyzer, "the united states is wealthy", new string[] { "the", "usa", "u", "united", "united", "s", "states", "states", "a", "of", "america", "is", "wealthy" }, new int[] { 0, 4, 4, 4, 4, 11, 11, 11, 11, 11, 11, 18, 21 }, new int[] { 3, 17, 10, 10, 10, 17, 17, 17, 17, 17, 17, 20, 28 }, new string[] { "word", "SYNONYM", "SYNONYM", "SYNONYM", "word", "SYNONYM", "SYNONYM", "word", "SYNONYM", "SYNONYM", "SYNONYM", "word", "word" }, new int[] { 1, 1, 0, 0, 0, 1, 0, 0, 1, 0, 1, 1, 1 }, new int[] { 1, 4, 1, 1, 1, 1, 1, 3, 2, 1, 1, 1, 1 }, false);
        AssertAnalyzesTo(analyzer, "the united states of balance", new string[] { "the", "usa", "u", "united", "united", "s", "states", "states", "a", "of", "america", "of", "balance" }, new int[] { 0, 4, 4, 4, 4, 11, 11, 11, 11, 11, 11, 18, 21 }, new int[] { 3, 17, 10, 10, 10, 17, 17, 17, 17, 17, 17, 20, 28 }, new string[] { "word", "SYNONYM", "SYNONYM", "SYNONYM", "word", "SYNONYM", "SYNONYM", "word", "SYNONYM", "SYNONYM", "SYNONYM", "word", "word" }, new int[] { 1, 1, 0, 0, 0, 1, 0, 0, 1, 0, 1, 1, 1 }, new int[] { 1, 4, 1, 1, 1, 1, 1, 3, 2, 1, 1, 1, 1 });
        analyzer.Dispose();
    }

    public virtual void TestMultiwordOffsets()
    {
        SynonymMap.Builder b = new SynonymMap.Builder(true);
        bool keepOrig = true;
        Add(b, "national hockey league", "nhl", keepOrig);
        Analyzer a = GetFlattenAnalyzer(b, true);
        AssertAnalyzesTo(a, "national hockey league", new string[] { "nhl", "national", "hockey", "league" }, new int[] { 0, 0, 9, 16 }, new int[] { 22, 8, 15, 22 }, new int[] { 1, 0, 1, 1 });
        a.Dispose();
    }

    public virtual void TestIncludeOrig()
    {
        SynonymMap.Builder b = new SynonymMap.Builder(true);
        bool keepOrig = true;
        Add(b, "a b", "ab", keepOrig);
        Add(b, "a c", "ac", keepOrig);
        Add(b, "a", "aa", keepOrig);
        Add(b, "b", "bb", keepOrig);
        Add(b, "z x c v", "zxcv", keepOrig);
        Add(b, "x c", "xc", keepOrig);
        Analyzer a = GetFlattenAnalyzer(b, true);
        AssertAnalyzesTo(a, "$", new string[] { "$" }, new int[] { 1 });
        AssertAnalyzesTo(a, "a", new string[] { "aa", "a" }, new int[] { 1, 0 });
        AssertAnalyzesTo(a, "a", new string[] { "aa", "a" }, new int[] { 1, 0 });
        AssertAnalyzesTo(a, "$ a", new string[] { "$", "aa", "a" }, new int[] { 1, 1, 0 });
        AssertAnalyzesTo(a, "a $", new string[] { "aa", "a", "$" }, new int[] { 1, 0, 1 });
        AssertAnalyzesTo(a, "$ a !", new string[] { "$", "aa", "a", "!" }, new int[] { 1, 1, 0, 1 });
        AssertAnalyzesTo(a, "a a", new string[] { "aa", "a", "aa", "a" }, new int[] { 1, 0, 1, 0 });
        AssertAnalyzesTo(a, "b", new string[] { "bb", "b" }, new int[] { 1, 0 });
        AssertAnalyzesTo(a, "z x c v", new string[] { "zxcv", "z", "x", "c", "v" }, new int[] { 1, 0, 1, 1, 1 });
        AssertAnalyzesTo(a, "z x c $", new string[] { "z", "xc", "x", "c", "$" }, new int[] { 1, 1, 0, 1, 1 });
        a.Dispose();
    }

    public virtual void TestUpperCase()
    {
        AssertMapping("word", "synonym");
        AssertMapping("word".ToUpperCase(Locale.ROOT), "synonym");
    }

    private void AssertMapping(string inputString, string outputString)
    {
        SynonymMap.Builder builder = new SynonymMap.Builder(false);
        // the rules must be lowercased up front, but the incoming tokens will be case insensitive:
        CharsRef input = SynonymMap.Builder.Join(inputString.ToLowerCase(Locale.ROOT).SplitJava(" "), new CharsRefBuilder());
        CharsRef output = SynonymMap.Builder.Join(outputString.SplitJava(" "), new CharsRefBuilder());
        builder.Add(input, output, true);
        Analyzer analyzer = new CustomAnalyzer(builder.Build());
        TokenStream tokenStream = analyzer.TokenStream("field", inputString);
        AssertTokenStreamContents(tokenStream, new string[] { outputString, inputString });
    }

    internal class CustomAnalyzer : Analyzer
    {
        private SynonymMap synonymMap;
        internal CustomAnalyzer(SynonymMap synonymMap)
        {
            this.synonymMap = synonymMap;
        }

        public override TokenStreamComponents CreateComponents(string s)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            TokenStream tokenStream = new SynonymGraphFilter(tokenizer, synonymMap, true); // Ignore case True
            return new TokenStreamComponents(tokenizer, tokenStream);
        }
    }
}