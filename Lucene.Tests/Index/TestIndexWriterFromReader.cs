using Lucene.Documents;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestIndexWriterFromReader : LuceneTestCase
{
    // Pull NRT reader immediately after writer has committed
    public virtual void TestRightAfterCommit()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Document());
        w.Commit();
        DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(1, r.MaxDoc());
        w.Dispose();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetIndexCommit(r.GetIndexCommit());
        IndexWriter w2 = new IndexWriter(dir, iwc);
        r.Dispose();
        AssertEquals(1, w2.GetDocStats().maxDoc);
        w2.AddDocument(new Document());
        AssertEquals(2, w2.GetDocStats().maxDoc);
        w2.Dispose();
        IndexReader r2 = DirectoryReader.Open(dir);
        AssertEquals(2, r2.MaxDoc());
        r2.Dispose();
        dir.Dispose();
    }

    // Open from non-NRT reader
    public virtual void TestFromNonNRTReader()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Document());
        w.Dispose();
        DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.MaxDoc());
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetIndexCommit(r.GetIndexCommit());
        IndexWriter w2 = new IndexWriter(dir, iwc);
        AssertEquals(1, r.MaxDoc());
        r.Dispose();
        AssertEquals(1, w2.GetDocStats().maxDoc);
        w2.AddDocument(new Document());
        AssertEquals(2, w2.GetDocStats().maxDoc);
        w2.Dispose();
        IndexReader r2 = DirectoryReader.Open(dir);
        AssertEquals(2, r2.MaxDoc());
        r2.Dispose();
        dir.Dispose();
    }

    // Pull NRT reader from a writer on a new index with no commit:
    public virtual void TestWithNoFirstCommit()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Document());
        DirectoryReader r = DirectoryReader.Open(w);
        w.Rollback();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetIndexCommit(r.GetIndexCommit());
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new IndexWriter(dir, iwc);
        }));
        AssertEquals("cannot use IndexWriterConfig.setIndexCommit() when index has no commit", expected.GetMessage());
        r.Dispose();
        dir.Dispose();
    }

    // Pull NRT reader after writer has committed and then indexed another doc:
    public virtual void TestAfterCommitThenIndex()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Document());
        w.Commit();
        w.AddDocument(new Document());
        DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(2, r.MaxDoc());
        w.Dispose();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetIndexCommit(r.GetIndexCommit());
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new IndexWriter(dir, iwc);
        }));
        AssertTrue(expected.GetMessage().Contains("the provided reader is stale: its prior commit file"));
        r.Dispose();
        dir.Dispose();
    }

    // NRT rollback: pull NRT reader after writer has committed and then before indexing another doc
    public virtual void TestNRTRollback()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Document());
        w.Commit();
        DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(1, r.MaxDoc());
        // Add another doc
        w.AddDocument(new Document());
        AssertEquals(2, w.GetDocStats().maxDoc);
        w.Dispose();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetIndexCommit(r.GetIndexCommit());
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new IndexWriter(dir, iwc);
        }));
        AssertTrue(expected.GetMessage().Contains("the provided reader is stale: its prior commit file"));
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestRandom()
    {
        Directory dir = NewDirectory();
        int numOps = AtLeast(100);
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig());
        // We must have a starting commit for this test because whenever we rollback with
        // an NRT reader, the commit before that NRT reader must exist
        w.Commit();
        DirectoryReader r = DirectoryReader.Open(w);
        int nrtReaderNumDocs = 0;
        int writerNumDocs = 0;
        bool commitAfterNRT = false;
        HashSet<int> liveIDs = new HashSet<int>();
        HashSet<int> nrtLiveIDs = new HashSet<int>();
        for (int op = 0; op < numOps; op++)
        {
            if (VERBOSE)
            {
                JavaSystem.@out.Println("\nITER op=" + op + " nrtReaderNumDocs=" + nrtReaderNumDocs + " writerNumDocs=" + writerNumDocs + " r=" + r + " r.numDocs()=" + r.NumDocs());
            }

            AssertEquals(nrtReaderNumDocs, r.NumDocs());
            int x = Random().NextInt(5);
            switch (x)
            {
                case 0:
                    if (VERBOSE)
                    {
                        JavaSystem.@out.Println("  add doc id=" + op);
                    }

                    // add doc
                    Document doc = new Document();
                    doc.Add(NewStringField("id", "" + op, Field.Store.NO));
                    w.AddDocument(doc);
                    liveIDs.Add(op);
                    writerNumDocs++;
                    break;
                case 1:
                    if (VERBOSE)
                    {
                        JavaSystem.@out.Println("  delete doc");
                    }

                    // delete docs
                    if (liveIDs.Count > 0)
                    {
                        int id = Random().NextInt(op);
                        if (VERBOSE)
                        {
                            JavaSystem.@out.Println("    id=" + id);
                        }

                        w.DeleteDocuments(new Term("id", "" + id));
                        if (liveIDs.Remove(id))
                        {
                            if (VERBOSE)
                            {
                                JavaSystem.@out.Println("    really deleted");
                            }

                            writerNumDocs--;
                        }
                    }
                    else
                    {
                        if (VERBOSE)
                        {
                            JavaSystem.@out.Println("    nothing to delete yet");
                        }
                    }

                    break;
                case 2:
                    // reopen NRT reader
                    if (VERBOSE)
                    {
                        JavaSystem.@out.Println("  reopen NRT reader");
                    }

                    DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
                    if (r2 != null)
                    {
                        r.Dispose();
                        r = r2;
                        if (VERBOSE)
                        {
                            JavaSystem.@out.Println("    got new reader oldNumDocs=" + nrtReaderNumDocs + " newNumDocs=" + writerNumDocs);
                        }

                        nrtReaderNumDocs = writerNumDocs;
                        nrtLiveIDs = new HashSet<int>(liveIDs);
                    }
                    else
                    {
                        if (VERBOSE)
                        {
                            JavaSystem.@out.Println("    reader is unchanged");
                        }

                        AssertEquals(nrtReaderNumDocs, r.NumDocs());
                    }

                    commitAfterNRT = false;
                    break;
                case 3:
                    if (commitAfterNRT == false)
                    {
                        // rollback writer to last nrt reader
                        if (Random().NextBoolean())
                        {
                            if (VERBOSE)
                            {
                                JavaSystem.@out.Println("  close writer and open new writer from non-NRT reader numDocs=" + w.GetDocStats().numDocs);
                            }

                            w.Dispose();
                            r.Dispose();
                            r = DirectoryReader.Open(dir);
                            AssertEquals(writerNumDocs, r.NumDocs());
                            nrtReaderNumDocs = writerNumDocs;
                            nrtLiveIDs = new HashSet<int>(liveIDs);
                        }
                        else
                        {
                            if (VERBOSE)
                            {
                                JavaSystem.@out.Println("  rollback writer and open new writer from NRT reader numDocs=" + w.GetDocStats().numDocs);
                            }

                            w.Rollback();
                        }

                        IndexWriterConfig iwc = NewIndexWriterConfig();
                        iwc.SetIndexCommit(r.GetIndexCommit());
                        w = new IndexWriter(dir, iwc);
                        writerNumDocs = nrtReaderNumDocs;
                        liveIDs = new HashSet<int>(nrtLiveIDs);
                        r.Dispose();
                        r = DirectoryReader.Open(w);
                    }

                    break;
                case 4:
                    if (VERBOSE)
                    {
                        JavaSystem.@out.Println("    commit");
                    }

                    w.Commit();
                    commitAfterNRT = true;
                    break;
            }
        }

        IOUtils.Dispose(w, r, dir);
    }

    public virtual void TestConsistentFieldNumbers()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig());
        // Empty first commit:
        w.Commit();
        Document doc = new Document();
        doc.Add(NewStringField("f0", "foo", Field.Store.NO));
        w.AddDocument(doc);
        DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(1, r.MaxDoc());
        doc = new Document();
        doc.Add(NewStringField("f1", "foo", Field.Store.NO));
        w.AddDocument(doc);
        DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
        AssertNotNull(r2);
        r.Dispose();
        AssertEquals(2, r2.MaxDoc());
        w.Rollback();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetIndexCommit(r2.GetIndexCommit());
        IndexWriter w2 = new IndexWriter(dir, iwc);
        r2.Dispose();
        doc = new Document();
        doc.Add(NewStringField("f1", "foo", Field.Store.NO));
        doc.Add(NewStringField("f0", "foo", Field.Store.NO));
        w2.AddDocument(doc);
        w2.Dispose();
        dir.Dispose();
    }

    public virtual void TestInvalidOpenMode()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Document());
        w.Commit();
        DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(1, r.MaxDoc());
        w.Dispose();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetOpenMode(IndexWriterConfig.OpenMode.CREATE);
        iwc.SetIndexCommit(r.GetIndexCommit());
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new IndexWriter(dir, iwc);
        }));
        AssertEquals("cannot use IndexWriterConfig.setIndexCommit() with OpenMode.CREATE", expected.GetMessage());
        IOUtils.Dispose(r, dir);
    }

    public virtual void TestOnClosedReader()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Document());
        w.Commit();
        DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(1, r.MaxDoc());
        IndexCommit commit = r.GetIndexCommit();
        r.Dispose();
        w.Dispose();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetIndexCommit(commit);
        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), (() =>
        {
            new IndexWriter(dir, iwc);
        }));
        IOUtils.Dispose(r, dir);
    }

    public virtual void TestStaleNRTReader()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Document());
        w.Commit();
        DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(1, r.MaxDoc());
        w.AddDocument(new Document());
        DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
        AssertNotNull(r2);
        r2.Dispose();
        w.Rollback();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetIndexCommit(r.GetIndexCommit());
        w = new IndexWriter(dir, iwc);
        AssertEquals(1, w.GetDocStats().numDocs);
        r.Dispose();
        DirectoryReader r3 = DirectoryReader.Open(w);
        AssertEquals(1, r3.NumDocs());
        w.AddDocument(new Document());
        DirectoryReader r4 = DirectoryReader.OpenIfChanged(r3);
        r3.Dispose();
        AssertEquals(2, r4.NumDocs());
        r4.Dispose();
        w.Dispose();
        IOUtils.Dispose(r, dir);
    }

    public virtual void TestAfterRollback()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Document());
        w.Commit();
        w.AddDocument(new Document());
        DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(2, r.MaxDoc());
        w.Rollback();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetIndexCommit(r.GetIndexCommit());
        w = new IndexWriter(dir, iwc);
        AssertEquals(2, w.GetDocStats().numDocs);
        r.Dispose();
        w.Dispose();
        DirectoryReader r2 = DirectoryReader.Open(dir);
        AssertEquals(2, r2.NumDocs());
        IOUtils.Dispose(r2, dir);
    }

    // Pull NRT reader after writer has committed and then indexed another doc:
    public virtual void TestAfterCommitThenIndexKeepCommits()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        // Keep all commits:
        iwc.SetIndexDeletionPolicy(new AnonymousIndexDeletionPolicy());
        IndexWriter w = new IndexWriter(dir, iwc);
        w.AddDocument(new Document());
        w.Commit();
        w.AddDocument(new Document());
        DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(2, r.MaxDoc());
        w.AddDocument(new Document());
        DirectoryReader r2 = DirectoryReader.Open(w);
        AssertEquals(3, r2.MaxDoc());
        IOUtils.Dispose(r2, w);
        // r is not stale because, even though we've committed the original writer since it was open, we
        // are keeping all commit points:
        iwc = NewIndexWriterConfig();
        iwc.SetIndexCommit(r.GetIndexCommit());
        IndexWriter w2 = new IndexWriter(dir, iwc);
        AssertEquals(2, w2.GetDocStats().maxDoc);
        IOUtils.Dispose(r, w2, dir);
    }

    private sealed class AnonymousIndexDeletionPolicy : IndexDeletionPolicy
    {
        public override void OnInit(IReadOnlyList<IndexCommit> commits)
        {
        }

        public override void OnCommit(IReadOnlyList<IndexCommit> commits)
        {
        }
    }
}
