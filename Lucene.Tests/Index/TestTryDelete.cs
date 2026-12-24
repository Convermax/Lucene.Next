using Lucene.Documents;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using static Lucene.Index.IndexWriterConfig;

namespace Lucene.Index;

public class TestTryDelete : LuceneTestCase
{
    private static IndexWriter GetWriter(Directory directory)
    {
        MergePolicy policy = new LogByteSizeMergePolicy();
        IndexWriterConfig conf = new IndexWriterConfig(new MockAnalyzer(Random()));
        conf.SetMergePolicy(policy);
        conf.SetOpenMode(OpenMode.CREATE_OR_APPEND);
        IndexWriter writer = new IndexWriter(directory, conf);
        return writer;
    }

    private static Directory CreateIndex()
    {
        Directory directory = new ByteBuffersDirectory();
        IndexWriter writer = GetWriter(directory);
        for (int i = 0; i < 10; i++)
        {
            Document doc = new Document();
            doc.Add(new StringField("foo", Convert.ToString(i), Field.Store.YES));
            writer.AddDocument(doc);
        }

        writer.Commit();
        writer.Dispose();
        return directory;
    }

    public virtual void TestTryDeleteDocument()
    {
        Directory directory = CreateIndex();
        IndexWriter writer = GetWriter(directory);
        ReferenceManager<IndexSearcher> mgr = new SearcherManager(writer, new SearcherFactory());
        IndexSearcher searcher = mgr.Acquire();
        TopDocs topDocs = searcher.Search(new TermQuery(new Term("foo", "0")), 100);
        AssertEquals(1, topDocs.totalHits.value);
        long result;
        if (Random().NextBoolean())
        {
            IndexReader r = DirectoryReader.Open(writer);
            result = writer.TryDeleteDocument(r, 0);
            r.Dispose();
        }
        else
        {
            result = writer.TryDeleteDocument(searcher.GetIndexReader(), 0);
        }

        // The tryDeleteDocument should have succeeded:
        AssertTrue(result != -1);
        AssertTrue(writer.HasDeletions());
        if (Random().NextBoolean())
        {
            writer.Commit();
        }

        AssertTrue(writer.HasDeletions());
        mgr.MaybeRefresh();
        searcher = mgr.Acquire();
        topDocs = searcher.Search(new TermQuery(new Term("foo", "0")), 100);
        AssertEquals(0, topDocs.totalHits.value);
    }

    public virtual void TestTryDeleteDocumentCloseAndReopen()
    {
        Directory directory = CreateIndex();
        IndexWriter writer = GetWriter(directory);
        ReferenceManager<IndexSearcher> mgr = new SearcherManager(writer, new SearcherFactory());
        IndexSearcher searcher = mgr.Acquire();
        TopDocs topDocs = searcher.Search(new TermQuery(new Term("foo", "0")), 100);
        AssertEquals(1, topDocs.totalHits.value);
        long result = writer.TryDeleteDocument(DirectoryReader.Open(writer), 0);
        AssertTrue(result != -1);
        writer.Commit();
        AssertTrue(writer.HasDeletions());
        mgr.MaybeRefresh();
        searcher = mgr.Acquire();
        topDocs = searcher.Search(new TermQuery(new Term("foo", "0")), 100);
        AssertEquals(0, topDocs.totalHits.value);
        writer.Dispose();
        searcher = new IndexSearcher(DirectoryReader.Open(directory));
        topDocs = searcher.Search(new TermQuery(new Term("foo", "0")), 100);
        AssertEquals(0, topDocs.totalHits.value);
    }

    public virtual void TestDeleteDocuments()
    {
        Directory directory = CreateIndex();
        IndexWriter writer = GetWriter(directory);
        ReferenceManager<IndexSearcher> mgr = new SearcherManager(writer, new SearcherFactory());
        IndexSearcher searcher = mgr.Acquire();
        TopDocs topDocs = searcher.Search(new TermQuery(new Term("foo", "0")), 100);
        AssertEquals(1, topDocs.totalHits.value);
        long result = writer.DeleteDocuments(new TermQuery(new Term("foo", "0")));
        AssertTrue(result != -1);
        AssertTrue(writer.HasDeletions());
        mgr.MaybeRefresh();
        searcher = mgr.Acquire();
        topDocs = searcher.Search(new TermQuery(new Term("foo", "0")), 100);
        AssertEquals(0, topDocs.totalHits.value);
    }
}
