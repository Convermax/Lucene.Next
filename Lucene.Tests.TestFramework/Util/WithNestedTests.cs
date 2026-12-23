using static Lucene.Tests.Util.LuceneTestCase;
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
using System.Text.Unicode;

namespace Lucene.Tests.Util;
public abstract class WithNestedTests: IDisposable
{
    [SuppressSysoutChecks(bugUrl: "WithNestedTests has its own stream capture.")]
    public abstract class AbstractNestedTest : LuceneTestCase, TestRuleIgnoreTestSuites.NestedTestSuite
    {
        protected static bool IsRunningNested()
        {
            return TestRuleIgnoreTestSuites.IsRunningNested();
        }
    }

    private readonly bool suppressOutputStreams;
    protected WithNestedTests(bool suppressOutputStreams)
    {
        this.suppressOutputStreams = suppressOutputStreams;
        this.Before();
    }

    protected System.IO.TextWriter prevSysErr;
    protected System.IO.TextWriter prevSysOut;
    private System.IO.MemoryStream sysout;
    private System.IO.MemoryStream syserr;
    public static readonly TestRule classRules = RuleChain.OuterRule(new AnonymousTestRuleAdapter());
    private sealed class AnonymousTestRuleAdapter : TestRuleAdapter
    {
        private TestRuleIgnoreAfterMaxFailures prevRule;
        protected override void Before()
        {
            if (!IsPropertyEmpty(DummySystem.SYSPROP_TESTFILTER()) || !IsPropertyEmpty(DummySystem.SYSPROP_TESTCLASS()) || !IsPropertyEmpty(DummySystem.SYSPROP_TESTMETHOD()) || !IsPropertyEmpty(DummySystem.SYSPROP_ITERATIONS()))
            {
                // We're running with a complex test filter that is properly handled by classes
                // which are executed by RandomizedRunner. The "outer" classes testing
                // LuceneTestCase
                // itself are executed by the default JUnit runner and would always be executed.
                // We thus always skip execution if any filtering is detected.
                Assume.AssumeTrue(false);
            }

            // Check zombie threads from previous suites. Don't run if zombies are around.
            RandomizedTest.AssumeFalse(DummySystem.HasZombieThreads());
            TestRuleIgnoreAfterMaxFailures newRule = new TestRuleIgnoreAfterMaxFailures(int.MaxValue);
            prevRule = LuceneTestCase.ReplaceMaxFailureRule(newRule);
            RandomizedTest.AssumeFalse(FailureMarker.HadFailures());
        }

        protected override void AfterAlways(IList<Exception> errors)
        {
            if (prevRule != null)
            {
                LuceneTestCase.ReplaceMaxFailureRule(prevRule);
            }

            FailureMarker.ResetFailures();
        }

        private bool IsPropertyEmpty(string propertyName)
        {
            string value = DummySystem.GetProperty(propertyName);
            return value == null || value.Trim().IsEmpty();
        }
    }

    /// <summary>
    /// Restore properties after test.
    /// </summary>
    public readonly TestRule rules;
    WithNestedTests()
    {
        TestRuleMarkFailure marker = new TestRuleMarkFailure();
        rules = RuleChain.OuterRule(new TestRuleRestoreSystemProperties(TestRuleIgnoreTestSuites.PROPERTY_RUN_NESTED)).Around(new AnonymousTestRuleAdapter1(this, marker)).Around(marker);
    }

    private sealed class AnonymousTestRuleAdapter1 : TestRuleAdapter
    {
        private readonly WithNestedTests pclass;
        private readonly TestRuleMarkFailure marker;

        public AnonymousTestRuleAdapter1(WithNestedTests pclass, TestRuleMarkFailure marker)
        {
            this.pclass = pclass;
            this.marker = marker;
        }

        protected override void AfterAlways(IList<Exception> errors)
        {
            if (marker.HadFailures() && this.pclass.suppressOutputStreams)
            {
                DummySystem.@out.Println("sysout from nested test: " + this.pclass.GetSysOut() + "\n");
                DummySystem.@out.Println("syserr from nested test: " + this.pclass.GetSysErr());
            }
        }
    }

    public void Before()
    {
        if (suppressOutputStreams)
        {
            prevSysOut = DummySystem.@out;
            prevSysErr = DummySystem.err;
            sysout = new System.IO.MemoryStream();
            StreamWriter newOut = new System.IO.StreamWriter(sysout, Encoding.UTF8);
            newOut.AutoFlush = true;
            DummySystem.SetOut(newOut);
            syserr = new System.IO.MemoryStream();
            StreamWriter newErr = new System.IO.StreamWriter(syserr, Encoding.UTF8);
            newErr.AutoFlush = true;
            DummySystem.SetErr(newErr);
        }

        FailureMarker.ResetFailures();
        DummySystem.SetProperty(TestRuleIgnoreTestSuites.PROPERTY_RUN_NESTED, "true");
    }
    

    public void Dispose()
    {
        if (suppressOutputStreams)
        {
            DummySystem.@out.Flush();
            DummySystem.err.Flush();
            DummySystem.SetOut(prevSysOut);
            DummySystem.SetErr(prevSysErr);
        }
    }

    protected virtual void AssertFailureCount(int expected, Special.Result result)
    {
        if (result.GetFailureCount() != expected)
        {
            StringBuilder b = new StringBuilder();
            foreach (Failure f in result.GetFailures())
            {
                b.Append("\n\n");
                b.Append(f.GetMessage());
                b.Append("\n");
                b.Append(f.GetTrace());
            }

            DummyAssert.AssertFalse("Expected failures: " + expected + " but was " + result.GetFailureCount() + ", failures below: " + b, true);
        }
    }

    protected virtual string GetSysOut()
    {
        DummyAssert.AssertTrue(suppressOutputStreams);
        DummySystem.@out.Flush();
        return sysout.ToString(Encoding.UTF8);
    }

    protected virtual string GetSysErr()
    {
        DummyAssert.AssertTrue(suppressOutputStreams);
        DummySystem.err.Flush();
        return syserr.ToString(Encoding.UTF8);
    }
}