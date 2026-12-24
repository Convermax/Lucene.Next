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

public class TestSetupTeardownChaining : WithNestedTests
{
    public class NestedSetupChain : AbstractNestedTest
    {
        public override void SetUp()
        {
            // missing call.
            DummySystem.@out.Println("Hello.");
        }

        [Fact]
        public virtual void TestMe()
        {
        }
    }

    public class NestedTeardownChain : AbstractNestedTest
    {
        public override void Dispose()
        {
        }

        [Fact]
        public virtual void TestMe()
        {
        }
    }

    public TestSetupTeardownChaining() : base(true)
    {
    }

    /// <summary>
    /// Verify super method calls on {@link LuceneTestCase#setUp()}.
    /// </summary>
    [Fact]
    public virtual void TestSetupChaining()
    {
        Result result = JUnitCore.RunClasses(typeof(NestedSetupChain));
        DummyAssert.AssertEquals(1, result.GetFailureCount());
        Failure failure = result.GetFailures()[0];
        DummyAssert.AssertTrue(failure.GetMessage().Contains("One of the overrides of setUp does not propagate the call."));
    }

    /// <summary>
    /// Verify super method calls on {@link LuceneTestCase#tearDown()}.
    /// </summary>
    [Fact]
    public virtual void TestTeardownChaining()
    {
        Result result = JUnitCore.RunClasses(typeof(NestedTeardownChain));
        DummyAssert.AssertEquals(1, result.GetFailureCount());
        Failure failure = result.GetFailures()[0];
        DummyAssert.AssertTrue(failure.GetMessage().Contains("One of the overrides of tearDown does not propagate the call."));
    }
}
