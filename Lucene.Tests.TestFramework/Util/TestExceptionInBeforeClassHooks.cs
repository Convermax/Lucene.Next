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

public class TestExceptionInBeforeClassHooks : WithNestedTests
{
    public TestExceptionInBeforeClassHooks() : base(true)
    {
    }

    public class Nested1 : WithNestedTests.AbstractNestedTest
    {
        [BeforeClass]
        public static void BeforeClass()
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

        public virtual void Test()
        {
        }
    }

    public class Nested2 : WithNestedTests.AbstractNestedTest
    {
        public virtual void Test1()
        {
            ThreadWrapper t = new AnonymousThreadWrapper1();
            t.Start();
            t.Join();
        }

        private sealed class AnonymousThreadWrapper1 : ThreadWrapper
        {
            public override void Run()
            {
                throw new Exception("foobar1");
            }
        }

        public virtual void Test2()
        {
            ThreadWrapper t = new AnonymousThreadWrapper2();
            t.Start();
            t.Join();
        }

        private sealed class AnonymousThreadWrapper2 : ThreadWrapper
        {
            public override void Run()
            {
                throw new Exception("foobar2");
            }
        }

        public virtual void Test3()
        {
            ThreadWrapper t = new AnonymousThreadWrapper3();
            t.Start();
            t.Join();
        }

        private sealed class AnonymousThreadWrapper3 : ThreadWrapper
        {
            public override void Run()
            {
                throw new Exception("foobar3");
            }
        }
    }

    public class Nested3 : WithNestedTests.AbstractNestedTest
    {
        [Before]
        public virtual void RunBeforeTest()
        {
            ThreadWrapper t = new AnonymousThreadWrapper4();
            t.Start();
            t.Join();
        }

        private sealed class AnonymousThreadWrapper4 : ThreadWrapper
        {
            public override void Run()
            {
                throw new Exception("foobar");
            }
        }

        public virtual void Test1()
        {
        }
    }

    [Fact]
    public virtual void TestExceptionInBeforeClassFailsTheTest()
    {
        Result runClasses = JUnitCore.RunClasses(typeof(Nested1));
        AssertFailureCount(1, runClasses);
        DummyAssert.AssertEquals(1, runClasses.GetRunCount());
        DummyAssert.AssertTrue(runClasses.GetFailures()[0].GetTrace().Contains("foobar"));
    }

    [Fact]
    public virtual void TestExceptionWithinTestFailsTheTest()
    {
        Result runClasses = JUnitCore.RunClasses(typeof(Nested2));
        AssertFailureCount(3, runClasses);
        DummyAssert.AssertEquals(3, runClasses.GetRunCount());
        List<string> foobars = new List<string>();
        foreach (Failure f in runClasses.GetFailures())
        {
            Matcher m = new Regex("foobar[0-9]+").Matcher(f.GetTrace());
            while (m.Find())
            {
                foobars.Add(m.Group());
            }
        }

        Collections.Sort(foobars);
        DummyAssert.AssertEquals("[foobar1, foobar2, foobar3]", DummyArrays.ToString(foobars.ToArray()));
    }

    [Fact]
    public virtual void TestExceptionWithinBefore()
    {
        Result runClasses = JUnitCore.RunClasses(typeof(Nested3));
        AssertFailureCount(1, runClasses);
        DummyAssert.AssertEquals(1, runClasses.GetRunCount());
        DummyAssert.AssertTrue(runClasses.GetFailures()[0].GetTrace().Contains("foobar"));
    }
}
