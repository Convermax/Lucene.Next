using Lucene.Index;
using static Lucene.Index.IndexWriterConfig;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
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
public class TestSingleInstanceLockFactory : BaseLockFactoryTestCase
{
    protected override Lucene.Store.Directory GetDirectory(System.IO.FileSystemInfo path)
    {
        return NewDirectory(Random(), new SingleInstanceLockFactory());
    }

    // Verify: basic locking on single instance lock factory (can't create two IndexWriters)
    public virtual void TestDefaultLockFactory()
    {
        ByteBuffersDirectory dir = new ByteBuffersDirectory();
        AssertTrue(dir.lockFactory is SingleInstanceLockFactory);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        // Create a 2nd IndexWriter.  This should fail.
        ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() =>
        {
            new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND));
        }));
        writer.Dispose();
    }
}