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
public class TestSeedFromUncaught : WithNestedTests
{
    public class ThrowInUncaught : AbstractNestedTest
    {
        public virtual void TestFoo()
        {
            ThreadWrapper t = new AnonymousThreadWrapper();
            t.Start();
            t.Join();
        }

        private sealed class AnonymousThreadWrapper : ThreadWrapper
        {
            public void Run()
            {
                throw new Exception("foobar");
            }
        }
    }

    public TestSeedFromUncaught() : base(true)
    {
    }

    /// <summary>
    /// Verify super method calls on {@link LuceneTestCase#setUp()}.
    /// </summary>
    public virtual void TestUncaughtDumpsSeed()
    {
        Result result = JUnitCore.RunClasses(typeof(ThrowInUncaught));
        AssertFailureCount(1, result);
        Org.Apache.Lucene.Tests.Store.MockDirectoryWrapper.Failure f = result.GetFailures()[0];
        string trace = f.GetTrace();
        DummyAssert.AssertTrue(trace.Contains("SeedInfo.seed("));
        DummyAssert.AssertTrue(trace.Contains("foobar"));
    }
}