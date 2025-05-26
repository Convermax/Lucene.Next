using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Index;
public class TestIndexWriterFromReader : LuceneTestCase
{
    // Pull NRT reader immediately after writer has committed
    public virtual void TestRightAfterCommit()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.Commit();
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(1, r.MaxDoc());
        w.Dispose();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetIndexCommit(r.GetIndexCommit());
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        r.Dispose();
        AssertEquals(1, w2.GetDocStats().maxDoc);
        w2.AddDocument(new Org.Apache.Lucene.Document.Document());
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.MaxDoc());
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetIndexCommit(r.GetIndexCommit());
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        AssertEquals(1, r.MaxDoc());
        r.Dispose();
        AssertEquals(1, w2.GetDocStats().maxDoc);
        w2.AddDocument(new Org.Apache.Lucene.Document.Document());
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        w.Rollback();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetIndexCommit(r.GetIndexCommit());
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        }));
        AssertEquals("cannot use IndexWriterConfig.setIndexCommit() when index has no commit", expected.GetMessage());
        r.Dispose();
        dir.Dispose();
    }

    // Pull NRT reader after writer has committed and then indexed another doc:
    public virtual void TestAfterCommitThenIndex()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.Commit();
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(2, r.MaxDoc());
        w.Dispose();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetIndexCommit(r.GetIndexCommit());
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        }));
        AssertTrue(expected.GetMessage().Contains("the provided reader is stale: its prior commit file"));
        r.Dispose();
        dir.Dispose();
    }

    // NRT rollback: pull NRT reader after writer has committed and then before indexing another doc
    public virtual void TestNRTRollback()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.Commit();
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(1, r.MaxDoc());
        // Add another doc
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        AssertEquals(2, w.GetDocStats().maxDoc);
        w.Dispose();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetIndexCommit(r.GetIndexCommit());
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        }));
        AssertTrue(expected.GetMessage().Contains("the provided reader is stale: its prior commit file"));
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestRandom()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        int numOps = AtLeast(100);
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // We must have a starting commit for this test because whenever we rollback with
        // an NRT reader, the commit before that NRT reader must exist
        w.Commit();
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        int nrtReaderNumDocs = 0;
        int writerNumDocs = 0;
        bool commitAfterNRT = false;
        HashSet<int> liveIDs = new HashSet();
        HashSet<int> nrtLiveIDs = new HashSet();
        for (int op = 0; op < numOps; op++)
        {
            if (VERBOSE)
            {
                System.@out.Println("\nITER op=" + op + " nrtReaderNumDocs=" + nrtReaderNumDocs + " writerNumDocs=" + writerNumDocs + " r=" + r + " r.numDocs()=" + r.NumDocs());
            }

            AssertEquals(nrtReaderNumDocs, r.NumDocs());
            int x = Random().NextInt(5);
            switch (x)
            {
                case 0:
                    if (VERBOSE)
                    {
                        System.@out.Println("  add doc id=" + op);
                    }

                    // add doc
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    doc.Add(NewStringField("id", "" + op, Field.Store.NO));
                    w.AddDocument(doc);
                    liveIDs.Add(op);
                    writerNumDocs++;
                    break;
                case 1:
                    if (VERBOSE)
                    {
                        System.@out.Println("  delete doc");
                    }

                    // delete docs
                    if (liveIDs.Count > 0)
                    {
                        int id = Random().NextInt(op);
                        if (VERBOSE)
                        {
                            System.@out.Println("    id=" + id);
                        }

                        w.DeleteDocuments(new Term("id", "" + id));
                        if (liveIDs.Remove(id))
                        {
                            if (VERBOSE)
                            {
                                System.@out.Println("    really deleted");
                            }

                            writerNumDocs--;
                        }
                    }
                    else
                    {
                        if (VERBOSE)
                        {
                            System.@out.Println("    nothing to delete yet");
                        }
                    }

                    break;
                case 2:
                    // reopen NRT reader
                    if (VERBOSE)
                    {
                        System.@out.Println("  reopen NRT reader");
                    }

                    Org.Apache.Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
                    if (r2 != null)
                    {
                        r.Dispose();
                        r = r2;
                        if (VERBOSE)
                        {
                            System.@out.Println("    got new reader oldNumDocs=" + nrtReaderNumDocs + " newNumDocs=" + writerNumDocs);
                        }

                        nrtReaderNumDocs = writerNumDocs;
                        nrtLiveIDs = new HashSet(liveIDs);
                    }
                    else
                    {
                        if (VERBOSE)
                        {
                            System.@out.Println("    reader is unchanged");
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
                                System.@out.Println("  close writer and open new writer from non-NRT reader numDocs=" + w.GetDocStats().numDocs);
                            }

                            w.Dispose();
                            r.Dispose();
                            r = DirectoryReader.Open(dir);
                            AssertEquals(writerNumDocs, r.NumDocs());
                            nrtReaderNumDocs = writerNumDocs;
                            nrtLiveIDs = new HashSet(liveIDs);
                        }
                        else
                        {
                            if (VERBOSE)
                            {
                                System.@out.Println("  rollback writer and open new writer from NRT reader numDocs=" + w.GetDocStats().numDocs);
                            }

                            w.Rollback();
                        }

                        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
                        iwc.SetIndexCommit(r.GetIndexCommit());
                        w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
                        writerNumDocs = nrtReaderNumDocs;
                        liveIDs = new HashSet(nrtLiveIDs);
                        r.Dispose();
                        r = DirectoryReader.Open(w);
                    }

                    break;
                case 4:
                    if (VERBOSE)
                    {
                        System.@out.Println("    commit");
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // Empty first commit:
        w.Commit();
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("f0", "foo", Field.Store.NO));
        w.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(1, r.MaxDoc());
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("f1", "foo", Field.Store.NO));
        w.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
        AssertNotNull(r2);
        r.Dispose();
        AssertEquals(2, r2.MaxDoc());
        w.Rollback();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetIndexCommit(r2.GetIndexCommit());
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        r2.Dispose();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("f1", "foo", Field.Store.NO));
        doc.Add(NewStringField("f0", "foo", Field.Store.NO));
        w2.AddDocument(doc);
        w2.Dispose();
        dir.Dispose();
    }

    public virtual void TestInvalidOpenMode()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.Commit();
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(1, r.MaxDoc());
        w.Dispose();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetOpenMode(IndexWriterConfig.OpenMode.CREATE);
        iwc.SetIndexCommit(r.GetIndexCommit());
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        }));
        AssertEquals("cannot use IndexWriterConfig.setIndexCommit() with OpenMode.CREATE", expected.GetMessage());
        IOUtils.Dispose(r, dir);
    }

    public virtual void TestOnClosedReader()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.Commit();
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(1, r.MaxDoc());
        IndexCommit commit = r.GetIndexCommit();
        r.Dispose();
        w.Dispose();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetIndexCommit(commit);
        ExpectThrows(typeof(ObjectDisposedException), (() =>
        {
            new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        }));
        IOUtils.Dispose(r, dir);
    }

    public virtual void TestStaleNRTReader()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.Commit();
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(1, r.MaxDoc());
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        Org.Apache.Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
        AssertNotNull(r2);
        r2.Dispose();
        w.Rollback();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetIndexCommit(r.GetIndexCommit());
        w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        AssertEquals(1, w.GetDocStats().numDocs);
        r.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader r3 = DirectoryReader.Open(w);
        AssertEquals(1, r3.NumDocs());
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        Org.Apache.Lucene.Index.DirectoryReader r4 = DirectoryReader.OpenIfChanged(r3);
        r3.Dispose();
        AssertEquals(2, r4.NumDocs());
        r4.Dispose();
        w.Dispose();
        IOUtils.Dispose(r, dir);
    }

    public virtual void TestAfterRollback()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.Commit();
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(2, r.MaxDoc());
        w.Rollback();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetIndexCommit(r.GetIndexCommit());
        w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        AssertEquals(2, w.GetDocStats().numDocs);
        r.Dispose();
        w.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader r2 = DirectoryReader.Open(dir);
        AssertEquals(2, r2.NumDocs());
        IOUtils.Dispose(r2, dir);
    }

    // Pull NRT reader after writer has committed and then indexed another doc:
    public virtual void TestAfterCommitThenIndexKeepCommits()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        // Keep all commits:
        iwc.SetIndexDeletionPolicy(new AnonymousIndexDeletionPolicy());
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.Commit();
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(2, r.MaxDoc());
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        Org.Apache.Lucene.Index.DirectoryReader r2 = DirectoryReader.Open(w);
        AssertEquals(3, r2.MaxDoc());
        IOUtils.Dispose(r2, w);
        // r is not stale because, even though we've committed the original writer since it was open, we
        // are keeping all commit points:
        iwc = NewIndexWriterConfig();
        iwc.SetIndexCommit(r.GetIndexCommit());
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        AssertEquals(2, w2.GetDocStats().maxDoc);
        IOUtils.Dispose(r, w2, dir);
    }

    private sealed class AnonymousIndexDeletionPolicy : IndexDeletionPolicy
    {
        public override void OnInit(IList<IndexCommit> commits)
        {
        }

        public override void OnCommit(IList<IndexCommit> commits)
        {
        }
    }
}