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

public class TestSysoutsLimits : WithNestedTests
{
    public TestSysoutsLimits() : base(false)
    {
    }

    [TestRuleLimitSysouts.Limit(bytes: TestRuleLimitSysouts.DEFAULT_LIMIT, hardLimit: TestRuleLimitSysouts.DEFAULT_HARD_LIMIT)]
    public class ParentNestedTest : RandomizedTest, TestRuleIgnoreTestSuites.NestedTestSuite
    {
        public static readonly TestRule classRules;
        static ParentNestedTest()
        {
            var suiteFailureMarker = new TestRuleMarkFailure();
            classRules = RuleChain.OuterRule(new TestRuleIgnoreTestSuites()).Around(suiteFailureMarker).Around(new TestRuleLimitSysouts(suiteFailureMarker));
        }

        [BeforeClass]
        public static void OnlyWhenNested()
        {
            Assume.AssumeTrue("Only runs when nested", TestRuleIgnoreTestSuites.IsRunningNested());
        }
    }

    [TestRuleLimitSysouts.Limit(bytes: 10)]
    public class OverSoftLimit : ParentNestedTest
    {
        [Test]
        public virtual void TestWrite()
        {
            DummySystem.@out.Print(RandomizedTest.RandomAsciiLettersOfLength(10));
        }
    }

    [Fact]
    public virtual void TestOverSoftLimit()
    {
        JUnitCore core = new JUnitCore();
        Result result = core.Run(typeof(OverSoftLimit));
        string msg = result.GetFailures().Stream().Map(((failure) => failure.GetMessage())).Collect(Collectors.Joining("\n"));
        DummyAssert.AssertTrue(msg, msg.Contains("The test or suite printed 10 bytes"));
    }

    [Fact]
    public virtual void TestNotEnforcedWhenRepeatingTestCases()
    {
        string iters = DummySystem.SYSPROP_ITERATIONS();
        try
        {
            // Still apply limit for single iter.
            DummySystem.SetProperty(iters, "1");
            DummyAssert.AssertEquals(1, new JUnitCore().Run(typeof(OverSoftLimit)).GetFailureCount());

            DummySystem.SetProperty(iters, "3");
            DummyAssert.AssertEquals(0, new JUnitCore().Run(typeof(OverSoftLimit)).GetFailureCount());
        }
        finally
        {
            DummySystem.ClearProperty(iters);
        }
    }

    [TestRuleLimitSysouts.Limit(bytes: 10)]
    public class UnderLimit : ParentNestedTest
    {
        [Test]
        public virtual void TestWrite()
        {
            DummySystem.@out.Print(RandomizedTest.RandomAsciiLettersOfLength(9));
        }
    }

    [Fact]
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
        [Test]
        public virtual void TestWrite()
        {
            DummySystem.@out.Print("1234567890");
            DummySystem.@out.Print("-marker1-");
            DummySystem.@out.Print("-marker2-");
            DummySystem.@out.Flush();
            DummySystem.@out.Print("-marker3-");
            DummySystem.@out.Flush();
            DummySystem.@out.Print("-marker4-");
            DummySystem.@out.Flush();
        }
    }

    public virtual void DoOverHardLimit()
    {
        JUnitCore core = new JUnitCore();
        Result result = core.Run(typeof(OverHardLimit));
        string msg = result.GetFailures().Stream().Map(((failure) => failure.GetMessage())).Collect(Collectors.Joining("\n"));
        DummyAssert.AssertTrue(msg, msg.Contains("Hard limit was enforced"));
        DummyAssert.AssertTrue(msg, msg.Contains("The test or suite printed 46 bytes"));
    }
}
