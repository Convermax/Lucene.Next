using Lucene.Documents;
using Lucene.Index;
using Lucene.Search.Similarities;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestIndriAndQuery : LuceneTestCase
{
    /// <summary>
    /// threshold for comparing floats
    /// </summary>
    public static readonly float ScoreCompThresh = 0.0000F;
    public Similarity sim = new IndriDirichletSimilarity();
    public Directory index;
    public IndexReader r;
    public IndexSearcher s;
    public override void SetUp()
    {
        base.SetUp();
        index = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, true, MockTokenFilter.EnglishStopset));
        iwc.Similarity = sim;
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), index, iwc);
        // Query is "President Washington"
        {
            Document d1 = new Document();
            d1.Add(NewField("id", "d1", TextField.TypeStored));
            d1.Add(NewTextField("body", "President Washington was the first leader of the US", Field.Store.Yes));
            writer.AddDocument(d1);
        }

        {
            Document d2 = new Document();
            d2.Add(NewField("id", "d2", TextField.TypeStored));
            d2.Add(NewTextField("body", "The president is head of the executive branch of government", Field.Store.Yes));
            writer.AddDocument(d2);
        }

        {
            Document d3 = new Document();
            d3.Add(NewField("id", "d3", TextField.TypeStored));
            d3.Add(NewTextField("body", "George Washington was a general in the Revolutionary War", Field.Store.Yes));
            writer.AddDocument(d3);
        }

        {
            Document d4 = new Document();
            d4.Add(NewField("id", "d4", TextField.TypeStored));
            d4.Add(NewTextField("body", "A company or college can have a president", Field.Store.Yes));
            writer.AddDocument(d4);
        }

        writer.ForceMerge(1);
        r = GetOnlyLeafReader(writer.GetReader());
        writer.Dispose();
        s = new IndexSearcher(r);
        s.Similarity = sim;
    }

    public override void Dispose()
    {
        r.Dispose();
        index.Dispose();
        base.Dispose();
    }

    public virtual void TestSimpleQuery1()
    {
        BooleanClause clause1 = new BooleanClause(Tq("body", "george"), Occur.Should);
        BooleanClause clause2 = new BooleanClause(Tq("body", "washington"), Occur.Should);
        IndriAndQuery q = new IndriAndQuery(Arrays.AsList(clause1, clause2));
        ScoreDoc[] h = s.Search(q, 1000).ScoreDocs;
        try
        {
            AssertEquals("2 docs should match " + q.ToString(), 2, h.Length);
        }
        catch (Exception)
        {
            PrintHits("testSimpleEqualScores1", h, s);
            throw;
        }
    }

    public virtual void TestSimpleQuery2()
    {
        BooleanClause clause1 = new BooleanClause(Tq("body", "president"), Occur.Should);
        BooleanClause clause2 = new BooleanClause(Tq("body", "washington"), Occur.Should);
        IndriAndQuery q = new IndriAndQuery(Arrays.AsList(clause1, clause2));
        ScoreDoc[] h = s.Search(q, 1000).ScoreDocs;
        try
        {
            AssertEquals("all docs should match " + q.ToString(), 4, h.Length);
        }
        catch (Exception)
        {
            PrintHits("testSimpleEqualScores1", h, s);
            throw;
        }
    }

    /// <summary>
    /// macro
    /// </summary>
    protected virtual Query Tq(string f, string t)
    {
        return new TermQuery(new Term(f, t));
    }

    /// <summary>
    /// macro
    /// </summary>
    protected virtual Query Tq(string f, string t, float b)
    {
        Query q = Tq(f, t);
        return new BoostQuery(q, b);
    }

    protected virtual void PrintHits(string test, ScoreDoc[] h, IndexSearcher searcher)
    {
        JavaSystem.Err.Println("------- " + test + " -------");
        StoredFields storedFields = searcher.GetStoredFields();
        for (int i = 0; i < h.Length; i++)
        {
            Document d = storedFields.GetDocument(h[i].Doc);
            float score = h[i].Score;
            JavaSystem.Err.Println("#" + i + ": " + score + " - " + d["body"]);
        }
    }
}
