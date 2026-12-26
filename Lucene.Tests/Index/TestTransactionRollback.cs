using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestTransactionRollback : LuceneTestCase
{
    private static readonly string FieldRecordId = "record_id";
    private Directory dir;
    // Rolls back index to a chosen ID
    private void RollBackLast(int id)
    {
        // System.out.println("Attempting to rollback to "+id);
        string ids = "-" + id;
        IndexCommit last = null;
        ICollection<IndexCommit> commits = DirectoryReader.ListCommits(dir);
        for (IEnumerator<IndexCommit> iterator = commits.GetEnumerator(); iterator.MoveNext();)
        {
            IndexCommit commit = iterator.Current;
            IDictionary<string, string> ud = commit.UserData;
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

        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.IndexDeletionPolicy = new RollbackDeletionPolicy(id);
        iwc.IndexCommit = last;
        IndexWriter w = new IndexWriter(dir, iwc);
        Dictionary<string, string> data = new Dictionary<string, string>();
        data.Put("index", "Rolled back to 1-" + id);
        w.SetLiveCommitData(data.GetEntrySet());
        w.Dispose();
    }

    public virtual void TestRepeatedRollBacks()
    {
        int expectedLastRecordId = 100;
        while (expectedLastRecordId > 10)
        {
            expectedLastRecordId -= 10;
            RollBackLast(expectedLastRecordId);
            JavaBitSet expecteds = new JavaBitSet(100);
            expecteds.Set(1, expectedLastRecordId + 1, true);
            CheckExpecteds(expecteds);
        }
    }

    private void CheckExpecteds(JavaBitSet expecteds)
    {
        IndexReader r = DirectoryReader.Open(dir);
        // Perhaps not the most efficient approach but meets our
        // needs here.
        IBits liveDocs = MultiBits.GetLiveDocs(r);
        StoredFields storedFields = r.GetStoredFields();
        for (int i = 0; i < r.MaxDoc; i++)
        {
            if (liveDocs == null || liveDocs[i])
            {
                string sval = storedFields.GetDocument(i)[FieldRecordId];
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
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.IndexDeletionPolicy = sdp;
        IndexWriter w = new IndexWriter(dir, iwc);
        for (int currentRecordId = 1; currentRecordId <= 100; currentRecordId++)
        {
            Document doc = new Document();
            doc.Add(NewTextField(FieldRecordId, "" + currentRecordId, Field.Store.Yes));
            w.AddDocument(doc);
            if (currentRecordId % 10 == 0)
            {
                Dictionary<string, string> data = new Dictionary<string, string>();
                data.Put("index", "records 1-" + currentRecordId);
                w.SetLiveCommitData(data.GetEntrySet());
                w.Commit();
            }
        }

        w.Dispose();
    }

    public override void Dispose()
    {
        dir.Dispose();
        base.Dispose();
    }

    // Rolls back to previous commit point
    internal class RollbackDeletionPolicy : IndexDeletionPolicy
    {
        private int rollbackPoint;
        public RollbackDeletionPolicy(int rollbackPoint)
        {
            this.rollbackPoint = rollbackPoint;
        }

        public override void OnCommit(IReadOnlyList<IndexCommit> commits)
        {
        }

        public override void OnInit(IReadOnlyList<IndexCommit> commits)
        {
            foreach (IndexCommit commit in commits)
            {
                IDictionary<string, string> userData = commit.UserData;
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
        public override void OnCommit(IReadOnlyList<IndexCommit> commits)
        {
        }

        public override void OnInit(IReadOnlyList<IndexCommit> commits)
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
            IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
            iwc.IndexDeletionPolicy = new DeleteLastCommitPolicy();
            new IndexWriter(dir, iwc).Dispose();
            IndexReader r = DirectoryReader.Open(dir);
            AssertEquals(100, r.NumDocs);
            r.Dispose();
        }
    }

    // Keeps all commit points (used to build index)
    internal class KeepAllDeletionPolicy : IndexDeletionPolicy
    {
        public override void OnCommit(IReadOnlyList<IndexCommit> commits)
        {
        }

        public override void OnInit(IReadOnlyList<IndexCommit> commits)
        {
        }
    }
}
