using Lucene.Analysis;
using Lucene.Analysis.Standard;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene;

public class TestDemo : LuceneTestCase
{
    public virtual void DoTestDemo()
    {
        string longTerm = "longtermlongtermlongtermlongtermlongtermlongtermlongtermlong" + "termlongtermlongtermlongtermlongtermlongtermlongtermlongterm" + "longtermlongtermlongterm";
        string text = "This is the text to be indexed. " + longTerm;
        FileSystemInfo indexPath = Files.CreateTempDirectory("tempIndex");
        using (Directory dir = FSDirectory.Open(indexPath))
        {
            Analyzer analyzer = new StandardAnalyzer();
            using (IndexWriter iw = new IndexWriter(dir, new IndexWriterConfig(analyzer)))
            {
                Document doc = new Document();
                doc.Add(NewTextField("fieldname", text, Field.Store.Yes));
                iw.AddDocument(doc);
            }

            // Now search the index.
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                AssertEquals(1, searcher.Count(new TermQuery(new Term("fieldname", longTerm))));
                Query query = new TermQuery(new Term("fieldname", "text"));
                TopDocs hits = searcher.Search(query, 1);
                AssertEquals(1, hits.TotalHits.Value);
                // Iterate through the results.
                StoredFields storedFields = searcher.GetStoredFields();
                for (int i = 0; i < hits.ScoreDocs.Length; i++)
                {
                    Document hitDoc = storedFields.GetDocument(hits.ScoreDocs[i].Doc);
                    AssertEquals(text, hitDoc["fieldname"]);
                }

                // Test simple phrase query.
                PhraseQuery phraseQuery = new PhraseQuery("fieldname", "to", "be");
                AssertEquals(1, searcher.Count(phraseQuery));
            }
        }

        IOUtils.Rm(indexPath);
    }
}
