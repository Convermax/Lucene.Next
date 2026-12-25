using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Search;
using static Lucene.Queries.Function.FunctionMatchQuery;

namespace Lucene.Queries.Function;

public class TestFunctionMatchQuery : FunctionTestSetup
{
    internal static IndexReader reader;
    internal static IndexSearcher searcher;
    private static readonly DoubleValuesSource @in = DoubleValuesSource.FromFloatField(FloatFieldName);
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
        FunctionMatchQuery fmq = new FunctionMatchQuery(@in, (d) => d >= 2 && d < 4);
        TopDocs docs = searcher.Search(fmq, 10);
        AssertEquals(2, docs.TotalHits.Value);
        AssertEquals(9, docs.ScoreDocs[0].Doc);
        AssertEquals(13, docs.ScoreDocs[1].Doc);
        QueryUtils.Check(Random(), fmq, searcher, Rarely());
    }

    public virtual void TestTwoPhaseIteratorMatchCost()
    {
        Func<double, bool> predicate = (_) => true;
        // should use default match cost
        FunctionMatchQuery fmq = new FunctionMatchQuery(@in, predicate);
        AssertEquals(DefaultMatchCost, GetMatchCost(fmq), 0.1);
        // should use client defined match cost
        fmq = new FunctionMatchQuery(@in, predicate, 200);
        AssertEquals(200, GetMatchCost(fmq), 0.1);
    }

    private static float GetMatchCost(FunctionMatchQuery fmq)
    {
        LeafReaderContext ctx = reader.Leaves[0];
        return fmq.CreateWeight(searcher, ScoreMode.TopDocs, 1).GetScorer(ctx).GetTwoPhaseIterator().MatchCost;
    }
}
