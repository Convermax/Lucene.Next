using Lucene.Documents;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestIsCurrent : LuceneTestCase
{
    private RandomIndexWriter writer;
    private Lucene.Store.Directory directory;
    public override void SetUp()
    {
        base.SetUp();
        // initialize directory
        directory = NewDirectory();
        writer = new RandomIndexWriter(Random(), directory);
        // write document
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(NewTextField("UUID", "1", Field.Store.YES));
        writer.AddDocument(doc);
        writer.Commit();
    }

    public override void Dispose()
    {
        base.Dispose();
        writer.Dispose();
        directory.Dispose();
    }

    /// <summary>
    /// Failing testcase showing the trouble
    /// </summary>
    public virtual void TestDeleteByTermIsCurrent()
    {
        // get reader
        Lucene.Index.DirectoryReader reader = writer.GetReader();
        // assert index has a document and reader is up2date
        AssertEquals("One document should be in the index", 1, writer.GetDocStats().numDocs);
        AssertTrue("One document added, reader should be current", reader.IsCurrent());
        // remove document
        Term idTerm = new Term("UUID", "1");
        writer.DeleteDocuments(idTerm);
        writer.Commit();
        // assert document has been deleted (index changed), reader is stale
        AssertEquals("Document should be removed", 0, writer.GetDocStats().numDocs);
        AssertFalse("Reader should be stale", reader.IsCurrent());
        reader.Dispose();
    }

    /// <summary>
    /// Testcase for example to show that writer.deleteAll() is working as expected
    /// </summary>
    public virtual void TestDeleteAllIsCurrent()
    {
        // get reader
        Lucene.Index.DirectoryReader reader = writer.GetReader();
        // assert index has a document and reader is up2date
        AssertEquals("One document should be in the index", 1, writer.GetDocStats().numDocs);
        AssertTrue("Document added, reader should be stale ", reader.IsCurrent());
        // remove all documents
        writer.DeleteAll();
        writer.Commit();
        // assert document has been deleted (index changed), reader is stale
        AssertEquals("Document should be removed", 0, writer.GetDocStats().numDocs);
        AssertFalse("Reader should be stale", reader.IsCurrent());
        reader.Dispose();
    }
}
