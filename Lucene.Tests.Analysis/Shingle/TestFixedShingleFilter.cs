using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Tests.Analysis;
using Lucene.Util.Graph;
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

namespace Lucene.Analysis.Shingle;
public class TestFixedShingleFilter : BaseTokenStreamTestCase
{
    public virtual void TestBiGramFilter()
    {
        TokenStream ts = new CannedTokenStream(new Token("please", 0, 6), new Token("divide", 7, 13), new Token("this", 14, 18), new Token("sentence", 19, 27), new Token("into", 28, 32), new Token("shingles", 33, 41));
        AssertTokenStreamContents(new FixedShingleFilter(ts, 2), new string[] { "please divide", "divide this", "this sentence", "sentence into", "into shingles" }, new int[] { 0, 7, 14, 19, 28 }, new int[] { 13, 18, 27, 32, 41 }, new string[] { "shingle", "shingle", "shingle", "shingle", "shingle" }, new int[] { 1, 1, 1, 1, 1 }, new int[] { 1, 1, 1, 1, 1 });
    }

    public virtual void TestBiGramFilterWithAltSeparator()
    {
        TokenStream ts = new CannedTokenStream(new Token("please", 0, 6), new Token("divide", 7, 13), new Token("this", 14, 18), new Token("sentence", 19, 27), new Token("into", 28, 32), new Token("shingles", 33, 41));
        AssertTokenStreamContents(new FixedShingleFilter(ts, 2, "<SEP>", "_"), new string[] { "please<SEP>divide", "divide<SEP>this", "this<SEP>sentence", "sentence<SEP>into", "into<SEP>shingles" }, new int[] { 0, 7, 14, 19, 28 }, new int[] { 13, 18, 27, 32, 41 }, new string[] { "shingle", "shingle", "shingle", "shingle", "shingle" }, new int[] { 1, 1, 1, 1, 1 });
    }

    public virtual void TestTriGramFilter()
    {
        TokenStream ts = new CannedTokenStream(new Token("please", 0, 6), new Token("divide", 7, 13), new Token("this", 14, 18), new Token("sentence", 19, 27), new Token("into", 28, 32), new Token("shingles", 33, 41));
        AssertTokenStreamContents(new FixedShingleFilter(ts, 3), new string[] { "please divide this", "divide this sentence", "this sentence into", "sentence into shingles" });
    }

    public virtual void TestShingleSizeGreaterThanTokenstreamLength()
    {
        TokenStream ts = new FixedShingleFilter(new CannedTokenStream(new Token("please", 0, 6), new Token("divide", 7, 13)), 3);
        ts.Reset();
        AssertFalse(ts.IncrementToken());
    }

    public virtual void TestWithStopwords()
    {
        TokenStream ts = new CannedTokenStream(new Token("please", 0, 6), new Token("divide", 7, 13), new Token("sentence", 2, 19, 27), new Token("shingles", 2, 33, 41));
        AssertTokenStreamContents(new FixedShingleFilter(ts, 3), new string[] { "please divide _", "divide _ sentence", "sentence _ shingles" }, new int[] { 0, 7, 19 }, new int[] { 13, 27, 41 }, new string[] { "shingle", "shingle", "shingle" }, new int[] { 1, 1, 2 });
    }

    public virtual void TestConsecutiveStopwords()
    {
        TokenStream ts = new CannedTokenStream(new Token("b", 2, 2, 3), new Token("c", 4, 5), new Token("d", 6, 7), new Token("b", 3, 12, 13), new Token("c", 14, 15));
        AssertTokenStreamContents(new FixedShingleFilter(ts, 4), new string[] { "b c d _", "c d _ _", "d _ _ b" }, new int[] { 2, 4, 6 }, new int[] { 7, 7, 13 }, new int[] { 2, 1, 1 });
    }

    public virtual void TestTrailingStopwords()
    {
        TokenStream ts = new CannedTokenStream(1, 7, new Token("b", 0, 1), new Token("c", 2, 3), new Token("d", 4, 5));
        AssertTokenStreamContents(new FixedShingleFilter(ts, 3), new string[] { "b c d", "c d _" }, new int[] { 0, 2 }, new int[] { 5, 5 }, new int[] { 1, 1 });
    }

    public virtual void TestMultipleTrailingStopwords()
    {
        TokenStream ts = new CannedTokenStream(2, 9, new Token("b", 0, 1), new Token("c", 2, 3), new Token("d", 4, 5));
        AssertTokenStreamContents(new FixedShingleFilter(ts, 3), new string[] { "b c d", "c d _", "d _ _" }, new int[] { 0, 2, 4 }, new int[] { 5, 5, 5 }, new int[] { 1, 1, 1 });
    }

    public virtual void TestIncomingGraphs()
    {
        TokenStream ts = new CannedTokenStream(new Token("b", 0, 1), new Token("a", 0, 0, 1), new Token("c", 2, 3), new Token("b", 4, 5), new Token("a", 0, 4, 5), new Token("d", 6, 7));
        AssertTokenStreamContents(new FixedShingleFilter(ts, 2), new string[] { "b c", "a c", "c b", "c a", "b d", "a d" }, new int[] { 0, 0, 2, 2, 4, 4 }, new int[] { 3, 3, 5, 5, 7, 7 }, new int[] { 1, 0, 1, 0, 1, 0 });
    }

    public virtual void TestShinglesSpanningGraphs()
    {
        TokenStream ts = new CannedTokenStream(new Token("b", 0, 1), new Token("a", 0, 0, 1), new Token("c", 2, 3), new Token("b", 4, 5), new Token("a", 0, 4, 5), new Token("d", 6, 7));
        AssertTokenStreamContents(new FixedShingleFilter(ts, 3), new string[] { "b c b", "b c a", "a c b", "a c a", "c b d", "c a d" }, new int[] { 0, 0, 0, 0, 2, 2 }, new int[] { 5, 5, 5, 5, 7, 7 }, new int[] { 1, 0, 0, 0, 1, 0 });
    }

    public virtual void TestTrailingGraphsOfDifferingLengths()
    {
        // a b:3/c d e f
        TokenStream ts = new CannedTokenStream(new Token("a", 0, 1), new Token("b", 1, 2, 3, 3), new Token("c", 0, 2, 3), new Token("d", 2, 3), new Token("e", 2, 3), new Token("f", 4, 5));
        AssertTokenStreamContents(new FixedShingleFilter(ts, 3), new string[] { "a b f", "a c d", "c d e", "d e f" });
    }

    public virtual void TestParameterLimits()
    {
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new FixedShingleFilter(new CannedTokenStream(), 1);
        }));
        AssertEquals("Shingle size must be between 2 and 4, got 1", e.GetMessage());
        ArgumentException e2 = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new FixedShingleFilter(new CannedTokenStream(), 5);
        }));
        AssertEquals("Shingle size must be between 2 and 4, got 5", e2.GetMessage());
    }

    public virtual void TestWithGraphInput()
    {
        TokenStream ts = new CannedTokenStream(new Token("fuz", 0, 3), new Token("foo", 1, 4, 6, 2), new Token("bar", 0, 4, 6), new Token("baz", 1, 4, 6));
        GraphTokenStreamFiniteStrings graph = new GraphTokenStreamFiniteStrings(ts);
        IEnumerator<TokenStream> it = graph.GetFiniteStrings();
        AssertTokenStreamContents(new FixedShingleFilter(it.Next(), 2), new string[] { "fuz foo" });
        AssertTokenStreamContents(new FixedShingleFilter(it.Next(), 2), new string[] { "fuz bar", "bar baz" });
    }

    public virtual void TestPositionIncrementAfterSkippedGraphToken()
    {
        // 2-gram shingle cannot be formed starting a "Wi-Fi", so the next branch
        // starting at "Wi" should have a position increment of 1, not 0.
        TokenStream ts = new CannedTokenStream(new Token("Secure", 0, 6), new Token("Wi-Fi", 1, 7, 12, 2), new Token("Wi", 0, 7, 9), new Token("Fi", 1, 10, 12));
        AssertTokenStreamContents(new FixedShingleFilter(ts, 2), new string[] { "Secure Wi-Fi", "Secure Wi", "Wi Fi" }, new int[] { 1, 0, 1 });
    }

    public virtual void TestFirstShinglePositionIncrementAfterSkippedGraphToken()
    {
        // Special case of previous test: "Wi-Fi" is the first token in the input stream.
        // So first output token is emitted from branch starting at "Wi" which should have a position
        // increment of 1, not 0.
        TokenStream ts = new CannedTokenStream(new Token("Wi-Fi", 1, 0, 5, 2), new Token("Wi", 0, 0, 2), new Token("Fi", 1, 3, 5));
        using FixedShingleFilter filter = new FixedShingleFilter(ts, 2);
        CharTermAttribute termAtt = filter.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        PositionIncrementAttribute posIncAtt = filter.AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        filter.Reset();
        AssertTrue(filter.IncrementToken());
        AssertEquals("Wi Fi", termAtt.ToString());
        AssertEquals(1, posIncAtt.GetPositionIncrement());
        AssertFalse(filter.IncrementToken());
        filter.End();
        AssertEquals(1, posIncAtt.GetPositionIncrement());
    }
}