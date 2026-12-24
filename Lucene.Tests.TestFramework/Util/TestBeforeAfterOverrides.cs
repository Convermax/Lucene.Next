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

public class TestBeforeAfterOverrides : WithNestedTests
{
    public TestBeforeAfterOverrides() : base(true)
    {
    }

    public class Before1 : WithNestedTests.AbstractNestedTest
    {
        [Before]
        public virtual void Before()
        {
        }

        public virtual void TestEmpty()
        {
        }
    }

    public class Before2 : Before1
    {
    }

    public class Before3 : Before2
    {
        [Before]
        public override void Before()
        {
        }
    }

    public class After1 : WithNestedTests.AbstractNestedTest
    {
        [After]
        public virtual void After()
        {
        }

        public virtual void TestEmpty()
        {
        }
    }

    public class After2 : Before1
    {
    }

    public class After3 : Before2
    {
        [After]
        public virtual void After()
        {
        }
    }

    [Fact]
    public virtual void TestBefore()
    {
        Result result = JUnitCore.RunClasses(typeof(Before3));
        DummyAssert.AssertEquals(1, result.GetFailureCount());
        DummyAssert.AssertTrue(result.GetFailures()[0].GetTrace().Contains("There are overridden methods"));
    }

    [Fact]
    public virtual void TestAfter()
    {
        Result result = JUnitCore.RunClasses(typeof(Before3));
        DummyAssert.AssertEquals(1, result.GetFailureCount());
        DummyAssert.AssertTrue(result.GetFailures()[0].GetTrace().Contains("There are overridden methods"));
    }
}
