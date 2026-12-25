using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestReadOnlyIndex : LuceneTestCase, IDisposable
{
    private static readonly string longTerm = "longtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongterm";
    private static readonly string text = "This is the text to be indexed. " + longTerm;
    private static FileSystemInfo indexPath;
    public TestReadOnlyIndex()
    {
        indexPath = Files.CreateTempDirectory("readonlyindex").ToAbsolutePath();
        // borrows from TestDemo, but not important to keep in sync with demo
        Analyzer analyzer = new MockAnalyzer(Random());
        Directory directory = NewFSDirectory(indexPath);
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, analyzer);
        Document doc = new Document();
        doc.Add(NewTextField("fieldname", text, Field.Store.Yes));
        iwriter.AddDocument(doc);
        iwriter.Dispose();
        directory.Dispose();
        analyzer.Dispose();
    }

    public override void Dispose()
    {
        indexPath = null;
        base.Dispose();
    }

    public virtual void DoTestReadOnlyIndex()
    {
        Directory dir = FSDirectory.Open(indexPath);
        IndexReader ireader = DirectoryReader.Open(dir);
        IndexSearcher isearcher = NewSearcher(ireader);
        AssertEquals(1, isearcher.Count(new TermQuery(new Term("fieldname", longTerm))));
        Query query = new TermQuery(new Term("fieldname", "text"));
        TopDocs hits = isearcher.Search(query, 1);
        AssertEquals(1, hits.TotalHits.Value);
        // Iterate through the results:
        StoredFields storedFields = isearcher.GetStoredFields();
        for (int i = 0; i < hits.ScoreDocs.Length; i++)
        {
            Document hitDoc = storedFields.GetDocument(hits.ScoreDocs[i].Doc);
            AssertEquals(text, hitDoc["fieldname"]);
        }

        // Test simple phrase query
        PhraseQuery phraseQuery = new PhraseQuery("fieldname", "to", "be");
        AssertEquals(1, isearcher.Count(phraseQuery));
        ireader.Dispose();
    }
}
