using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Codecs;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using static Lucene.Tests.Util.TestUtil;

namespace Lucene.Search;

public class TestTermRangeQuery : LuceneTestCase
{
    private int docCount = 0;
    private Directory dir;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
    }

    public override void Dispose()
    {
        dir.Dispose();
        base.Dispose();
    }

    public virtual void TestExclusive()
    {
        Query query = TermRangeQuery.NewStringRange("content", "A", "C", false, false);
        InitializeIndex(new string[] { "A", "B", "C", "D" });
        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        ScoreDoc[] hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals("A,B,C,D, only B in range", 1, hits.Length);
        reader.Dispose();
        InitializeIndex(new string[] { "A", "B", "D" });
        reader = DirectoryReader.Open(dir);
        searcher = NewSearcher(reader);
        hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals("A,B,D, only B in range", 1, hits.Length);
        reader.Dispose();
        AddDoc("C");
        reader = DirectoryReader.Open(dir);
        searcher = NewSearcher(reader);
        hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals("C added, still only B in range", 1, hits.Length);
        reader.Dispose();
    }

    public virtual void TestSubBlock()
    {
        Directory dir = NewDirectory();
        // Set minTermBlockSize to 2, maxTermBlockSize to 3, to generate subBlock.
        PostingsFormat postingsFormat = GetDefaultPostingsFormat(2, 3);

        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.Codec = AlwaysPostingsFormat(postingsFormat);
        IndexWriter writer = new IndexWriter(dir, iwc);
        string[] categories = new string[] { "regular", "request", "rest", "teacher", "team" };

        foreach (string category in categories)
        {
            Document doc = new Document();
            doc.Add(NewStringField("category", category, Field.Store.Yes));
            writer.AddDocument(doc);
        }

        IndexReader reader = DirectoryReader.Open(writer);
        Query query = TermRangeQuery.NewStringRange("category", "reg", "rez", true, true);

        IndexSearcher searcher = NewSearcher(reader);
        ScoreDoc[] hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals(3, hits.Length);

        query = TermRangeQuery.NewStringRange("category", "te", "tec", true, true);
        searcher = NewSearcher(reader);
        hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals(2, hits.Length);

        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestDeepSubBlock()
    {
        Directory dir = NewDirectory();
        // Set minTermBlockSize to 2, maxTermBlockSize to 3, to generate deep subBlock.
        PostingsFormat postingsFormat = GetDefaultPostingsFormat(2, 3);

        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.Codec = AlwaysPostingsFormat(postingsFormat);
        IndexWriter writer = new IndexWriter(dir, iwc);
        string[] categories = new string[] { "regular", "request1", "request2", "request3", "request4", "rest", "teacher", "team" };

        foreach (string category in categories)
        {
            Document doc = new Document();
            doc.Add(NewStringField("category", category, Field.Store.Yes));
            writer.AddDocument(doc);
        }

        IndexReader reader = DirectoryReader.Open(writer);
        Query query = TermRangeQuery.NewStringRange("category", "reg", "res", true, true);
        IndexSearcher searcher = NewSearcher(reader);
        ScoreDoc[] hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals(5, hits.Length);

        query = TermRangeQuery.NewStringRange("category", "te", "tec", true, true);
        searcher = NewSearcher(reader);
        hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals(2, hits.Length);

        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestInclusive()
    {
        Query query = TermRangeQuery.NewStringRange("content", "A", "C", true, true);
        InitializeIndex(new string[] { "A", "B", "C", "D" });
        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        ScoreDoc[] hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals("A,B,C,D - A,B,C in range", 3, hits.Length);
        reader.Dispose();
        InitializeIndex(new string[] { "A", "B", "D" });
        reader = DirectoryReader.Open(dir);
        searcher = NewSearcher(reader);
        hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals("A,B,D - A and B in range", 2, hits.Length);
        reader.Dispose();
        AddDoc("C");
        reader = DirectoryReader.Open(dir);
        searcher = NewSearcher(reader);
        hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals("C added - A, B, C in range", 3, hits.Length);
        reader.Dispose();
    }

    public virtual void TestAllDocs()
    {
        InitializeIndex(new string[] { "A", "B", "C", "D" });
        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        TermRangeQuery query = new TermRangeQuery("content", null, null, true, true);
        AssertEquals(4, searcher.Search(query, 1000).ScoreDocs.Length);
        query = TermRangeQuery.NewStringRange("content", "", null, true, true);
        AssertEquals(4, searcher.Search(query, 1000).ScoreDocs.Length);
        query = TermRangeQuery.NewStringRange("content", "", null, true, false);
        AssertEquals(4, searcher.Search(query, 1000).ScoreDocs.Length);
        // and now another one
        query = TermRangeQuery.NewStringRange("content", "B", null, true, true);
        AssertEquals(3, searcher.Search(query, 1000).ScoreDocs.Length);
        reader.Dispose();
    }

    /// <summary>
    /// This test should not be here, but it tests the fuzzy query rewrite mode
    /// (TOP_TERMS_SCORING_BOOLEAN_REWRITE) with constant score and checks, that only the lower end of
    /// terms is put into the range
    /// </summary>
    public virtual void TestTopTermsRewrite()
    {
        InitializeIndex(new string[] { "A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K" });
        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        RewriteMethod rewriteMethod = new MultiTermQuery.TopTermsScoringBooleanQueryRewrite(50);
        TermRangeQuery query = TermRangeQuery.NewStringRange("content", "B", "J", true, true, rewriteMethod);
        CheckBooleanTerms(searcher, query, "B", "C", "D", "E", "F", "G", "H", "I", "J");
        int savedClauseCount = IndexSearcher.MaxClauseCount;
        try
        {
            IndexSearcher.MaxClauseCount = 3;
            CheckBooleanTerms(searcher, query, "B", "C", "D");
        }
        finally
        {
            IndexSearcher.MaxClauseCount = savedClauseCount;
        }

        reader.Dispose();
    }

    private void CheckBooleanTerms(IndexSearcher searcher, TermRangeQuery query, params string[] terms)
    {
        BooleanQuery bq = (BooleanQuery)searcher.Rewrite(query);
        HashSet<string> allowedTerms = AsSet(terms);
        AssertEquals(allowedTerms.Count, bq.Clauses.Count);
        foreach (BooleanClause c in bq.Clauses)
        {
            AssertTrue(c.Query is TermQuery);
            TermQuery tq = (TermQuery)c.Query;
            string term = tq.Term.Text;
            AssertTrue("invalid term: " + term, allowedTerms.Contains(term));
            // remove to fail on double terms
            allowedTerms.Remove(term);
        }

        AssertEquals(0, allowedTerms.Count);
    }

    public virtual void TestEqualsHashcode()
    {
        Query query = TermRangeQuery.NewStringRange("content", "A", "C", true, true);
        Query other = TermRangeQuery.NewStringRange("content", "A", "C", true, true);
        AssertEquals("query equals itself is true", query, query);
        AssertEquals("equivalent queries are equal", query, other);
        AssertEquals("hashcode must return same value when equals is true", query.GetHashCode(), other.GetHashCode());
        other = TermRangeQuery.NewStringRange("notcontent", "A", "C", true, true);
        AssertFalse("Different fields are not equal", query.Equals(other));
        other = TermRangeQuery.NewStringRange("content", "X", "C", true, true);
        AssertFalse("Different lower terms are not equal", query.Equals(other));
        other = TermRangeQuery.NewStringRange("content", "A", "Z", true, true);
        AssertFalse("Different upper terms are not equal", query.Equals(other));
        query = TermRangeQuery.NewStringRange("content", null, "C", true, true);
        other = TermRangeQuery.NewStringRange("content", null, "C", true, true);
        AssertEquals("equivalent queries with null lowerterms are equal()", query, other);
        AssertEquals("hashcode must return same value when equals is true", query.GetHashCode(), other.GetHashCode());
        query = TermRangeQuery.NewStringRange("content", "C", null, true, true);
        other = TermRangeQuery.NewStringRange("content", "C", null, true, true);
        AssertEquals("equivalent queries with null upperterms are equal()", query, other);
        AssertEquals("hashcode returns same value", query.GetHashCode(), other.GetHashCode());
        query = TermRangeQuery.NewStringRange("content", null, "C", true, true);
        other = TermRangeQuery.NewStringRange("content", "C", null, true, true);
        AssertFalse("queries with different upper and lower terms are not equal", query.Equals(other));
        query = TermRangeQuery.NewStringRange("content", "A", "C", false, false);
        other = TermRangeQuery.NewStringRange("content", "A", "C", true, true);
        AssertFalse("queries with different inclusive are not equal", query.Equals(other));
    }

    private class SingleCharAnalyzer : Analyzer
    {
        private class SingleCharTokenizer : Tokenizer
        {
            internal char[] buffer = new char[1];
            internal bool done = false;
            internal ICharTermAttribute termAtt;
            public SingleCharTokenizer() : base()
            {
                termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
            }

            public override bool IncrementToken()
            {
                if (done)
                    return false;
                else
                {
                    int count = input.Read(buffer);
                    ClearAttributes();
                    done = true;
                    if (count == 1)
                    {
                        termAtt.CopyBuffer(buffer, 0, 1);
                    }

                    return true;
                }
            }

            public override void Reset()
            {
                base.Reset();
                done = false;
            }
        }

        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new SingleCharTokenizer());
        }
    }

    private void InitializeIndex(string[] values)
    {
        InitializeIndex(values, new MockAnalyzer(Random(), MockTokenizer.Whitespace, false));
    }

    private void InitializeIndex(string[] values, Analyzer analyzer)
    {
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.OpenMode = OpenMode.Create;
        IndexWriter writer = new IndexWriter(dir, iwc);
        for (int i = 0; i < values.Length; i++)
        {
            InsertDoc(writer, values[i]);
        }

        writer.Dispose();
    }

    // shouldnt create an analyzer for every doc?
    private void AddDoc(string content)
    {
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false));
        iwc.OpenMode = OpenMode.Append;
        IndexWriter writer = new IndexWriter(dir, iwc);
        InsertDoc(writer, content);
        writer.Dispose();
    }

    private void InsertDoc(IndexWriter writer, string content)
    {
        Document doc = new Document();
        doc.Add(NewStringField("id", "id" + docCount, Field.Store.Yes));
        doc.Add(NewTextField("content", content, Field.Store.No));
        writer.AddDocument(doc);
        docCount++;
    }

    // LUCENE-38
    public virtual void TestExclusiveLowerNull()
    {
        Analyzer analyzer = new SingleCharAnalyzer();
        // http://issues.apache.org/jira/browse/LUCENE-38
        Query query = TermRangeQuery.NewStringRange("content", null, "C", false, false);
        InitializeIndex(new string[] { "A", "B", "", "C", "D" }, analyzer);
        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        long numHits = searcher.Search(query, 1000).TotalHits.Value;
        // When Lucene-38 is fixed, use the assert on the next line:
        AssertEquals("A,B,<empty string>,C,D => A, B & <empty string> are in range", 3, numHits);
        reader.Dispose();
        InitializeIndex(new string[] { "A", "B", "", "D" }, analyzer);
        reader = DirectoryReader.Open(dir);
        searcher = NewSearcher(reader);
        numHits = searcher.Search(query, 1000).TotalHits.Value;
        // When Lucene-38 is fixed, use the assert on the next line:
        AssertEquals("A,B,<empty string>,D => A, B & <empty string> are in range", 3, numHits);
        // until Lucene-38 is fixed, use this assert:
        // assertEquals("A,B,<empty string>,D => A, B & <empty string> are in range", 2, hits.length());
        reader.Dispose();
        AddDoc("C");
        reader = DirectoryReader.Open(dir);
        searcher = NewSearcher(reader);
        numHits = searcher.Search(query, 1000).TotalHits.Value;
        // When Lucene-38 is fixed, use the assert on the next line:
        AssertEquals("C added, still A, B & <empty string> are in range", 3, numHits);
        // until Lucene-38 is fixed, use this assert
        // assertEquals("C added, still A, B & <empty string> are in range", 2, hits.length());
        reader.Dispose();
    }

    // LUCENE-38
    public virtual void TestInclusiveLowerNull()
    {
        // http://issues.apache.org/jira/browse/LUCENE-38
        Analyzer analyzer = new SingleCharAnalyzer();
        Query query = TermRangeQuery.NewStringRange("content", null, "C", true, true);
        InitializeIndex(new string[] { "A", "B", "", "C", "D" }, analyzer);
        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        long numHits = searcher.Search(query, 1000).TotalHits.Value;
        // When Lucene-38 is fixed, use the assert on the next line:
        AssertEquals("A,B,<empty string>,C,D => A,B,<empty string>,C in range", 4, numHits);
        // until Lucene-38 is fixed, use this assert
        // assertEquals("A,B,<empty string>,C,D => A,B,<empty string>,C in range", 3, hits.length());
        reader.Dispose();
        InitializeIndex(new string[] { "A", "B", "", "D" }, analyzer);
        reader = DirectoryReader.Open(dir);
        searcher = NewSearcher(reader);
        numHits = searcher.Search(query, 1000).TotalHits.Value;
        // When Lucene-38 is fixed, use the assert on the next line:
        AssertEquals("A,B,<empty string>,D - A, B and <empty string> in range", 3, numHits);
        // until Lucene-38 is fixed, use this assert
        // assertEquals("A,B,<empty string>,D => A, B and <empty string> in range", 2, hits.length());
        reader.Dispose();
        AddDoc("C");
        reader = DirectoryReader.Open(dir);
        searcher = NewSearcher(reader);
        numHits = searcher.Search(query, 1000).TotalHits.Value;
        // When Lucene-38 is fixed, use the assert on the next line:
        AssertEquals("C added => A,B,<empty string>,C in range", 4, numHits);
        // until Lucene-38 is fixed, use this assert
        // assertEquals("C added => A,B,<empty string>,C in range", 3, hits.length());
        reader.Dispose();
    }
}
