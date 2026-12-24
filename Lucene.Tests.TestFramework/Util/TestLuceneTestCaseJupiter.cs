using Lucene.Search;
using Lucene.Util;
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

namespace Lucene.Tests.Util;

[Execution(value: ExecutionMode.SAME_THREAD, reason: "single-threaded.")]
public class TestLuceneTestCaseJupiter
{
    /// <summary>
    /// A test class that calls the provided callable at a specific pointcut (callback method, test).
    /// This is used to make unit tests more compact.
    /// </summary>
    internal class CallAtPointcut : LuceneTestCaseJupiter
    {
        internal enum Pointcut
        {
            BEFORE_ALL,
            BEFORE_EACH,
            TEST_NORMAL,
            TEST_DYNAMIC,
            TEST_PARAMETERIZED,
            AFTER_EACH,
            AFTER_ALL
        }

        internal static Dictionary<Pointcut, Executable> pointcuts;
        private static void Call(Pointcut pointcut)
        {
            if (pointcuts.ContainsKey(pointcut))
            {
                pointcuts[pointcut].Execute();
            }
        }

        [BeforeAll]
        internal static void BeforeAll()
        {
            Call(Pointcut.BEFORE_ALL);
        }

        [BeforeEach]
        internal virtual void BeforeEach()
        {
            Call(Pointcut.BEFORE_EACH);
        }

        [Test]
        internal virtual void NormalTestMethod()
        {
            Call(Pointcut.TEST_NORMAL);
        }

        [TestFactory]
        internal virtual Stream<DynamicTest> DynamicTests()
        {
            return Stream.Of(DynamicTest.DynamicTest("dynamicTest", (() =>
            {
                Call(Pointcut.TEST_DYNAMIC);
            })));
        }

        [ParameterizedTest]
        [ValueSource(strings: new[] { "a" })]
        internal virtual void TemplateTest(string unused)
        {
            Call(Pointcut.TEST_PARAMETERIZED);
        }

        [AfterEach]
        internal virtual void AfterEach()
        {
            Call(Pointcut.AFTER_EACH);
        }

        [AfterAll]
        internal static void AfterAll()
        {
            Call(Pointcut.AFTER_ALL);
        }
    }

    /// <summary>
    /// /// Test cases should use parameter-injected [java.util.Random] or a supplier
    ///  /// of [java.util.Random]. Avoid using static methods.
    /// </summary>
    [Nested]
    internal class RandomInjection
    {
        [Test]
        public virtual void TestRandomParameterInjected()
        {
            TestKitBuilder(typeof(T1)).ConfigurationParameter(SysProps.TESTS_SEED.propertyKey, "dead:beef:cafe").Execute().AllEvents().AssertThatEvents().DoNotHave(Event(FinishedWithFailure()));
        }

        internal class T1 : LuceneTestCaseJupiter
        {
            public T1(Random rnd)
            {
                DummyAssert.AssertNotNull(rnd);
            }

            [BeforeAll]
            internal static void BeforeAll(Random rnd)
            {
                DummyAssert.AssertNotNull(rnd);
            }

            [BeforeEach]
            internal virtual void BeforeEach(Random rnd)
            {
                DummyAssert.AssertNotNull(rnd);
            }

            [Test]
            internal virtual void TestMethod(Random rnd)
            {
                DummyAssert.AssertNotNull(rnd);
            }

            [Test]
            internal virtual void TestMethodWithSupplier(Func<Random> supplier)
            {
                DummyAssert.AssertNotNull(supplier);
                DummyAssert.AssertNotNull(supplier.Get());
            }

            [AfterEach]
            internal virtual void AfterEach(Random rnd)
            {
                DummyAssert.AssertNotNull(rnd);
            }

            [AfterAll]
            internal static void AfterAll(Random rnd)
            {
                DummyAssert.AssertNotNull(rnd);
            }
        }
    }

    /// <summary>
    /// /// Verifies that [LuceneTestCaseJupiter.SuiteFailureTracker] correctly tracks test failures
    ///  /// across various lifecycle methods of a [LuceneTestCaseJupiter] subclass.
    /// </summary>
    [Nested]
    internal class SuiteFailureTracking
    {
        private static readonly IList<ThreadWrapper> forkedThreads = new List();
        [AfterEach]
        internal virtual void InterruptAndJoinForkedThreads()
        {
            foreach (var t in forkedThreads)
                t.Interrupt();
            foreach (var t in forkedThreads)
                t.Join();
            forkedThreads.Clear();
        }

        [SuppressForbidden(reason: "Thread sleep")]
        private static void StartSleepingThread(Duration duration)
        {
            StartThread("sleeping-thread", (() =>
            {
                try
                {
                    Thread.Sleep(duration.ToMillis());
                }
                catch (InterruptedException _)
                {
                }
            }));
        }

        private static ThreadWrapper StartThread(string name, Runnable r)
        {
            var t = new ThreadWrapper(r, name);
            forkedThreads.Add(t);
            t.Start();
            return t;
        }

        [Test]
        public virtual void TestNoFailureLeavesMarkerClear()
        {
            TestKitBuilder(typeof(SuccessfulSuite)).Execute().AllEvents().AssertThatEvents().DoNotHave(Event(FinishedWithFailure()));
            DummyAssert.AssertTrue(LuceneTestCaseJupiter.suiteFailureTracker.WasSuccessful());
        }

        internal class SuccessfulSuite : LuceneTestCaseJupiter
        {
            [Test]
            internal virtual void TestMethod()
            {
            }
        }

        [TestFactory]
        internal virtual Stream<DynamicTest> SuiteFailureIsTracked()
        {
            return Stream.Of(CallAtPointcut.Pointcut.Values()).Map(((pointcut) => DynamicTest.DynamicTest(pointcut.Name(), (() =>
            {
                CallAtPointcut.pointcuts = Map.Of(pointcut, Assertions.Fail());
                TestKitBuilder(typeof(CallAtPointcut)).Execute().AllEvents().AssertThatEvents().HaveAtLeast(1, Event(FinishedWithFailure()));
                DummyAssert.AssertFalse(LuceneTestCaseJupiter.suiteFailureTracker.WasSuccessful());
            }))));
        }

        [TestFactory]
        internal virtual Stream<DynamicTest> FailedAssumptionsAreNotFailures()
        {
            return Stream.Of(CallAtPointcut.Pointcut.Values()).MapMulti(((pointcut, downstream) =>
            {
                downstream.Accept(Map.Entry(pointcut, (() =>
                {
                    org.junit.jupiter.api.Assumptions.AssumeTrue(false);
                })));
                downstream.Accept(Map.Entry(pointcut, (() =>
                {
                    org.assertj.core.api.Assumptions.AssumeThat(true).IsFalse();
                })));
                downstream.Accept(Map.Entry(pointcut, (() =>
                {
                    Assume.AssumeTrue(false);
                })));
            })).Map(((entry) =>
            {
                return DynamicTest.DynamicTest(entry.GetKey().Name(), (() =>
                {
                    CallAtPointcut.pointcuts = Map.OfEntries(entry);
                    TestKitBuilder(typeof(CallAtPointcut)).Execute();
                    DummyAssert.AssertTrue(LuceneTestCaseJupiter.suiteFailureTracker.WasSuccessful());
                }));
            }));
        }

        [Test]
        public virtual void TestFailBecauseOfLeakedThreads()
        {
            TestKitBuilder(typeof(FailBecauseOfLeakedThreads)).Execute().AllEvents().AssertThatEvents().HaveAtLeast(1, Event(FinishedWithFailure()));
            DummyAssert.AssertFalse(LuceneTestCaseJupiter.suiteFailureTracker.WasSuccessful());
        }

        [DetectThreadLeaks.LingerTime(millis: 0)]
        internal class FailBecauseOfLeakedThreads : LuceneTestCaseJupiter
        {
            [Test]
            internal virtual void TestMethod()
            {
                StartSleepingThread(Duration.OfSeconds(10));
            }
        }
    }

    /// <summary>
    /// /// Verifies that failing to close a [org.apache.lucene.store.Directory] created during
    ///  /// a test causes a test failure, mirroring the behavior of [TestFailIfDirectoryNotClosed]
    /// </summary>
    [Nested]
    internal class UnclosedDirectoryTracking
    {
        [Test]
        internal virtual void TestFailIfDirectoryNotClosed()
        {
            TestKitBuilder(typeof(LeakyDirectorySuite)).Execute().AllEvents().AssertThatEvents().HaveAtLeast(1, Event(FinishedWithFailure(InstanceOf(typeof(InvalidOperationException)), Message(((msg) => msg.Contains(AssertDirectoryClosed.MSG_PREFIX))))));
        }

        internal class LeakyDirectorySuite : LuceneTestCaseJupiter
        {
            [Test]
            internal virtual void TestLeaksDirectory()
            {
                LuceneTestCaseParent.NewDirectory();
            }
        }
    }

    [Nested]
    internal class ReproduceLinePrinter
    {
        [TestFactory]
        internal virtual Stream<DynamicTest> TestReproLineIsPrinted()
        {
            return Stream.Of(CallAtPointcut.Pointcut.Values()).Map(((pointcut) =>
            {
                return DynamicTest.DynamicTest(pointcut.Name(), (() =>
                {
                    string testOutput = CollectOutputFrom(Map.Of(pointcut, Assertions.Fail()));
                    Assertions.AssertThat(testOutput).Contains(LuceneTestCaseJupiter.PrintReproduceInfoExtension.TEST_REPRO_LEAD).Contains(LuceneTestCaseJupiter.PrintReproduceInfoExtension.TEST_ENV_LEAD);
                }));
            }));
        }

        [TestFactory]
        internal virtual Stream<DynamicTest> TestReproLineIsNotPrintedForAssumptions()
        {
            return Stream.Of(CallAtPointcut.Pointcut.Values()).Map(((pointcut) =>
            {
                return DynamicTest.DynamicTest(pointcut.Name(), (() =>
                {
                    string testOutput = CollectOutputFrom(Map.Of(pointcut, (() =>
                    {
                        Assumptions.AssumeTrue(false);
                    })));
                    Assertions.AssertThat(testOutput).DoesNotContain(LuceneTestCaseJupiter.PrintReproduceInfoExtension.TEST_REPRO_LEAD).DoesNotContain(LuceneTestCaseJupiter.PrintReproduceInfoExtension.TEST_ENV_LEAD);
                }));
            }));
        }

        private static string CollectOutputFrom(Dictionary<CallAtPointcut.Pointcut, Executable> callables)
        {
            string testOutput;
            try
            {
                using (var baos = new System.IO.MemoryStream())
                using (var pw = new System.IO.Stream(baos, true, StandardCharsets.UTF_8))
                {
                    CallAtPointcut.pointcuts = callables;
                    LuceneTestCaseJupiter.PrintReproduceInfoExtension.debugStream = pw;
                    TestKitBuilder(typeof(CallAtPointcut)).Execute();
                    pw.Flush();
                    testOutput = baos.ToString(StandardCharsets.UTF_8);
                }
            }
            finally
            {
                LuceneTestCaseJupiter.PrintReproduceInfoExtension.debugStream = null;
                CallAtPointcut.pointcuts = null;
            }

            return testOutput;
        }
    }

    [Nested]
    internal class BackCompatBehavior
    {
        [Test]
        public virtual void TestIndexWriterIsRestoredAfterEachTest()
        {
            try
            {
                AlterIndexSearcher.expectedValue = IndexSearcher.GetMaxClauseCount();
                TestKitBuilder(typeof(AlterIndexSearcher)).Execute().AllEvents().AssertThatEvents().DoNotHave(Event(FinishedWithFailure()));
            }
            finally
            {
                IndexSearcher.SetMaxClauseCount(AlterIndexSearcher.expectedValue);
            }
        }

        internal class AlterIndexSearcher : LuceneTestCaseJupiter
        {
            internal static int expectedValue;
            [Test]
            public virtual void T1()
            {
                Assertions.AssertThat(IndexSearcher.GetMaxClauseCount()).IsEqualTo(expectedValue);
                IndexSearcher.SetMaxClauseCount(expectedValue + 1);
            }

            [Test]
            public virtual void T2()
            {
                Assertions.AssertThat(IndexSearcher.GetMaxClauseCount()).IsEqualTo(expectedValue);
                IndexSearcher.SetMaxClauseCount(expectedValue + 1);
            }
        }
    }

    public static EngineTestKit.Builder TestKitBuilder(Type testClass)
    {
        return TestKitBuilder().Selectors(SelectClass(testClass));
    }

    public static EngineTestKit.Builder TestKitBuilder()
    {
        return EngineTestKit.Engine("junit-jupiter");
    }
}
