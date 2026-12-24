using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using static Lucene.Index.IndexWriterConfig;

namespace Lucene.Store;

public class TestLockFactory : LuceneTestCase
{
    public virtual void TestCustomLockFactory()
    {
        MockLockFactory lf = new MockLockFactory();
        Directory dir = new MockDirectoryWrapper(Random(), new ByteBuffersDirectory(lf));
        IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())));
        // add 100 documents (so that commit lock is used)
        for (int i = 0; i < 100; i++)
        {
            AddDoc(writer);
        }

        // Both write lock and commit lock should have been created:
        AssertEquals("# of unique locks created (after instantiating IndexWriter)", 1, lf.locksCreated.Count);
        writer.Dispose();
    }

    // Verify: we can use the NoLockFactory w/ no exceptions raised.
    // Verify: NoLockFactory allows two IndexWriters
    public virtual void TestDirectoryNoLocking()
    {
        MockDirectoryWrapper dir = new MockDirectoryWrapper(Random(), new ByteBuffersDirectory(NoLockFactory.INSTANCE));
        IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())));
        // required so the second open succeed
        writer.Commit();
        // Create a 2nd IndexWriter.  This is normally not allowed but it should run through since we're
        // not
        // using any locks:
        IndexWriter writer2 = null;
        try
        {
            writer2 = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND));
        }
        catch (Exception e)
        {
            e.PrintStackTrace(JavaSystem.@out);
            Fail("Should not have hit an IOException with no locking");
        }

        writer.Dispose();
        if (writer2 != null)
        {
            writer2.Dispose();
        }
    }

    internal class MockLockFactory : LockFactory
    {
        public IDictionary<string, Lock> locksCreated = Collections.SynchronizedMap(new Dictionary<string, Lock>());
        public override Lock ObtainLock(Directory dir, string lockName)
        {
            lock (this)
            {
                Lock @lock = new MockLock();
                locksCreated.Put(lockName, @lock);
                return @lock;
            }
        }

        public class MockLock : Lock
        {
            public override void Dispose()
            {
            }

            public override void EnsureValid()
            {
            }
        }
    }

    private void AddDoc(IndexWriter writer)
    {
        Document doc = new Document();
        doc.Add(NewTextField("content", "aaa", Field.Store.NO));
        writer.AddDocument(doc);
    }
}
