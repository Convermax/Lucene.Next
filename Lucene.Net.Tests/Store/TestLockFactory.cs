using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Index.IndexWriterConfig;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Store;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Store;
public class TestLockFactory : LuceneTestCase
{
    public virtual void TestCustomLockFactory()
    {
        MockLockFactory lf = new MockLockFactory();
        Org.Apache.Lucene.Store.Directory dir = new MockDirectoryWrapper(Random(), new ByteBuffersDirectory(lf));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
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
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        // required so the second open succeed
        writer.Commit();
        // Create a 2nd IndexWriter.  This is normally not allowed but it should run through since we're
        // not
        // using any locks:
        Org.Apache.Lucene.Index.IndexWriter writer2 = null;
        try
        {
            writer2 = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND));
        }
        catch (Exception e)
        {
            e.PrintStackTrace(System.@out);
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
        public Dictionary<string, Org.Apache.Lucene.Store.Lock> locksCreated = Collections.SynchronizedMap(new Dictionary<string, Org.Apache.Lucene.Store.Lock>());
        public override Org.Apache.Lucene.Store.Lock ObtainLock(Org.Apache.Lucene.Store.Directory dir, string lockName)
        {
            lock (this)
            {
                Org.Apache.Lucene.Store.Lock @lock = new MockLock();
                locksCreated.Put(lockName, @lock);
                return @lock;
            }
        }

        public class MockLock : Org.Apache.Lucene.Store.Lock
        {
            public override void Dispose()
            {
            }

            public override void EnsureValid()
            {
            }
        }
    }

    private void AddDoc(Org.Apache.Lucene.Index.IndexWriter writer)
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("content", "aaa", Field.Store.NO));
        writer.AddDocument(doc);
    }
}