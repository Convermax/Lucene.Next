using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Tests.Util;
public class TestFailIfDirectoryNotClosed : WithNestedTests
{
    public TestFailIfDirectoryNotClosed() : base(true)
    {
    }

    public class Nested1 : WithNestedTests.AbstractNestedTest
    {
        public virtual void TestDummy()
        {
            Org.Apache.Lucene.Store.Directory dir = LuceneTestCase.NewDirectory();
            System.@out.Println(dir.ToString());
        }
    }

    public virtual void TestFailIfDirectoryNotClosed()
    {
        Result r = JUnitCore.RunClasses(typeof(Nested1));
        RandomizedTest.AssumeTrue("Ignoring nested test, very likely zombie threads present.", r.GetIgnoreCount() == 0);
        AssertFailureCount(1, r);
        DummyAssert.AssertTrue(r.GetFailures()[0].ToString().Contains("Resource in scope SUITE failed to close"));
    }
}