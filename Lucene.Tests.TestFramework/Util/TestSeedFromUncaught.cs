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

public class TestSeedFromUncaught : WithNestedTests
{
    public class ThrowInUncaught : AbstractNestedTest
    {
        [Fact]
        public virtual void TestFoo()
        {
            ThreadWrapper t = new AnonymousThreadWrapper();
            t.Start();
            t.Join();
        }

        private sealed class AnonymousThreadWrapper : ThreadWrapper
        {
            public override void Run()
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
    [Fact]
    public virtual void TestUncaughtDumpsSeed()
    {
        Result result = JUnitCore.RunClasses(typeof(ThrowInUncaught));
        AssertFailureCount(1, result);
        Failure f = result.GetFailures()[0];
        string trace = f.GetTrace();
        DummyAssert.AssertTrue(trace.Contains("SeedInfo.seed("));
        DummyAssert.AssertTrue(trace.Contains("foobar"));
    }
}
