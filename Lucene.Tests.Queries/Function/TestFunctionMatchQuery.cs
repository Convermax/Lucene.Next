using static Lucene.Queries.Function.FunctionMatchQuery;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Search;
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

namespace Lucene.Queries.Function;
public class TestFunctionMatchQuery : FunctionTestSetup
{
    internal static IndexReader reader;
    internal static IndexSearcher searcher;
    private static readonly DoubleValuesSource @in = DoubleValuesSource.FromFloatField(FLOAT_FIELD);
    [BeforeClass]
    public static void BeforeClass()
    {
        CreateIndex(true);
        reader = DirectoryReader.Open(dir);
        searcher = new IndexSearcher(reader);
    }

    [AfterClass]
    public static void AfterClass()
    {
        reader.Dispose();
    }

    public virtual void TestRangeMatching()
    {
        FunctionMatchQuery fmq = new FunctionMatchQuery(@in, ((d) => d >= 2 && d < 4));
        TopDocs docs = searcher.Search(fmq, 10);
        AssertEquals(2, docs.totalHits.value);
        AssertEquals(9, docs.scoreDocs[0].doc);
        AssertEquals(13, docs.scoreDocs[1].doc);
        QueryUtils.Check(Random(), fmq, searcher, Rarely());
    }

    public virtual void TestTwoPhaseIteratorMatchCost()
    {
        Func<double, bool> predicate = ((_) => true);
        // should use default match cost
        FunctionMatchQuery fmq = new FunctionMatchQuery(@in, predicate);
        AssertEquals(DEFAULT_MATCH_COST, GetMatchCost(fmq), 0.1);
        // should use client defined match cost
        fmq = new FunctionMatchQuery(@in, predicate, 200);
        AssertEquals(200, GetMatchCost(fmq), 0.1);
    }

    private static float GetMatchCost(FunctionMatchQuery fmq)
    {
        LeafReaderContext ctx = reader.Leaves()[0];
        return fmq.CreateWeight(searcher, ScoreMode.TOP_DOCS, 1).Scorer(ctx).TwoPhaseIterator().MatchCost();
    }
}