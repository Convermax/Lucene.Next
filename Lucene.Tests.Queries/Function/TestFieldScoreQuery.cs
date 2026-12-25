using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Search;

namespace Lucene.Queries.Function;

public class TestFieldScoreQuery : FunctionTestSetup
{
    [BeforeClass]
    public static void BeforeClass()
    {
        CreateIndex(true);
    }

    /// <summary>
    /// Test that FieldScoreQuery of Type.INT returns docs in expected order.
    /// </summary>
    public virtual void TestRankInt()
    {
        DoTestRank(IntValuesource);
    }

    public virtual void TestRankIntMultiValued()
    {
        DoTestRank(IntMvMaxValuesource);
        DoTestRank(IntMvMinValuesource);
    }

    /// <summary>
    /// Test that FieldScoreQuery of Type.FLOAT returns docs in expected order.
    /// </summary>
    public virtual void TestRankFloat()
    {
        // same values, but in flot format
        DoTestRank(FloatValuesource);
    }

    public virtual void TestRankFloatMultiValued()
    {
        // same values, but in flot format
        DoTestRank(FloatMvMaxValuesource);
        DoTestRank(FloatMvMinValuesource);
    }

    // Test that FieldScoreQuery returns docs in expected order.
    private void DoTestRank(ValueSource valueSource)
    {
        Query functionQuery = GetFunctionQuery(valueSource);
        IndexReader r = DirectoryReader.Open(dir);
        IndexSearcher s = NewSearcher(r);
        Log("test: " + functionQuery);
        QueryUtils.Check(Random(), functionQuery, s);
        ScoreDoc[] h = s.Search(functionQuery, 1000).ScoreDocs;
        AssertEquals("All docs should be matched!", NDocs, h.Length);
        // greater than all ids of docs in this test
        string prevID = "ID" + (NDocs + 1);
        for (int i = 0; i < h.Length; i++)
        {
            string resID = s.GetStoredFields().GetDocument(h[i].Doc)[IdField];
            Log(i + ".   score=" + h[i].Score + "  -  " + resID);
            Log(s.Explain(functionQuery, h[i].Doc));
            AssertTrue("res id " + resID + " should be < prev res id " + prevID, string.CompareOrdinal(resID, prevID) < 0);
            prevID = resID;
        }

        r.Dispose();
    }

    /// <summary>
    /// Test that FieldScoreQuery of Type.INT returns the expected scores.
    /// </summary>
    public virtual void TestExactScoreInt()
    {
        DoTestExactScore(IntValuesource);
    }

    public virtual void TestExactScoreIntMultiValued()
    {
        DoTestExactScore(IntMvMaxValuesource);
        DoTestExactScore(IntMvMinValuesource);
    }

    /// <summary>
    /// Test that FieldScoreQuery of Type.FLOAT returns the expected scores.
    /// </summary>
    public virtual void TestExactScoreFloat()
    {
        // same values, but in flot format
        DoTestExactScore(FloatValuesource);
    }

    public virtual void TestExactScoreFloatMultiValued()
    {
        // same values, but in flot format
        DoTestExactScore(FloatMvMaxValuesource);
        DoTestExactScore(FloatMvMinValuesource);
    }

    // Test that FieldScoreQuery returns docs with expected score.
    private void DoTestExactScore(ValueSource valueSource)
    {
        Query functionQuery = GetFunctionQuery(valueSource);
        IndexReader r = DirectoryReader.Open(dir);
        IndexSearcher s = NewSearcher(r);
        TopDocs td = s.Search(functionQuery, 1000);
        AssertEquals("All docs should be matched!", NDocs, td.TotalHits.Value);
        ScoreDoc[] sd = td.ScoreDocs;
        foreach (ScoreDoc aSd in sd)
        {
            float score = aSd.Score;
            Log(s.Explain(functionQuery, aSd.Doc));
            string id = s.IndexReader.GetStoredFields().GetDocument(aSd.Doc)[IdField];
            // "ID7" --> 7.0
            float expectedScore = ExpectedFieldScore(id);
            AssertEquals("score of " + id + " should be " + expectedScore + " != " + score, expectedScore, score, TestScoreToleranceDelta);
        }

        r.Dispose();
    }

    protected virtual Query GetFunctionQuery(ValueSource valueSource)
    {
        if (Random().NextBoolean())
        {
            return new FunctionQuery(valueSource);
        }
        else
        {
            // 1 is the lowest value
            int? lower = (Random().NextBoolean() ? null : 1);
            // NDocs is the highest value
            int? upper = (Random().NextBoolean() ? null : NDocs);
            return new FunctionRangeQuery(valueSource, lower, upper, true, true); // will match all docs based on the indexed data
        }
    }
}
