using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

[SuppressFileSystems("WindowsFS")]
public class TestNRTReaderCleanup : LuceneTestCase
{
    public virtual void TestClosingNRTReaderDoesNotCorruptYourIndex()
    {
        // Windows disallows deleting & overwriting files still
        // open for reading:
        AssumeFalse("this test can't run on Windows", Constants.WINDOWS);
        MockDirectoryWrapper dir = NewMockDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        LogMergePolicy lmp = new LogDocMergePolicy();
        lmp.SetMergeFactor(2);
        iwc.SetMergePolicy(lmp);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(new TextField("a", "foo", Field.Store.NO));
        w.AddDocument(doc);
        w.Commit();
        w.AddDocument(doc);
        // Get a new reader, but this also sets off a merge:
        IndexReader r = w.GetReader();
        w.Dispose();
        // Blow away index and make a new writer:
        foreach (string name in dir.ListAll())
        {
            dir.DeleteFile(name);
        }

        w = new RandomIndexWriter(Random(), dir);
        w.AddDocument(doc);
        w.Dispose();
        r.Dispose();
        dir.Dispose();
    }
}
