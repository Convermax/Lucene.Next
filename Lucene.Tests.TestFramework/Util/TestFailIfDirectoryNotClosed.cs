using Lucene.Store;
using Org.Assertj.Core.Api;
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
using Result = Special.Result;

namespace Lucene.Tests.Util;

public class TestFailIfDirectoryNotClosed : WithNestedTests
{
    public TestFailIfDirectoryNotClosed() : base(true)
    {
    }

    public class Nested1 : WithNestedTests.AbstractNestedTest
    {
        public virtual void TestDummy()
        {
            Lucene.Store.Directory dir = LuceneTestCase.NewDirectory();
            DummySystem.@out.Println(dir.ToString());
        }
    }

    public virtual void DoTestFailIfDirectoryNotClosed()
    {
        Result r = JUnitCore.RunClasses(typeof(Nested1));
        RandomizedTest.AssumeTrue("Ignoring nested test, very likely zombie threads present.", r.GetIgnoreCount() == 0);
        AssertFailureCount(1, r);
        Assertions.AssertThat(r.GetFailures()).AnyMatch(((failure) =>
        {
            return failure.ToString().Contains(AssertDirectoryClosed.MSG_PREFIX);
        }));
    }
}
