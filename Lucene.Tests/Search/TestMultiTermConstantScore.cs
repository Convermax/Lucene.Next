using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;

namespace Lucene.Search;

public class TestMultiTermConstantScore : TestBaseRangeFilter
{
    /// <summary>
    /// threshold for comparing floats
    /// </summary>
    public static readonly float ScoreCompThresh = 1E-6F;
    public static readonly HashSet<RewriteMethod> ConstantScoreRewrites = Set.Of(MultiTermQuery.ConstantScoreRewrite, MultiTermQuery.ConstantScoreBlendedRewrite);
    internal static Directory small;
    internal static IndexReader reader;
    public new static void AssertEquals(string m, int e, int a)
    {
        JUnitAssert.AssertEquals(m, e, a);
    }

    public TestMultiTermConstantScore()
    {
        string[] data = new string[]
        {
            "A 1 2 3 4 5 6",
            "Z       4 5 6",
            null,
            "B   2   4 5 6",
            "Y     3   5 6",
            null,
            "C     3     6",
            "X       4 5 6"
        };
        small = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false));
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), small, iwc);
        FieldType customType = new FieldType(TextField.TypeStored);
        customType.IsTokenized = false;
        for (int i = 0; i < data.Length; i++)
        {
            Document doc = new Document();
            doc.Add(NewField("id", Convert.ToString(i), customType)); // Field.Keyword("id",String.valueOf(i)));
            // Field.Keyword("all","all"));
            doc.Add(NewField("all", "all", customType));
            if (null != data[i])
            {
                // Field.Text("data",data[i]));
                doc.Add(NewTextField("data", data[i], Field.Store.Yes));
            }

            writer.AddDocument(doc);
        }

        reader = writer.GetReader();
        writer.Dispose();
    }

    public override void Dispose()
    {
        base.Dispose();
        reader.Dispose();
        small.Dispose();
        reader = null;
        small = null;
    }

    /// <summary>
    /// macro for readability
    /// </summary>
    public static Query Csrq(string f, string l, string h, bool il, bool ih, RewriteMethod method)
    {
        TermRangeQuery query = TermRangeQuery.NewStringRange(f, l, h, il, ih, method);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: query=" + query + " method=" + method);
        }

        return query;
    }

    /// <summary>
    /// macro for readability
    /// </summary>
    public static Query Cspq(Term prefix, RewriteMethod method)
    {
        return new PrefixQuery(prefix, method);
    }

    /// <summary>
    /// macro for readability
    /// </summary>
    public static Query Cswcq(Term wild, RewriteMethod method)
    {
        return new WildcardQuery(wild, method);
    }

    public virtual void TestBasics()
    {
        foreach (RewriteMethod rw in ConstantScoreRewrites)
        {
            QueryUtils.Check(Csrq("data", "1", "6", T, T, rw));
            QueryUtils.Check(Csrq("data", "A", "Z", T, T, rw));
            QueryUtils.CheckUnequal(Csrq("data", "1", "6", T, T, rw), Csrq("data", "A", "Z", T, T, rw));
            QueryUtils.Check(Cspq(new Term("data", "p*u?"), rw));
            QueryUtils.CheckUnequal(Cspq(new Term("data", "pre*"), rw), Cspq(new Term("data", "pres*"), rw));
            QueryUtils.Check(Cswcq(new Term("data", "p"), rw));
            QueryUtils.CheckUnequal(Cswcq(new Term("data", "pre*n?t"), rw), Cswcq(new Term("data", "pr*t?j"), rw));
        }
    }

    public virtual void TestEqualScores()
    {
        IndexSearcher search = NewSearcher(reader);
        ScoreDoc[] result;
        result = search.Search(Csrq("data", "1", "6", T, T, MultiTermQuery.ConstantScoreBlendedRewrite), 1000).ScoreDocs;
        int numHits = result.Length;
        AssertEquals("wrong number of results", 6, numHits);
        float score = result[0].Score;
        for (int i = 1; i < numHits; i++)
        {
            AssertEquals("score for " + i + " was not the same", score, result[i].Score, ScoreCompThresh);
        }

        result = search.Search(Csrq("data", "1", "6", T, T, MultiTermQuery.ConstantScoreBooleanRewrite), 1000).ScoreDocs;
        numHits = result.Length;
        AssertEquals("wrong number of results", 6, numHits);
        for (int i = 0; i < numHits; i++)
        {
            AssertEquals("score for " + i + " was not the same", score, result[i].Score, ScoreCompThresh);
        }

        result = search.Search(Csrq("data", "1", "6", T, T, MultiTermQuery.ConstantScoreRewrite), 1000).ScoreDocs;
        numHits = result.Length;
        AssertEquals("wrong number of results", 6, numHits);
        for (int i = 0; i < numHits; i++)
        {
            AssertEquals("score for " + i + " was not the same", score, result[i].Score, ScoreCompThresh);
        }
    }

    // return a CSQ!
    public virtual void TestEqualScoresWhenNoHits()
    {
        IndexSearcher search = NewSearcher(reader);
        ScoreDoc[] result;
        TermQuery dummyTerm = new TermQuery(new Term("data", "1"));
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        // hits one doc
        bq.Add(dummyTerm, Occur.Should);
        bq.Add(Csrq("data", "#", "#", T, T, MultiTermQuery.ConstantScoreBlendedRewrite), Occur.Should); // hits no docs
        result = search.Search(bq.Build(), 1000).ScoreDocs;
        int numHits = result.Length;
        AssertEquals("wrong number of results", 1, numHits);
        float score = result[0].Score;
        for (int i = 1; i < numHits; i++)
        {
            AssertEquals("score for " + i + " was not the same", score, result[i].Score, ScoreCompThresh);
        }

        bq = new BooleanQuery.Builder();
        // hits one doc
        bq.Add(dummyTerm, Occur.Should);
        bq.Add(Csrq("data", "#", "#", T, T, MultiTermQuery.ConstantScoreBooleanRewrite), Occur.Should); // hits no docs
        result = search.Search(bq.Build(), 1000).ScoreDocs;
        numHits = result.Length;
        AssertEquals("wrong number of results", 1, numHits);
        for (int i = 0; i < numHits; i++)
        {
            AssertEquals("score for " + i + " was not the same", score, result[i].Score, ScoreCompThresh);
        }

        bq = new BooleanQuery.Builder();
        // hits one doc
        bq.Add(dummyTerm, Occur.Should);
        bq.Add(Csrq("data", "#", "#", T, T, MultiTermQuery.ConstantScoreRewrite), Occur.Should); // hits no docs
        result = search.Search(bq.Build(), 1000).ScoreDocs;
        numHits = result.Length;
        AssertEquals("wrong number of results", 1, numHits);
        for (int i = 0; i < numHits; i++)
        {
            AssertEquals("score for " + i + " was not the same", score, result[i].Score, ScoreCompThresh);
        }
    }

    public virtual void TestBooleanOrderUnAffected()
    {
        IndexSearcher search = NewSearcher(reader);
        foreach (RewriteMethod rw in ConstantScoreRewrites)
        {
            Query rq = TermRangeQuery.NewStringRange("data", "1", "4", T, T, rw);
            ScoreDoc[] expected = search.Search(rq, 1000).ScoreDocs;
            int numHits = expected.Length;
            BooleanQuery.Builder q = new BooleanQuery.Builder();
            // T, F);
            q.Add(rq, Occur.Must);
            // T, F);
            q.Add(Csrq("data", "1", "6", T, T, rw), Occur.Must);
            ScoreDoc[] actual = search.Search(q.Build(), 1000).ScoreDocs;
            AssertEquals("wrong number of hits", numHits, actual.Length);
            for (int i = 0; i < numHits; i++)
            {
                AssertEquals("mismatch in docid for hit#" + i, expected[i].Doc, actual[i].Doc);
            }
        }
    }

    public virtual void TestRangeQueryId()
    {
        IndexReader reader = signedIndexReader;
        IndexSearcher search = NewSearcher(reader);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: reader=" + reader);
        }

        int medId = ((maxId - minId) / 2);
        string minIP = Pad(minId);
        string maxIP = Pad(maxId);
        string medIP = Pad(medId);
        int numDocs = reader.NumDocs;
        AssertEquals("num of docs", numDocs, 1 + maxId - minId);
        ScoreDoc[] result;
        foreach (RewriteMethod rw in ConstantScoreRewrites)
        {
            result = search.Search(Csrq("id", minIP, maxIP, T, T, rw), numDocs).ScoreDocs;
            AssertEquals("find all", numDocs, result.Length);
            result = search.Search(Csrq("id", minIP, maxIP, T, F, rw), numDocs).ScoreDocs;
            AssertEquals("all but last", numDocs - 1, result.Length);
            result = search.Search(Csrq("id", minIP, maxIP, F, T, rw), numDocs).ScoreDocs;
            AssertEquals("all but first", numDocs - 1, result.Length);
            result = search.Search(Csrq("id", minIP, maxIP, F, F, rw), numDocs).ScoreDocs;
            AssertEquals("all but ends", numDocs - 2, result.Length);
            result = search.Search(Csrq("id", medIP, maxIP, T, T, rw), numDocs).ScoreDocs;
            AssertEquals("med and up", 1 + maxId - medId, result.Length);
            result = search.Search(Csrq("id", minIP, medIP, T, T, rw), numDocs).ScoreDocs;
            AssertEquals("up to med", 1 + medId - minId, result.Length);
            result = search.Search(Csrq("id", minIP, null, T, F, rw), numDocs).ScoreDocs;
            AssertEquals("min and up", numDocs, result.Length);
            result = search.Search(Csrq("id", null, maxIP, F, T, rw), numDocs).ScoreDocs;
            AssertEquals("max and down", numDocs, result.Length);
            result = search.Search(Csrq("id", minIP, null, F, F, rw), numDocs).ScoreDocs;
            AssertEquals("not min, but up", numDocs - 1, result.Length);
            result = search.Search(Csrq("id", null, maxIP, F, F, rw), numDocs).ScoreDocs;
            AssertEquals("not max, but down", numDocs - 1, result.Length);
            result = search.Search(Csrq("id", medIP, maxIP, T, F, rw), numDocs).ScoreDocs;
            AssertEquals("med and up, not max", maxId - medId, result.Length);
            result = search.Search(Csrq("id", minIP, medIP, F, T, rw), numDocs).ScoreDocs;
            AssertEquals("not min, up to med", medId - minId, result.Length);
            result = search.Search(Csrq("id", minIP, minIP, F, F, rw), numDocs).ScoreDocs;
            AssertEquals("min,min,F,F", 0, result.Length);
            result = search.Search(Csrq("id", medIP, medIP, F, F, rw), numDocs).ScoreDocs;
            AssertEquals("med,med,F,F", 0, result.Length);
            result = search.Search(Csrq("id", maxIP, maxIP, F, F, rw), numDocs).ScoreDocs;
            AssertEquals("max,max,F,F", 0, result.Length);
            result = search.Search(Csrq("id", minIP, minIP, T, T, rw), numDocs).ScoreDocs;
            AssertEquals("min,min,T,T", 1, result.Length);
            result = search.Search(Csrq("id", null, minIP, F, T, rw), numDocs).ScoreDocs;
            AssertEquals("nul,min,F,T", 1, result.Length);
            result = search.Search(Csrq("id", maxIP, maxIP, T, T, rw), numDocs).ScoreDocs;
            AssertEquals("max,max,T,T", 1, result.Length);
            result = search.Search(Csrq("id", maxIP, null, T, F, rw), numDocs).ScoreDocs;
            AssertEquals("max,nul,T,T", 1, result.Length);
            result = search.Search(Csrq("id", medIP, medIP, T, T, rw), numDocs).ScoreDocs;
            AssertEquals("med,med,T,T", 1, result.Length);
        }
    }

    public virtual void TestRangeQueryRand()
    {
        IndexReader reader = signedIndexReader;
        IndexSearcher search = NewSearcher(reader);
        string minRP = Pad(signedIndexDir.minR);
        string maxRP = Pad(signedIndexDir.maxR);
        int numDocs = reader.NumDocs;
        AssertEquals("num of docs", numDocs, 1 + maxId - minId);
        ScoreDoc[] result;
        foreach (RewriteMethod rw in ConstantScoreRewrites)
        {
            result = search.Search(Csrq("rand", minRP, maxRP, T, T, rw), numDocs).ScoreDocs;
            AssertEquals("find all", numDocs, result.Length);
            result = search.Search(Csrq("rand", minRP, maxRP, T, F, rw), numDocs).ScoreDocs;
            AssertEquals("all but biggest", numDocs - 1, result.Length);
            result = search.Search(Csrq("rand", minRP, maxRP, F, T, rw), numDocs).ScoreDocs;
            AssertEquals("all but smallest", numDocs - 1, result.Length);
            result = search.Search(Csrq("rand", minRP, maxRP, F, F, rw), numDocs).ScoreDocs;
            AssertEquals("all but extremes", numDocs - 2, result.Length);
            result = search.Search(Csrq("rand", minRP, null, T, F, rw), numDocs).ScoreDocs;
            AssertEquals("smallest and up", numDocs, result.Length);
            result = search.Search(Csrq("rand", null, maxRP, F, T, rw), numDocs).ScoreDocs;
            AssertEquals("biggest and down", numDocs, result.Length);
            result = search.Search(Csrq("rand", minRP, null, F, F, rw), numDocs).ScoreDocs;
            AssertEquals("not smallest, but up", numDocs - 1, result.Length);
            result = search.Search(Csrq("rand", null, maxRP, F, F, rw), numDocs).ScoreDocs;
            AssertEquals("not biggest, but down", numDocs - 1, result.Length);
            result = search.Search(Csrq("rand", minRP, minRP, F, F, rw), numDocs).ScoreDocs;
            AssertEquals("min,min,F,F", 0, result.Length);
            result = search.Search(Csrq("rand", maxRP, maxRP, F, F, rw), numDocs).ScoreDocs;
            AssertEquals("max,max,F,F", 0, result.Length);
            result = search.Search(Csrq("rand", minRP, minRP, T, T, rw), numDocs).ScoreDocs;
            AssertEquals("min,min,T,T", 1, result.Length);
            result = search.Search(Csrq("rand", null, minRP, F, T, rw), numDocs).ScoreDocs;
            AssertEquals("nul,min,F,T", 1, result.Length);
            result = search.Search(Csrq("rand", maxRP, maxRP, T, T, rw), numDocs).ScoreDocs;
            AssertEquals("max,max,T,T", 1, result.Length);
            result = search.Search(Csrq("rand", maxRP, null, T, F, rw), numDocs).ScoreDocs;
            AssertEquals("max,nul,T,T", 1, result.Length);
        }
    }
}
