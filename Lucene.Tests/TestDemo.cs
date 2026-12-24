using J2N;
using Lucene.Analysis;
using Lucene.Analysis.Standard;
using Lucene.Document;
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
        System.IO.FileSystemInfo indexPath = Files.CreateTempDirectory("tempIndex");
        using (Lucene.Store.Directory dir = FSDirectory.Open(indexPath))
        {
            Analyzer analyzer = new StandardAnalyzer();
            using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(analyzer)))
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(NewTextField("fieldname", text, Field.Store.YES));
                iw.AddDocument(doc);
            }

            // Now search the index.
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                AssertEquals(1, searcher.Count(new TermQuery(new Term("fieldname", longTerm))));
                Query query = new TermQuery(new Term("fieldname", "text"));
                TopDocs hits = searcher.Search(query, 1);
                AssertEquals(1, hits.totalHits.value);
                // Iterate through the results.
                StoredFields storedFields = searcher.StoredFields();
                for (int i = 0; i < hits.scoreDocs.Length; i++)
                {
                    Lucene.Document.Document hitDoc = storedFields.Document(hits.scoreDocs[i].doc);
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
