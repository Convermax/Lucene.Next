using Lucene.Document;
using Lucene.Index;
using static Lucene.Index.IndexWriterConfig;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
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

namespace Lucene.Store;
public class TestLockFactory : LuceneTestCase
{
    public virtual void TestCustomLockFactory()
    {
        MockLockFactory lf = new MockLockFactory();
        Lucene.Store.Directory dir = new MockDirectoryWrapper(Random(), new ByteBuffersDirectory(lf));
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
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
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        // required so the second open succeed
        writer.Commit();
        // Create a 2nd IndexWriter.  This is normally not allowed but it should run through since we're
        // not
        // using any locks:
        Lucene.Index.IndexWriter writer2 = null;
        try
        {
            writer2 = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND));
        }
        catch (Exception e)
        {
            e.PrintStackTrace(DummySystem.@out);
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
        public IDictionary<string, Lucene.Store.Lock> locksCreated = Collections.SynchronizedMap(new Dictionary<string, Lucene.Store.Lock>());
        public override Lucene.Store.Lock ObtainLock(Lucene.Store.Directory dir, string lockName)
        {
            lock (this)
            {
                Lucene.Store.Lock @lock = new MockLock();
                locksCreated.Put(lockName, @lock);
                return @lock;
            }
        }

        public class MockLock : Lucene.Store.Lock
        {
            public override void Dispose()
            {
            }

            public override void EnsureValid()
            {
            }
        }
    }

    private void AddDoc(Lucene.Index.IndexWriter writer)
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("content", "aaa", Field.Store.NO));
        writer.AddDocument(doc);
    }
}