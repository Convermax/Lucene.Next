using Lucene.Document;
using Lucene.Util;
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
[Randomized]
[DetectThreadLeaks(scope: DetectThreadLeaks.Scope.SUITE)]
[DetectThreadLeaks.LingerTime(millis: 20000)]
[DetectThreadLeaks.ExcludeThreads(typeof(SystemThreadFilter), typeof(IsSystemThread))]
//[Timeout(value: 2, unit: TimeUnit.HOURS)]
[Execution(value: ExecutionMode.SAME_THREAD, reason: "single-threaded for backward compatibility.")]
[ExtendWith(typeof(EnsureSequentialExecution))]
[TestMethodOrder(typeof(CustomMethodOrderer))]
public abstract class LuceneTestCaseJupiter : LuceneTestCaseParent
{
    protected LuceneTestCaseJupiter(ITestOutputHelper? helper = default) : base(helper)
    {
    }

    internal sealed class PerThreadRandom : BeforeAfterCallback
    {
        private readonly ConcurrentDictionary<ThreadWrapper, Random> perThreadRandoms = new ConcurrentDictionary<ThreadWrapper, Random>();
        private readonly Func<Random> supplier;
        internal PerThreadRandom(Func<Random> randomSupplier)
        {
            this.supplier = randomSupplier;
        }

        public void After()
        {
            IOUtils.Dispose(perThreadRandoms.Values().Stream().Filter(((v) => v is IDisposable)).Map(((v) => (IDisposable)(v))).ToList());
        }

        internal Random Get()
        {
            return perThreadRandoms.ComputeIfAbsent(Thread.CurrentThread, ((_) => supplier.Get()));
        }
    }

    internal sealed class OrderedBeforeAfterCallbacks : BeforeAfterCallback
    {
        internal readonly IList<BeforeAfterCallback> callbacks;
        internal readonly ArrayDeque<BeforeAfterCallback> executed = new ArrayDeque<BeforeAfterCallback>();
        internal OrderedBeforeAfterCallbacks(IList<BeforeAfterCallback> callbacks)
        {
            this.callbacks = callbacks;
        }

        public void Before()
        {
            if (Asserts.Enabled && !(executed.IsEmpty()))
                throw new InvalidOperationException("executed.IsEmpty()");
            foreach (var c in callbacks)
            {
                c.Before();
                executed.AddLast(c);
            }
        }

        public void After()
        {
            Exception t = null;
            while (!executed.IsEmpty())
            {
                var c = executed.RemoveLast();
                try
                {
                    c.After();
                }
                catch (Exception ex)
                {
                    if (t == null)
                    {
                        t = ex;
                    }
                    else
                    {
                        t.AddSuppressed(ex);
                    }
                }
            }

            if (t != null)
            {
                if (t is Exception ex)
                {
                    throw ex;
                }
                else if (t is Exception err)
                {
                    throw err;
                }
                else
                /* only theoretically possible? */
                {
                    throw new Exception("Failed", t);
                }
            }
        }
    }

    /// <summary>
    /// /// Tracks whether any test in the current suite had a failure.
    ///  /// Registered before [ClassLevelCallbackChain] so its state is available during suite teardown.
    ///  /// We plug into multiple jupiter extensions, hoping they will be sufficient to detect failure
    /// </summary>
     // state.
    internal sealed class SuiteFailureTracker : AfterAllCallback, BeforeAllCallback, TestWatcher, SuiteFailureState, InvocationInterceptor
    {
        private static readonly ExtensionContext.Namespace NAMESPACE = ExtensionContext.Namespace.Create(typeof(SuiteFailureTracker));
        private volatile bool hadFailures;
        public void BeforeAll(ExtensionContext context)
        {
            hadFailures = false;
            // Register a Closeable invoked after all the other callbacks have been called:
            // @BeforeAll/@AfterAll lifecycle methods and peer extension afterAll callbacks
            // (e.g. DetectThreadLeaks).
            context.GetStore(NAMESPACE).Put("failureCheck", new ActionDisposable(() => CheckContextException(context)));
        }

        public void AfterAll(ExtensionContext context)
        {
            CheckContextException(context);
        }

        private void CheckContextException(ExtensionContext context)
        {
            if (context.GetExecutionException().IsPresent())
            {
                if (!IsFailedAssumption(context.GetExecutionException().Get()))
                {
                    hadFailures = true;
                }
            }
        }

        public static bool IsFailedAssumption(Exception t)
        {
            return t is TestAbortedException || t.GetType().GetName().Equals("org.junit.AssumptionViolatedException");
        }

        public void TestFailed(ExtensionContext context, Exception cause)
        {
            hadFailures = true;
        }

        public void TestAborted(ExtensionContext context, Exception cause)
        {
        }

        public void TestDisabled(ExtensionContext context, Optional<string> reason)
        {
        }

        // required to detect failures in dynamic tests.
        public void InterceptDynamicTest(Invocation<DummyVoid> invocation, DynamicTestInvocationContext invocationContext, ExtensionContext extensionContext)
        {
            try
            {
                invocation.Proceed();
            }
            catch (Exception t)
            {
                if (!IsFailedAssumption(t))
                {
                    hadFailures = true;
                }

                throw;
            }
        }

        public bool WasSuccessful()
        {
            return !hadFailures;
        }
    }

    /// <summary>
    /// /// This extension sets up junit-jupiter implementations of the
    ///  /// test framework-dependent infrastructure in [LuceneTestCaseParent].
    ///  ///
    ///  /// It tries to simulate before-after rules as they are implemented in junit4
    ///  /// (call order, unwinding in case of failures, etc.).
    /// </summary>
    internal class ClassLevelCallbackChain : BeforeAllCallback, AfterAllCallback, AfterEachCallback
    {
        private readonly SuiteFailureTracker suiteFailureTracker;
        private readonly PrintReproduceInfoExtension printReproduceInfo;
        private TestFrameworkInfra jupiterFrameworkInfra;
        private OrderedBeforeAfterCallbacks beforeAfters;
        private FieldToType fieldToType;
        internal ClassLevelCallbackChain(SuiteFailureTracker suiteFailureTracker, PrintReproduceInfoExtension printReproduceInfoExtension)
        {
            this.suiteFailureTracker = suiteFailureTracker;
            this.printReproduceInfo = printReproduceInfoExtension;
        }

        public virtual void BeforeAll(ExtensionContext context)
        {
            // touch LuceneTestCase to trigger static initializers.
            LuceneTestCase.EnsureInitialized();
            var activeTestClass = context.GetRequiredTestClass();
            // these hooks need to run in the right order of before-after calls,
            // with the expected nesting.
            var classEnvRule = new SetupAndRestoreStaticEnv(() => LuceneTestCaseJupiter.Random(), (() => activeTestClass));
            var tempFileSupplier = new TemporaryFilesSupplier(suiteFailureTracker, () => LuceneTestCaseJupiter.Random(), (() => activeTestClass));
            var perThreadRandom = new PerThreadRandom(GetRandomSupplier(context.GetExecutableInvoker()));
            fieldToType = new FieldToType();
            this.jupiterFrameworkInfra = new AnonymousTestFrameworkInfra(this, perThreadRandom, classEnvRule, tempFileSupplier);
            var installFrameworkInfraSupport = new AnonymousBeforeAfterCallback(this);
            var installEnvInfo = new AnonymousBeforeAfterCallback1(this, classEnvRule);
            // This is the chain of before-after callbacks that must be called in the right order for
            // compatibility
            // with junit4 implementation.
            IList<BeforeAfterCallback> callbacks = new List<BeforeAfterCallback> { perThreadRandom, installFrameworkInfraSupport, classEnvRule, fieldToType, installEnvInfo, tempFileSupplier };
            callbacks.AddAll(LuceneTestCaseParent.SuiteCallbacks());
            this.beforeAfters = new OrderedBeforeAfterCallbacks(callbacks);
            beforeAfters.Before();
        }

        private sealed class AnonymousTestFrameworkInfra : TestFrameworkInfra
        {
            public Random ThreadRandom()
            {
                return perThreadRandom.Get();
            }

            public SetupAndRestoreStaticEnv GetClassEnv()
            {
                return classEnvRule;
            }

            public TemporaryFilesSupplier GetTempFilesSupplier()
            {
                return tempFileSupplier;
            }

            public SuiteFailureState GetSuiteFailureState()
            {
                return this.pclass.suiteFailureTracker;
            }

            public Lucene.Document.Field NewField(Random random, string name, object value, FieldType type)
            {
                return this.pclass.fieldToType.NewField(random, name, value, type);
            }

            private readonly ClassLevelCallbackChain pclass;
            private readonly PerThreadRandom perThreadRandom;
            private readonly // these hooks need to run in the right order of before-after calls,
            // with the expected nesting.
            SetupAndRestoreStaticEnv classEnvRule;
            private readonly TemporaryFilesSupplier tempFileSupplier;
            public AnonymousTestFrameworkInfra(ClassLevelCallbackChain pclass, PerThreadRandom perThreadRandom, // these hooks need to run in the right order of before-after calls,
            // with the expected nesting.
            SetupAndRestoreStaticEnv classEnvRule, TemporaryFilesSupplier tempFileSupplier)
            {
                this.pclass = pclass;
                this.perThreadRandom = perThreadRandom;
                this.classEnvRule = classEnvRule;
                this.tempFileSupplier = tempFileSupplier;
            }
        }

        private sealed class AnonymousBeforeAfterCallback : BeforeAfterCallback
        {
            public void Before()
            {
                LuceneTestCaseParent.SetTestFrameworkInfra(null, this.pclass.jupiterFrameworkInfra);
            }

            public void After()
            {
                LuceneTestCaseParent.SetTestFrameworkInfra(this.pclass.jupiterFrameworkInfra, null);
            }

            private readonly ClassLevelCallbackChain pclass;
            public AnonymousBeforeAfterCallback(ClassLevelCallbackChain pclass)
            {
                this.pclass = pclass;
            }
        }

        private sealed class AnonymousBeforeAfterCallback1 : BeforeAfterCallback
        {
            public void Before()
            {
                this.pclass.printReproduceInfo.testEnvInfo = new TestEnvInfo(classEnvRule.codec, classEnvRule.similarity, classEnvRule.locale, classEnvRule.timeZone);
            }

            private readonly ClassLevelCallbackChain pclass;
            private readonly // these hooks need to run in the right order of before-after calls,
            // with the expected nesting.
            SetupAndRestoreStaticEnv classEnvRule;
            public AnonymousBeforeAfterCallback1(ClassLevelCallbackChain pclass, // these hooks need to run in the right order of before-after calls,
            // with the expected nesting.
            SetupAndRestoreStaticEnv classEnvRule)
            {
                this.pclass = pclass;
                this.classEnvRule = classEnvRule;
            }
        }

        public virtual void AfterEach(ExtensionContext context)
        {
            fieldToType.After();
        }

        public virtual void AfterAll(ExtensionContext context)
        {
            beforeAfters.After();
        }

        // This trick is needed to get the Supplier<Random> injected by a parameter resolved
        // of the randomized testing framework.
        private Func<Random> GetRandomSupplier(ExecutableInvoker executableInvoker)
        {
            var hack = new Anonymousobject();
            Func<Random> rnd = (Func<Random>)(Objects.RequireNonNull(executableInvoker.Invoke(hack.GetType().GetMethod("CaptureParameter", new[] { typeof(Func<Random>) }), hack)));
            return rnd;
        }

        private sealed class Anonymousobject : object
        {
            public Func<Random> CaptureParameter(Func<Random> rnd)
            {
                return rnd;
            }
        }
    }

    internal class PrintReproduceInfoExtension : BeforeAllCallback, TestWatcher, InvocationInterceptor
    {
        public static readonly string TEST_REPRO_LEAD = TestEnvInfo.TEST_REPRO_LEAD;
        public static readonly string TEST_ENV_LEAD = TestEnvInfo.TEST_ENV_LEAD;
        // Used for tests only to replace syserrs.
        public static System.IO.Stream debugStream;
        internal TestEnvInfo testEnvInfo;
        private string rootSeed;
        private bool somethingFailed;
        public virtual void BeforeAll(ExtensionContext context)
        {
            this.rootSeed = GetRandomSupplier(context.GetExecutableInvoker()).GetRootSeed().ToString();
            // Register a Closeable invoked after all the other callbacks have been called:
            // @BeforeAll/@AfterAll lifecycle methods and peer extension afterAll callbacks
            // (e.g. DetectThreadLeaks).
            context.GetStore(ExtensionContext.Namespace.Create(typeof(PrintReproduceInfoExtension))).Put("failureCheck", new ActionDisposable(() =>
            {
                if (context.GetExecutionException().IsPresent())
                {
                    if (!SuiteFailureTracker.IsFailedAssumption(context.GetExecutionException().Get()))
                    {
                        PrintReproduceInfo(context);
                        somethingFailed = true;
                    }
                }

                if (somethingFailed && testEnvInfo != null)
                {
                    Println(testEnvInfo.GetDebuggingInformation());
                }
            }));
        }

        public virtual void TestFailed(ExtensionContext context, Exception cause)
        {
            somethingFailed = true;
            PrintReproduceInfo(context);
        }

        // Required to detect failures in dynamic tests.
        public virtual void InterceptDynamicTest(Invocation<DummyVoid> invocation, DynamicTestInvocationContext invocationContext, ExtensionContext extensionContext)
        {
            try
            {
                invocation.Proceed();
            }
            catch (Exception t)
            {
                if (!SuiteFailureTracker.IsFailedAssumption(t))
                {
                    somethingFailed = true;
                    PrintReproduceInfo(extensionContext);
                }

                throw;
            }
        }

        private void PrintReproduceInfo(ExtensionContext context)
        {
            if (testEnvInfo == null || rootSeed == null)
            {
                Println("NOTE: test failed but no environment information is present to construct the reproduce-line.");
            }
            else
            {
                Println(testEnvInfo.GetAdditionalFailureInfo(rootSeed, ((b) =>
                {
                    if (context.GetTestClass().IsPresent())
                    {
                        b.Append("--tests ");
                        b.Append(context.GetRequiredTestClass().GetName());
                        if (context.GetTestMethod().IsPresent())
                        {
                            b.Append(".").Append(context.GetRequiredTestMethod().Name);
                        }
                    }
                })));
            }
        }

        private void Println(string msg)
        {
            if (debugStream != null)
            {
                debugStream.Println(msg);
            }
            else
            {
                DummySystem.err.Println(msg);
            }
        }

        // This trick is needed to get the Supplier<Random> injected by a parameter resolved
        // of the randomized testing framework.
        private RandomizedContext GetRandomSupplier(ExecutableInvoker executableInvoker)
        {
            var hack = new Anonymousobject1();
            return (RandomizedContext)(Objects.RequireNonNull(executableInvoker.Invoke(hack.GetType().GetMethod("captureParameter", typeof(RandomizedContext)), hack)));
        }

        private sealed class Anonymousobject1 : object
        {
            public RandomizedContext CaptureParameter(RandomizedContext ctx)
            {
                return ctx;
            }
        }
    }

    internal class TestLevelCallbackChain : BeforeEachCallback, AfterEachCallback
    {
        private OrderedBeforeAfterCallbacks callbacks;
        public virtual void BeforeEach(ExtensionContext context)
        {
            IList<BeforeAfterCallback> testCallbacks = new List<BeforeAfterCallback> { new TestRuleSetupAndRestoreInstanceEnv() };
            testCallbacks.AddAll(LuceneTestCaseParent.TestCallbacks());
            this.callbacks = new OrderedBeforeAfterCallbacks(testCallbacks);
            callbacks.Before();
        }

        public virtual void AfterEach(ExtensionContext context)
        {
            callbacks.After();
        }
    }

    internal static readonly SuiteFailureTracker suiteFailureTracker = new SuiteFailureTracker();
    internal static readonly PrintReproduceInfoExtension printReproduceInfoExtension = new PrintReproduceInfoExtension();
    internal static readonly ClassLevelCallbackChain classLevelCallbackChain = new ClassLevelCallbackChain(Objects.RequireNonNull(suiteFailureTracker), Objects.RequireNonNull(printReproduceInfoExtension));
    internal static readonly TestLevelCallbackChain testLevelCallbackChain = new TestLevelCallbackChain();
    //
    // Deprecated or removed methods (LuceneTestCase) and other backward-compatibility
    // infrastructure.
    //
    /// <summary>
    /// /// [BeforeEach] isn't inherited in junit5, so call this method explicitly, even if overridden.
    /// </summary>
    [BeforeEach]
    internal virtual void CallSetUp()
    {
        SetUp();
    }

    /// <summary>
    /// /// a [BeforeEach] callback. In subclasses, if you override, you must call `super.setUp` too.
    /// </summary>
    public override void SetUp()
    {
        base.SetUp();
    }

    /// <summary>
    /// /// [AfterEach] isn't inherited in junit5, so call this method explicitly, even if overridden.
    /// </summary>
    [AfterEach]
    public virtual void CallTearDown()
    {
        TearDown();
    }

    /// <summary>
    /// /// a [AfterEach] callback. In subclasses, if you override, you must call `super.setUp` too.
    /// </summary>
    public override void TearDown()
    {
    }

    /// <summary>
    /// Use explicit, injected {@link Random} or {@code Supplier<Random>} parameters on junit jupiter
    /// test methods (or callbacks).
    /// </summary>
    [Obsolete("Obsolete")]
    public static Random Random()
    {
        return LuceneTestCaseParent.Random();
    }

    [Test]
    internal virtual void VerifyTestAssertionStatus()
    {
        TestRuleAssertionsRequired.CheckAssertionStatus();
    }

    /// <summary>
    /// Enforce test class naming convention.
    /// </summary>
    [Test]
    internal virtual void EnforceClassNamingConvention(TestInfo testInfo)
    {
        new VerifyTestClassNamingConvention("org.apache.lucene", new Regex("(.+\\.)(Test)([^.]+)", RegexOptions.Compiled)).Check(testInfo.GetTestClass().OrElseThrow());
    }

    /// <summary>
    /// Unfortunately there is no easy way to implement custom test providers in jupiter so we just
    /// enforce annotations on {@code test*} methods (so that they're not silently ignored).
    /// 
    /// <p>A dynamic test factory would <em>almost</em> work but dynamic tests skip all the
    /// before-after hooks so they're not a direct substitute.
    /// </summary>
    [Test]
    internal virtual void AllTestMethodsAreAnnotated(TestInfo testInfo)
    {
        var testMethodsWithoutAnnotations = ReflectionSupport.FindMethods(testInfo.GetTestClass().OrElseThrow(), ((m) =>
        {
            return m.Name.StartsWith("Test", StringComparison.Ordinal) && !ModifierSupport.IsStatic(m) && !AnnotationSupport.IsAnnotated(m, typeof(Test));
        }), HierarchyTraversalMode.BOTTOM_UP);
        if (testMethodsWithoutAnnotations.Count > 0)
        {
            throw new InvalidOperationException("test* methods must be annotated with @Test in junit5/jupiter, the following are not: " + string.Concat(testMethodsWithoutAnnotations.Select(m => "\n  - " + m.DeclaringType?.FullName + "#" + m.Name)));
        }
    }
}