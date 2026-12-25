using Lucene.Index;
using Lucene.Search;

namespace Lucene.Queries.Function;

public class TestFunctionRangeQuery : FunctionTestSetup
{
    internal IndexReader indexReader;
    internal IndexSearcher indexSearcher;
    [BeforeClass]
    public static void BeforeClass()
    {
        // doMultiSegment
        CreateIndex(true);
    }

    public TestFunctionRangeQuery()
    {
        Before();
    }

    protected virtual void Before()
    {
        indexReader = DirectoryReader.Open(dir);
        indexSearcher = NewSearcher(indexReader);
    }

    public override void Dispose()
    {
        indexReader.Dispose();
        base.Dispose();
    }

    public virtual void TestRangeInt()
    {
        DoTestRange(IntValuesource);
    }

    public virtual void TestRangeIntMultiValued()
    {
        DoTestRange(IntMvMaxValuesource);
        DoTestRange(IntMvMinValuesource);
    }

    public virtual void TestRangeFloat()
    {
        DoTestRange(FloatValuesource);
    }

    public virtual void TestRangeFloatMultiValued()
    {
        DoTestRange(FloatMvMaxValuesource);
        DoTestRange(FloatMvMinValuesource);
    }

    private void DoTestRange(ValueSource valueSource)
    {
        Query rangeQuery = new FunctionRangeQuery(valueSource, 2, 4, true, false);
        ScoreDoc[] scoreDocs = indexSearcher.Search(rangeQuery, NDocs).scoreDocs;
        ExpectScores(scoreDocs, 3, 2);
        rangeQuery = new FunctionRangeQuery(valueSource, 2, 4, false, true);
        scoreDocs = indexSearcher.Search(rangeQuery, NDocs).scoreDocs;
        ExpectScores(scoreDocs, 4, 3);
    }

    public virtual void TestDeleted()
    {
        DoTestDeleted(IntValuesource);
    }

    public virtual void TestDeletedMultiValued()
    {
        DoTestDeleted(IntMvMaxValuesource);
        DoTestDeleted(IntMvMinValuesource);
    }

    private void DoTestDeleted(ValueSource valueSource)
    {
        // We delete doc with #3. Note we don't commit it to disk; we search using a near real-time
        // reader.
        IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig(null));
        try
        {
            writer.DeleteDocuments(new FunctionRangeQuery(valueSource, 3, 3, true, true)); // delete the one with #3
            if (Asserts.Enabled && !writer.HasDeletions())
                throw new InvalidOperationException("writer.HasDeletions()");
            using (IndexReader indexReader2 = DirectoryReader.Open(writer))
            {
                IndexSearcher indexSearcher2 = new IndexSearcher(indexReader2);
                TopDocs topDocs = indexSearcher2.Search(new FunctionRangeQuery(valueSource, 3, 4, true, true), NDocs);
                // missing #3 because it's deleted
                ExpectScores(topDocs.scoreDocs, 4);
            }
        }
        finally
        {
            writer.Rollback();
            writer.Dispose();
        }
    }

    public virtual void TestExplain()
    {
        Query rangeQuery = new FunctionRangeQuery(IntValuesource, 2, 2, true, true);
        ScoreDoc[] scoreDocs = indexSearcher.Search(rangeQuery, NDocs).scoreDocs;
        Explanation explain = indexSearcher.Explain(rangeQuery, scoreDocs[0].doc);
        // Just validate it looks reasonable
        AssertEquals("2.0 = frange(int(" + IntFieldName + ")):[2 TO 2]\n" + "  2.0 = int(" + IntFieldName + ")=2\n", explain.ToString());
    }

    public virtual void TestExplainMultiValued()
    {
        Query rangeQuery = new FunctionRangeQuery(IntMvMinValuesource, 2, 2, true, true);
        ScoreDoc[] scoreDocs = indexSearcher.Search(rangeQuery, NDocs).scoreDocs;
        Explanation explain = indexSearcher.Explain(rangeQuery, scoreDocs[0].doc);
        // Just validate it looks reasonable
        AssertEquals("2.0 = frange(int(" + IntFieldMvMin + ",MIN)):[2 TO 2]\n" + "  2.0 = int(" + IntFieldMvMin + ",MIN)=2\n", explain.ToString());
    }

    public virtual void TestTwoRangeQueries()
    {
        Query rq1 = new FunctionRangeQuery(IntValuesource, 2, 4, true, true);
        Query rq2 = new FunctionRangeQuery(IntValuesource, 8, 10, true, true);
        Query bq = new BooleanQuery.Builder().Add(rq1, Occur.Should).Add(rq2, Occur.Should).Build();
        ScoreDoc[] scoreDocs = indexSearcher.Search(bq, NDocs).scoreDocs;
        ExpectScores(scoreDocs, 10, 9, 8, 4, 3, 2);
    }

    private void ExpectScores(ScoreDoc[] scoreDocs, params int[] docScores)
    {
        AssertEquals(docScores.Length, scoreDocs.Length);
        for (int i = 0; i < docScores.Length; i++)
        {
            AssertEquals(docScores[i], scoreDocs[i].score, 0.0);
        }
    }
}
