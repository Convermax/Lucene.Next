using J2N;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Search;
using static Lucene.Queries.Function.FunctionMatchQuery;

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
