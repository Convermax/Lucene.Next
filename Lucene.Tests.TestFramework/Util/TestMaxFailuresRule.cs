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

public class TestMaxFailuresRule : WithNestedTests
{
    public TestMaxFailuresRule() : base(true)
    {
    }

    public class Nested : WithNestedTests.AbstractNestedTest
    {
        public static readonly int TOTAL_ITERS = 500;
        public static readonly int DESIRED_FAILURES = TOTAL_ITERS / 10;
        private int numFails = 0;
        private int numIters = 0;
        [Repeat(iterations: TOTAL_ITERS)]
        public virtual void TestFailSometimes()
        {
            numIters++;
            bool fail = LuceneTestCase.Random().NextInt(5) == 0;
            if (fail)
                numFails++;
            // some seeds are really lucky ... so cheat.
            if (numFails < DESIRED_FAILURES && DESIRED_FAILURES <= TOTAL_ITERS - numIters)
            {
                fail = true;
            }

            DummyAssert.AssertFalse(fail);
        }
    }

    [Fact]
    public virtual void TestMaxFailures()
    {
        LuceneTestCase.ReplaceMaxFailureRule(new TestRuleIgnoreAfterMaxFailures(2));
        JUnitCore core = new JUnitCore();
        StringBuilder results = new StringBuilder();
        core.AddListener(new AnonymousRunListener(results));
        Result result = core.Run(typeof(Nested));
        DummyAssert.AssertEquals(500, result.GetRunCount());
        DummyAssert.AssertEquals(0, result.GetIgnoreCount());
        DummyAssert.AssertEquals(2, result.GetFailureCount());
        // Make sure we had exactly two failures followed by assumption-failures
        // resulting from ignored tests.
        DummyAssert.AssertTrue(results.ToString(), results.ToString().Matches("(S*F){2}A+"));
    }

    private sealed class AnonymousRunListener : RunListener
    {
        internal char lastTest;
        private StringBuilder results;

        public AnonymousRunListener(StringBuilder results)
        {
            this.results = results;
        }

        public void TestStarted(Description description)
        {
            // success.
            lastTest = 'S';
        }

        public void TestAssumptionFailure(Failure failure)
        {
            // assumption failure.
            lastTest = 'A';
        }

        public void TestFailure(Failure failure)
        {
            // failure
            lastTest = 'F';
        }

        public void TestFinished(Description description)
        {
            results.Append(lastTest);
        }
    }

    //[ThreadLeakZombies(Consequence.IGNORE_REMAINING_TESTS)]
    //[ThreadLeakAction(ThreadLeakAction.Action.WARN)]
    //[ThreadLeakScope(Scope.TEST)]
    //[ThreadLeakLingering(linger: 500)]
    public class Nested2 : WithNestedTests.AbstractNestedTest
    {
        public static readonly int TOTAL_ITERS = 10;
        public static CountDownLatch die;
        public static ThreadWrapper zombie;
        public static int testNum;
        [BeforeClass]
        public static void Setup()
        {
            if (Asserts.Enabled && !(zombie == null))
                throw new InvalidOperationException("zombie==null");
            die = new CountDownLatch(1);
            testNum = 0;
        }

        [Repeat(iterations: TOTAL_ITERS)]
        public virtual void TestLeaveZombie()
        {
            if (++testNum == 2)
            {
                zombie = new AnonymousThreadWrapper();
                zombie.Start();
            }
        }

        private sealed class AnonymousThreadWrapper : ThreadWrapper
        {
            public override void Run()
            {
                while (true)
                {
                    try
                    {
                        die.Await();
                        return;
                    }
                    catch (Exception _)
                    {
                    }
                }
            }
        }
    }

    [Fact]
    public virtual void TestZombieThreadFailures()
    {
        LuceneTestCase.ReplaceMaxFailureRule(new TestRuleIgnoreAfterMaxFailures(1));
        JUnitCore core = new JUnitCore();
        StringBuilder results = new StringBuilder();
        core.AddListener(new AnonymousRunListener1(results));
        Result result = core.Run(typeof(Nested2));
        if (Nested2.die != null)
        {
            Nested2.die.CountDown();
            Nested2.zombie.Join();
        }

        base.prevSysOut.Println(results.ToString());
        DummyAssert.AssertEquals(Nested2.TOTAL_ITERS, result.GetRunCount());
        DummyAssert.AssertEquals(results.ToString(), "SFAAAAAAAA", results.ToString());
    }

    private sealed class AnonymousRunListener1 : RunListener
    {
        internal char lastTest;
        private StringBuilder results;

        public AnonymousRunListener1(StringBuilder results)
        {
            this.results = results;
        }

        public void TestStarted(Description description)
        {
            // success.
            lastTest = 'S';
        }

        public void TestAssumptionFailure(Failure failure)
        {
            // assumption failure.
            lastTest = 'A';
        }

        public void TestFailure(Failure failure)
        {
            // failure
            lastTest = 'F';
            DummySystem.@out.Println(failure.GetMessage());
        }

        public void TestFinished(Description description)
        {
            results.Append(lastTest);
        }
    }
}
