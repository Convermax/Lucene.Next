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

namespace Lucene.Analysis;
public class TestGraphTokenFilter : BaseTokenStreamTestCase
{
    internal class TestFilter : GraphTokenFilter
    {
        public TestFilter(TokenStream input) : base(input)
        {
        }

        public override bool IncrementToken()
        {
            return IncrementBaseToken();
        }
    }

    public virtual void TestGraphTokenStream()
    {
        TestGraphTokenizers.GraphTokenizer tok = new TestGraphTokenizers.GraphTokenizer();
        GraphTokenFilter graph = new TestFilter(tok);
        CharTermAttribute termAtt = graph.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        PositionIncrementAttribute posIncAtt = graph.AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        tok.SetReader(new System.IO.StringReader("a b/c d e/f:3 g/h i j k"));
        tok.Reset();
        AssertFalse(graph.IncrementGraph());
        AssertEquals(0, graph.CachedTokenCount());
        AssertTrue(graph.IncrementBaseToken());
        AssertEquals("a", termAtt.ToString());
        AssertEquals(1, posIncAtt.GetPositionIncrement());
        AssertTrue(graph.IncrementGraphToken());
        AssertEquals("b", termAtt.ToString());
        AssertTrue(graph.IncrementGraphToken());
        AssertEquals("d", termAtt.ToString());
        AssertTrue(graph.IncrementGraph());
        AssertEquals("a", termAtt.ToString());
        AssertTrue(graph.IncrementGraphToken());
        AssertEquals("c", termAtt.ToString());
        AssertTrue(graph.IncrementGraphToken());
        AssertEquals("d", termAtt.ToString());
        AssertFalse(graph.IncrementGraph());
        AssertEquals(5, graph.CachedTokenCount());
        AssertTrue(graph.IncrementBaseToken());
        AssertEquals("b", termAtt.ToString());
        AssertTrue(graph.IncrementGraphToken());
        AssertEquals("d", termAtt.ToString());
        AssertTrue(graph.IncrementGraphToken());
        AssertEquals("e", termAtt.ToString());
        AssertTrue(graph.IncrementGraph());
        AssertEquals("b", termAtt.ToString());
        AssertTrue(graph.IncrementGraphToken());
        AssertEquals("d", termAtt.ToString());
        AssertTrue(graph.IncrementGraphToken());
        AssertEquals("f", termAtt.ToString());
        AssertFalse(graph.IncrementGraph());
        AssertEquals(6, graph.CachedTokenCount());
        AssertTrue(graph.IncrementBaseToken());
        AssertEquals("c", termAtt.ToString());
        AssertEquals(0, posIncAtt.GetPositionIncrement());
        AssertTrue(graph.IncrementGraphToken());
        AssertEquals("d", termAtt.ToString());
        AssertFalse(graph.IncrementGraph());
        AssertEquals(6, graph.CachedTokenCount());
        AssertTrue(graph.IncrementBaseToken());
        AssertEquals("d", termAtt.ToString());
        AssertTrue(graph.IncrementGraphToken());
        AssertEquals("e", termAtt.ToString());
        AssertTrue(graph.IncrementGraphToken());
        AssertEquals("g", termAtt.ToString());
        AssertTrue(graph.IncrementGraph());
        AssertEquals("d", termAtt.ToString());
        AssertTrue(graph.IncrementGraphToken());
        AssertEquals("e", termAtt.ToString());
        AssertTrue(graph.IncrementGraphToken());
        AssertEquals("h", termAtt.ToString());
        AssertTrue(graph.IncrementGraph());
        AssertEquals("d", termAtt.ToString());
        AssertTrue(graph.IncrementGraphToken());
        AssertEquals("f", termAtt.ToString());
        AssertTrue(graph.IncrementGraphToken());
        AssertEquals("j", termAtt.ToString());
        AssertFalse(graph.IncrementGraph());
        AssertEquals(8, graph.CachedTokenCount());
        AssertTrue(graph.IncrementBaseToken());
        AssertEquals("e", termAtt.ToString());
        AssertTrue(graph.IncrementGraphToken());
        AssertEquals("g", termAtt.ToString());
        AssertTrue(graph.IncrementGraphToken());
        AssertEquals("i", termAtt.ToString());
        AssertTrue(graph.IncrementGraphToken());
        AssertEquals("j", termAtt.ToString());
        AssertTrue(graph.IncrementGraph());
        AssertEquals("e", termAtt.ToString());
        AssertTrue(graph.IncrementGraphToken());
        AssertEquals("h", termAtt.ToString());
        AssertFalse(graph.IncrementGraph());
        AssertEquals(8, graph.CachedTokenCount());
        AssertTrue(graph.IncrementBaseToken());
        AssertEquals("f", termAtt.ToString());
        AssertTrue(graph.IncrementGraphToken());
        AssertEquals("j", termAtt.ToString());
        AssertTrue(graph.IncrementGraphToken());
        AssertEquals("k", termAtt.ToString());
        AssertFalse(graph.IncrementGraphToken());
        AssertFalse(graph.IncrementGraph());
        AssertEquals(8, graph.CachedTokenCount());
        AssertTrue(graph.IncrementBaseToken());
        AssertEquals("g", termAtt.ToString());
        AssertTrue(graph.IncrementGraphToken());
        AssertEquals("i", termAtt.ToString());
        AssertFalse(graph.IncrementGraph());
        AssertEquals(8, graph.CachedTokenCount());
        AssertTrue(graph.IncrementBaseToken());
        AssertEquals("h", termAtt.ToString());
        AssertFalse(graph.IncrementGraph());
        AssertEquals(8, graph.CachedTokenCount());
        AssertTrue(graph.IncrementBaseToken());
        AssertTrue(graph.IncrementBaseToken());
        AssertTrue(graph.IncrementBaseToken());
        AssertEquals("k", termAtt.ToString());
        AssertFalse(graph.IncrementGraphToken());
        AssertEquals(0, graph.GetTrailingPositions());
        AssertFalse(graph.IncrementGraph());
        AssertFalse(graph.IncrementBaseToken());
        AssertEquals(8, graph.CachedTokenCount());
    }

    public virtual void TestTrailingPositions()
    {
        // a/b:2 c _
        CannedTokenStream cts = new CannedTokenStream(1, 5, new Token("a", 0, 1), new Token("b", 0, 0, 1, 2), new Token("c", 1, 2, 3));
        GraphTokenFilter gts = new TestFilter(cts);
        AssertFalse(gts.IncrementGraph());
        AssertTrue(gts.IncrementBaseToken());
        AssertTrue(gts.IncrementGraphToken());
        AssertFalse(gts.IncrementGraphToken());
        AssertEquals(1, gts.GetTrailingPositions());
        AssertFalse(gts.IncrementGraph());
        AssertTrue(gts.IncrementBaseToken());
        AssertFalse(gts.IncrementGraphToken());
        AssertEquals(1, gts.GetTrailingPositions());
        AssertFalse(gts.IncrementGraph());
    }

    public virtual void TestMaximumGraphCacheSize()
    {
        Token[] tokens = new Token[GraphTokenFilter.MAX_TOKEN_CACHE_SIZE + 5];
        for (int i = 0; i < GraphTokenFilter.MAX_TOKEN_CACHE_SIZE + 5; i++)
        {
            tokens[i] = new Token("a", 1, i * 2, i * 2 + 1);
        }

        GraphTokenFilter gts = new TestFilter(new CannedTokenStream(tokens));
        Exception e = ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            gts.Reset();
            gts.IncrementBaseToken();
            while (true)
            {
                gts.IncrementGraphToken();
            }
        }));
        AssertEquals("Too many cached tokens (> 100)", e.GetMessage());
        gts.Reset();
        // after reset, the cache should be cleared and so we can read ahead once more
        gts.IncrementBaseToken();
        gts.IncrementGraphToken();
    }

    public virtual void TestGraphPathCountLimits()
    {
        Token[] tokens = new Token[50];
        tokens[0] = new Token("term", 1, 0, 1);
        tokens[1] = new Token("term1", 1, 2, 3);
        for (int i = 2; i < 50; i++)
        {
            tokens[i] = new Token("term" + i, i % 2, 2, 3);
        }

        Exception e = ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            GraphTokenFilter graph = new TestFilter(new CannedTokenStream(tokens));
            graph.Reset();
            graph.IncrementBaseToken();
            for (int i = 0; i < 10; i++)
            {
                graph.IncrementGraphToken();
            }

            while (graph.IncrementGraph())
            {
                for (int i = 0; i < 10; i++)
                {
                    graph.IncrementGraphToken();
                }
            }
        }));
        AssertEquals("Too many graph paths (> 1000)", e.GetMessage());
    }
}