using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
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
using static Org.Apache.Lucene.Util.Fst.Util;
using Result = Special.Result;

namespace Lucene.Tests.Util;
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
            Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(null));
            iw.AddDocument(new Lucene.Document.Document());
            iw.Dispose();
            Lucene.Store.IndexOutput output = dir.CreateOutput("_hello.world", this.pclass.IOContext.DEFAULT);
            output.WriteString("i am unreferenced!");
            output.Dispose();
            dir.Sync(Collections.Singleton("_hello.world"));
            dir.Dispose();
        }

        private readonly TestFailIfUnreferencedFiles pclass;
    }

    public virtual void DoTestFailIfUnreferencedFiles()
    {
        Result r = JUnitCore.RunClasses(typeof(Nested1));
        RandomizedTest.AssumeTrue("Ignoring nested test, very likely zombie threads present.", r.GetIgnoreCount() == 0);
        // We are suppressing output anyway so dump the failures.
        foreach (Failure f in r.GetFailures())
        {
            DummySystem.@out.Println(f.GetTrace());
        }

        DummyAssert.AssertEquals("Expected exactly one failure.", 1, r.GetFailureCount());
        DummyAssert.AssertTrue("Expected unreferenced files assertion.", r.GetFailures()[0].GetTrace().Contains("unreferenced files:"));
    }
}