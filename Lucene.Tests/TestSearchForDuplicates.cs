using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;

namespace Lucene;

public class TestSearchForDuplicates : LuceneTestCase
{
    internal static readonly string PriorityField = "priority";
    internal static readonly string IdField = "id";
    internal static readonly string HighPriority = "high";
    internal static readonly string MedPriority = "medium";
    internal static readonly string LowPriority = "low";
    /// <summary>
    /// This test compares search results when using and not using compound files.
    ///
    /// <p>TODO: There is rudimentary search result validation as well, but it is simply based on
    /// asserting the output observed in the old test case, without really knowing if the output is
    /// correct. Someone needs to validate this output and make any changes to the checkHits method.
    /// </summary>
    public virtual void TestRun()
    {
        StringWriter sw = new StringWriter();
        int MAX_DOCS = AtLeast(225);
        DoTest(Random(), sw, false, MAX_DOCS);
        sw.Dispose();
        string multiFileOutput = sw.ToString();
        sw = new StringWriter();
        DoTest(Random(), sw, true, MAX_DOCS);
        sw.Dispose();
        string singleFileOutput = sw.ToString();
        AssertEquals(multiFileOutput, singleFileOutput);
    }

    private void DoTest(Random random, TextWriter @out, bool useCompoundFiles, int MAX_DOCS)
    {
        Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(random);
        IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        conf.Codec.CompoundFormat.ShouldUseCompoundFile = useCompoundFiles;
        IndexWriter writer = new IndexWriter(directory, conf);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: now build index MAX_DOCS=" + MAX_DOCS);
        }

        for (int j = 0; j < MAX_DOCS; j++)
        {
            Document d = new Document();
            d.Add(NewTextField(PriorityField, HighPriority, Field.Store.Yes));
            d.Add(new StoredField(IdField, j));
            d.Add(new NumericDocValuesField(IdField, j));
            writer.AddDocument(d);
        }

        writer.Dispose();
        // try a search without OR
        IndexReader reader = DirectoryReader.Open(directory);
        IndexSearcher searcher = NewSearcher(reader);
        Query query = new TermQuery(new Term(PriorityField, HighPriority));
        @out.Println("Query: " + query.ToString(PriorityField));
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: search query=" + query);
        }

        Sort sort = new Sort(SortField.FieldScore, new SortField(IdField, SortFieldType.Int));
        ScoreDoc[] hits = searcher.Search(query, MAX_DOCS, sort).ScoreDocs;
        PrintHits(@out, hits, searcher);
        CheckHits(hits, MAX_DOCS, searcher);
        // try a new search with OR
        searcher = NewSearcher(reader);
        hits = null;
        BooleanQuery.Builder booleanQuery = new BooleanQuery.Builder();
        booleanQuery.Add(new TermQuery(new Term(PriorityField, HighPriority)), Occur.Should);
        booleanQuery.Add(new TermQuery(new Term(PriorityField, MedPriority)), Occur.Should);
        @out.Println("Query: " + booleanQuery.Build().ToString(PriorityField));
        hits = searcher.Search(booleanQuery.Build(), MAX_DOCS, sort).ScoreDocs;
        PrintHits(@out, hits, searcher);
        CheckHits(hits, MAX_DOCS, searcher);
        reader.Dispose();
        directory.Dispose();
    }

    private void PrintHits(TextWriter @out, ScoreDoc[] hits, IndexSearcher searcher)
    {
        @out.Println(hits.Length + " total results\n");
        StoredFields storedFields = searcher.GetStoredFields();
        for (int i = 0; i < hits.Length; i++)
        {
            if (i < 10 || (i > 94 && i < 105))
            {
                Document d = storedFields.GetDocument(hits[i].Doc);
                @out.Println(i + " " + d[IdField]);
            }
        }
    }

    private void CheckHits(ScoreDoc[] hits, int expectedCount, IndexSearcher searcher)
    {
        AssertEquals("total results", expectedCount, hits.Length);
        StoredFields storedFields = searcher.GetStoredFields();
        for (int i = 0; i < hits.Length; i++)
        {
            if (i < 10 || (i > 94 && i < 105))
            {
                Document d = storedFields.GetDocument(hits[i].Doc);
                AssertEquals("check " + i, Convert.ToString(i), d[IdField]);
            }
        }
    }
}
