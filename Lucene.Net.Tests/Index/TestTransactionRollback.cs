using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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
public class TestTransactionRollback : LuceneTestCase
{
    private static readonly string FIELD_RECORD_ID = "record_id";
    private Org.Apache.Lucene.Store.Directory dir;
    // Rolls back index to a chosen ID
    private void RollBackLast(int id)
    {
        // System.out.println("Attempting to rollback to "+id);
        string ids = "-" + id;
        IndexCommit last = null;
        Collection<IndexCommit> commits = DirectoryReader.ListCommits(dir);
        for (IEnumerator<IndexCommit> iterator = commits.GetEnumerator(); iterator.HasNext();)
        {
            IndexCommit commit = iterator.Next();
            Dictionary<string, string> ud = commit.GetUserData();
            if (ud.Count > 0)
            {
                if (ud["index"].EndsWith(ids))
                {
                    last = commit;
                }
            }
        }

        if (last == null)
        {
            throw new Exception("Couldn't find commit point " + id);
        }

        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetIndexDeletionPolicy(new RollbackDeletionPolicy(id)).SetIndexCommit(last));
        Dictionary<string, string> data = new Dictionary();
        data.Put("index", "Rolled back to 1-" + id);
        w.SetLiveCommitData(data.EntrySet());
        w.Dispose();
    }

    public virtual void TestRepeatedRollBacks()
    {
        int expectedLastRecordId = 100;
        while (expectedLastRecordId > 10)
        {
            expectedLastRecordId -= 10;
            RollBackLast(expectedLastRecordId);
            Org.Apache.Lucene.Util.BitSet expecteds = new Org.Apache.Lucene.Util.BitSet(100);
            expecteds.Set(1, (expectedLastRecordId + 1), true);
            CheckExpecteds(expecteds);
        }
    }

    private void CheckExpecteds(Org.Apache.Lucene.Util.BitSet expecteds)
    {
        IndexReader r = DirectoryReader.Open(dir);
        // Perhaps not the most efficient approach but meets our
        // needs here.
        Bits liveDocs = MultiBits.GetLiveDocs(r);
        StoredFields storedFields = r.StoredFields();
        for (int i = 0; i < r.MaxDoc(); i++)
        {
            if (liveDocs == null || liveDocs[i])
            {
                string sval = storedFields.Document(i)[FIELD_RECORD_ID];
                if (sval != null)
                {
                    int val = int.Parse(sval);
                    AssertTrue("Did not expect document #" + val, expecteds[val]);
                    expecteds[val] = false;
                }
            }
        }

        r.Dispose();
        AssertEquals("Should have 0 docs remaining ", 0, expecteds.Cardinality());
    }

    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        // Build index, of records 1 to 100, committing after each batch of 10
        IndexDeletionPolicy sdp = new KeepAllDeletionPolicy();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetIndexDeletionPolicy(sdp));
        for (int currentRecordId = 1; currentRecordId <= 100; currentRecordId++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewTextField(FIELD_RECORD_ID, "" + currentRecordId, Field.Store.YES));
            w.AddDocument(doc);
            if (currentRecordId % 10 == 0)
            {
                Dictionary<string, string> data = new Dictionary();
                data.Put("index", "records 1-" + currentRecordId);
                w.SetLiveCommitData(data.EntrySet());
                w.Commit();
            }
        }

        w.Dispose();
    }

    public override void TearDown()
    {
        dir.Dispose();
        base.TearDown();
    }

    // Rolls back to previous commit point
    internal class RollbackDeletionPolicy : IndexDeletionPolicy
    {
        private int rollbackPoint;
        public RollbackDeletionPolicy(int rollbackPoint)
        {
            this.rollbackPoint = rollbackPoint;
        }

        public override void OnCommit(IList<IndexCommit> commits)
        {
        }

        public override void OnInit(IList<IndexCommit> commits)
        {
            foreach (IndexCommit commit in commits)
            {
                Dictionary<string, string> userData = commit.GetUserData();
                if (userData.Count > 0)
                {
                    // Label for a commit point is "Records 1-30"
                    // This code reads the last id ("30" in this example) and deletes it
                    // if it is after the desired rollback point
                    string x = userData["index"];
                    string lastVal = x.Substring(x.LastIndexOf('-') + 1);
                    int last = int.Parse(lastVal);
                    if (last > rollbackPoint)
                    {
                        commit.Delete();
                    }
                }
            }
        }
    }

    internal class DeleteLastCommitPolicy : IndexDeletionPolicy
    {
        public override void OnCommit(IList<IndexCommit> commits)
        {
        }

        public override void OnInit(IList<IndexCommit> commits)
        {
            commits[commits.Count - 1].Delete();
        }
    }

    public virtual void TestRollbackDeletionPolicy()
    {
        for (int i = 0; i < 2; i++)
        {
            // Unless you specify a prior commit point, rollback
            // should not work:
            new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetIndexDeletionPolicy(new DeleteLastCommitPolicy())).Dispose();
            IndexReader r = DirectoryReader.Open(dir);
            AssertEquals(100, r.NumDocs());
            r.Dispose();
        }
    }

    // Keeps all commit points (used to build index)
    internal class KeepAllDeletionPolicy : IndexDeletionPolicy
    {
        public override void OnCommit(IList<IndexCommit> commits)
        {
        }

        public override void OnInit(IList<IndexCommit> commits)
        {
        }
    }
}