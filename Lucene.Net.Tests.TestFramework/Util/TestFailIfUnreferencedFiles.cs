using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Store;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Tests.Util;
public class TestFailIfUnreferencedFiles : WithNestedTests
{
    public TestFailIfUnreferencedFiles() : base(true)
    {
    }

    public class Nested1 : WithNestedTests.AbstractNestedTest
    {
        public virtual void TestDummy()
        {
            MockDirectoryWrapper dir = LuceneTestCase.NewMockDirectory();
            dir.SetAssertNoUnrefencedFilesOnClose(true);
            Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(null));
            iw.AddDocument(new Org.Apache.Lucene.Document.Document());
            iw.Dispose();
            Org.Apache.Lucene.Store.IndexOutput output = dir.CreateOutput("_hello.world", IOContext.DEFAULT);
            output.WriteString("i am unreferenced!");
            output.Dispose();
            dir.Sync(Collections.Singleton("_hello.world"));
            dir.Dispose();
        }
    }

    public virtual void TestFailIfUnreferencedFiles()
    {
        Result r = JUnitCore.RunClasses(typeof(Nested1));
        RandomizedTest.AssumeTrue("Ignoring nested test, very likely zombie threads present.", r.GetIgnoreCount() == 0);
        // We are suppressing output anyway so dump the failures.
        foreach (Org.Apache.Lucene.Tests.Store.MockDirectoryWrapper.Failure f in r.GetFailures())
        {
            System.@out.Println(f.GetTrace());
        }

        DummyAssert.AssertEquals("Expected exactly one failure.", 1, r.GetFailureCount());
        DummyAssert.AssertTrue("Expected unreferenced files assertion.", r.GetFailures()[0].GetTrace().Contains("unreferenced files:"));
    }
}