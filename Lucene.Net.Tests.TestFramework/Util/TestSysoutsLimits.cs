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

namespace Lucene.Tests.Util;
public class TestSysoutsLimits : WithNestedTests
{
    public TestSysoutsLimits() : base(false)
    {
    }

    public class ParentNestedTest : LuceneTestCase, TestRuleIgnoreTestSuites.NestedTestSuite
    {
        [BeforeClass]
        public static void OnlyWhenNested()
        {
            AssumeTrue("Only runs when nested", TestRuleIgnoreTestSuites.IsRunningNested());
        }
    }

    [TestRuleLimitSysouts.Limit(bytes: 10)]
    public class OverSoftLimit : ParentNestedTest
    {
        public virtual void TestWrite()
        {
            System.@out.Print(RandomizedTest.RandomAsciiLettersOfLength(10));
        }
    }

    [Test]
    public virtual void TestOverSoftLimit()
    {
        JUnitCore core = new JUnitCore();
        Result result = core.Run(typeof(OverSoftLimit));
        string msg = result.GetFailures().Stream().Map(((failure) => failure.GetMessage())).Collect(Collectors.Joining("\n"));
        DummyAssert.AssertTrue(msg, msg.Contains("The test or suite printed 10 bytes"));
    }

    [TestRuleLimitSysouts.Limit(bytes: 10)]
    public class UnderLimit : ParentNestedTest
    {
        public virtual void TestWrite()
        {
            System.@out.Print(RandomizedTest.RandomAsciiLettersOfLength(9));
        }
    }

    [Test]
    public virtual void TestUnderLimit()
    {
        JUnitCore core = new JUnitCore();
        Result result = core.Run(typeof(UnderLimit));
        string msg = result.GetFailures().Stream().Map(((failure) => failure.GetMessage())).Collect(Collectors.Joining("\n"));
        DummyAssert.AssertTrue(msg, msg.IsEmpty());
    }

    [TestRuleLimitSysouts.Limit(bytes: 10, hardLimit: 20)]
    public class OverHardLimit : ParentNestedTest
    {
        public virtual void TestWrite()
        {
            System.@out.Print("1234567890");
            System.@out.Print("-marker1-");
            System.@out.Print("-marker2-");
            System.@out.Flush();
            System.@out.Print("-marker3-");
            System.@out.Flush();
            System.@out.Print("-marker4-");
            System.@out.Flush();
        }
    }

    [Test]
    public virtual void OverHardLimit()
    {
        JUnitCore core = new JUnitCore();
        Result result = core.Run(typeof(OverHardLimit));
        string msg = result.GetFailures().Stream().Map(((failure) => failure.GetMessage())).Collect(Collectors.Joining("\n"));
        DummyAssert.AssertTrue(msg, msg.Contains("Hard limit was enforced"));
        DummyAssert.AssertTrue(msg, msg.Contains("The test or suite printed 46 bytes"));
    }
}