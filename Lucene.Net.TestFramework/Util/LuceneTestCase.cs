using Lucene.Document;
using Lucene.Tests.Codecs.Asserting;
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
[RunWith(typeof(RandomizedRunner))]
[TestMethodProviders(typeof(LuceneJUnit3MethodProvider), typeof(JUnit4MethodProvider))]
[Listeners(typeof(RunListenerPrintReproduceInfo), typeof(FailureMarker))]
[SeedDecorators(typeof(MixWithSuiteName))]
[ThreadLeakScope(Scope.SUITE)]
[ThreadLeakGroup(Group.MAIN)]
[ThreadLeakAction(Action.WARN, Action.INTERRUPT)]
[ThreadLeakLingering(linger: 20000)]
[ThreadLeakZombies(Consequence.IGNORE_REMAINING_TESTS)]
[TimeoutSuite(millis: 2 * TimeUnits.HOUR)]
[ThreadLeakFilters(defaultFilters: true, filters: new[] { typeof(QuickPatchThreadsFilter) })]
[TestRuleLimitSysouts.Limit(bytes: TestRuleLimitSysouts.DEFAULT_LIMIT, hardLimit: TestRuleLimitSysouts.DEFAULT_HARD_LIMIT)]
public abstract class LuceneTestCase : LuceneTestCaseParent
{
    internal static void EnsureInitialized()
    {
    }

    /// <summary>
    /// Annotation for tests that should only be run during nightly builds.
    /// </summary>
    [TestGroup(enabled: false, sysProperty: SYSPROP_NIGHTLY)]
    [Tag("nightly")]
    [TagState(enabled: false, sysProperty: SYSPROP_NIGHTLY)]
    public class NightlyAttribute : System.Attribute
    {
    }

    /// <summary>
    /// Annotation for tests that should only be run during weekly builds
    /// </summary>
    [TestGroup(enabled: false, sysProperty: SYSPROP_WEEKLY)]
    [Tag("weekly")]
    [TagState(enabled: false, sysProperty: SYSPROP_WEEKLY)]
    public class WeeklyAttribute : System.Attribute
    {
    }

    /// <summary>
    /// Annotation for monster tests that require special setup (e.g. use tons of disk and RAM)
    /// </summary>
    [TestGroup(enabled: false, sysProperty: SYSPROP_MONSTER)]
    [Tag("monster")]
    [TagState(enabled: false, sysProperty: SYSPROP_MONSTER)]
    public class MonsterAttribute : System.Attribute
    {
        public string value { get; private init; }

        public MonsterAttribute(string value)
        {
            this.value = value;
        }
    }

    /// <summary>
    /// Annotation for tests which exhibit a known issue and are temporarily disabled.
    /// </summary>
    [TestGroup(enabled: false, sysProperty: SYSPROP_AWAITSFIX)]
    [Tag("awaitsfix")]
    [TagState(enabled: false, sysProperty: SYSPROP_AWAITSFIX)]
    public class AwaitsFixAttribute : System.Attribute
    {
        public string bugUrl { get; private init; }

        public AwaitsFixAttribute(string bugUrl)
        {
            this.bugUrl = bugUrl;
        }
    }

    /// <summary>
    /// Annotation for test classes that should avoid certain codec types (because they are expensive,
    /// for example).
    /// </summary>
    [AttributeUsage(AttributeTargets.Class)]
    public class SuppressCodecsAttribute : System.Attribute
    {
        public string[] value { get; private init; }

        public SuppressCodecsAttribute(string[] value)
        {
            this.value = value;
        }
    }

    /// <summary>
    /// Annotation for test classes that should avoid mock filesystem types (because they test a bug
    /// that only happens on linux, for example).
    /// 
    /// <p>You can avoid specific names {@link Class#getSimpleName()} or use the special value <code>*
    /// </code> to disable all mock filesystems.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class)]
    public class SuppressFileSystemsAttribute : System.Attribute
    {
        public string[] value { get; private init; }

        public SuppressFileSystemsAttribute(string[] value)
        {
            this.value = value;
        }
    }

    /// <summary>
    /// Annotation for test classes that should avoid specific asserting formats within the {@link
    /// AssertingCodec} while keeping other asserting formats active.
    /// </summary>
    /// <remarks>@seeorg.apache.lucene.tests.codecs.asserting.AssertingCodec.Format</remarks>
    [AttributeUsage(AttributeTargets.Class)]
    public class SuppressAssertingFormatsAttribute : System.Attribute
    {
        public AssertingCodec.Format[] value { get; private init; }

        public SuppressAssertingFormatsAttribute(AssertingCodec.Format[] value)
        {
            this.value = value;
        }
    }

    /// <summary>
    /// Annotation for test classes that should avoid always omit actual fsync calls from reaching the
    /// filesystem.
    /// 
    /// <p>This can be useful, e.g. if they make many lucene commits.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class)]
    public class SuppressFsyncAttribute : System.Attribute
    {
    }

    /// <summary>
    /// Marks any suites which are known not to close all the temporary files. This may prevent temp.
    /// files and folders from being cleaned up after the suite is completed.
    /// </summary>
    /// <remarks>
    /// @seeLuceneTestCase#createTempDir()
    /// @seeLuceneTestCase#createTempFile(String, String)
    /// </remarks>
    [AttributeUsage(AttributeTargets.Class)]
    public class SuppressTempFileChecksAttribute : System.Attribute
    {
        public string bugUrl { get; private init; }

        public SuppressTempFileChecksAttribute(string bugUrl = "None")
        {
            this.bugUrl = bugUrl;
        }
    }

    /// <summary>
    /// Ignore {@link TestRuleLimitSysouts} for any suite which is known to print over the default
    /// limit of bytes to {@link System#out} or {@link System#err}.
    /// </summary>
    /// <remarks>@seeTestRuleLimitSysouts</remarks>
    [AttributeUsage(AttributeTargets.Class)]
    public class SuppressSysoutChecksAttribute : System.Attribute
    {
        public string bugUrl { get; private init; }

        public SuppressSysoutChecksAttribute(string bugUrl)
        {
            this.bugUrl = bugUrl;
        }
    }

    /// <summary>
    /// Suppress the default {@code reproduce with: ant test...} Your own listener can be added as
    /// needed for your build.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class)]
    public class SuppressReproduceLineAttribute : System.Attribute
    {
    }

    // -----------------------------------------------------------------
    // Fields initialized in class or instance rules.
    // -----------------------------------------------------------------
    // -----------------------------------------------------------------
    // Class level (suite) rules.
    // -----------------------------------------------------------------
    /// <summary>
    /// Stores the current class under test.
    /// </summary>
    private static readonly TestRuleStoreClassName classNameRule;
    /// <summary>
    /// Ignore tests after hitting a designated number of initial failures. This is truly a "static"
    /// global singleton since it needs to span the lifetime of all test classes running inside this
    /// JVM (it cannot be part of a class rule).
    /// 
    /// <p>This poses some problems for the test framework's tests because these sometimes trigger
    /// intentional failures which add up to the global count. This field contains a (possibly)
    /// changing reference to {@link TestRuleIgnoreAfterMaxFailures} and we dispatch to its current
    /// value from the {@link #classRules} chain using {@link TestRuleDelegate}.
    /// </summary>
    private static readonly AtomicReference<TestRuleIgnoreAfterMaxFailures> ignoreAfterMaxFailuresDelegate;
    private static readonly TestRule ignoreAfterMaxFailures;
    static LuceneTestCase()
    {
        int maxFailures = SystemPropertyAsInt(SYSPROP_MAXFAILURES, int.MaxValue);
        bool failFast = SystemPropertyAsBoolean(SYSPROP_FAILFAST, false);
        if (failFast)
        {
            if (maxFailures == int.MaxValue)
            {
                maxFailures = 1;
            }
            else
            {
                System.err.Println("Property '" + SYSPROP_MAXFAILURES + "'=" + maxFailures + ", 'failfast' is" + " ignored.");
            }
        }

        ignoreAfterMaxFailuresDelegate = new AtomicReference(new TestRuleIgnoreAfterMaxFailures(maxFailures));
        ignoreAfterMaxFailures = TestRuleDelegate.Of(ignoreAfterMaxFailuresDelegate);
    }

    /*
     * Try to capture streams early so that other classes don't have a chance to steal references to
     * them (as is the case with ju.logging handlers).
     */
    static LuceneTestCase()
    {
        TestRuleLimitSysouts.CheckCaptureStreams();
    }

    /// <summary>
    /// Temporarily substitute the global {@link TestRuleIgnoreAfterMaxFailures}. See {@link
    /// #ignoreAfterMaxFailuresDelegate} for some explanation why this method is needed.
    /// </summary>
    public static TestRuleIgnoreAfterMaxFailures ReplaceMaxFailureRule(TestRuleIgnoreAfterMaxFailures newValue)
    {
        return ignoreAfterMaxFailuresDelegate.GetAndSet(newValue);
    }

    /// <summary>
    /// This controls how suite-level rules are nested. It is important that _all_ rules declared in
    /// {@link LuceneTestCase} are executed in proper order if they depend on each other.
    /// </summary>
    public static readonly TestRule classRules;
    private static TestRuleMarkFailure suiteFailureMarker;
    private static readonly FieldToType fieldToType;
    static LuceneTestCase()
    {
        var setupAndRestoreClassEnv = new SetupAndRestoreStaticEnv((() => RandomizedContext.Current().GetRandom()), (() => RandomizedContext.Current().GetTargetClass()));
        suiteFailureMarker = new TestRuleMarkFailure();
        var tempFilesSupplier = new TemporaryFilesSupplier(suiteFailureMarker, LuceneTestCase.Random(), (() => RandomizedContext.Current().GetTargetClass()));
        classRules = RuleChain.OuterRule(new TestRuleIgnoreTestSuites()).Around(new AnonymousTestRuleAdapter()).Around(ignoreAfterMaxFailures).Around(suiteFailureMarker).Around(new VerifyTestClassNamingConvention("org.apache.lucene", Pattern.Compile("(.+\\.)(Test)([^.]+)"))).Around(new TestRuleAssertionsRequired()).Around(new TestRuleLimitSysouts(suiteFailureMarker)).Around(new CallbacksToRuleAdapter(tempFilesSupplier)).Around(new NoClassHooksShadowingRule()).Around(new AnonymousNoInstanceHooksOverridesRule()).Around(classNameRule = new TestRuleStoreClassName()).Around(new TestRuleRestoreSystemProperties("user.language", "user.timezone")).Around(new CallbacksToRuleAdapter(setupAndRestoreClassEnv)).Around(new CallbacksToRuleAdapter(fieldToType = new FieldToType())).Around(new CallbacksToRuleAdapter(new AnonymousBeforeAfterCallback()));
    }

    private sealed class AnonymousTestFrameworkInfra : TestFrameworkInfra
    {
        public Random ThreadRandom()
        {
            return finalizedSupplier.Get();
        }

        public SetupAndRestoreStaticEnv GetClassEnv()
        {
            return setupAndRestoreClassEnv;
        }

        public TemporaryFilesSupplier GetTempFilesSupplier()
        {
            return tempFilesSupplier;
        }

        public SuiteFailureState GetSuiteFailureState()
        {
            return suiteFailureMarker;
        }

        public Lucene.Document.Field NewField(Random random, string name, object value, FieldType type)
        {
            return fieldToType.NewField(random, name, value, type);
        }

        private readonly var finalizedSupplier;
        public AnonymousTestFrameworkInfra(var finalizedSupplier)
        {
            this.finalizedSupplier = finalizedSupplier;
        }
    }

    private sealed class AnonymousTestRuleAdapter : TestRuleAdapter
    {
        private static TestFrameworkInfra testFrameworkInfra;
        protected void Before()
        {
            int maxCalls = int.Parse(System.GetProperty(SYSPROP_RANDOM_MAXCALLS, "0"));
            Func<Random> supplier = (() => RandomizedContext.Current().GetRandom());
            if (maxCalls > 0)
            {
                var finalizedSupplier = supplier;
                supplier = (() => new MaxCallCountRandom(finalizedSupplier.Get(), maxCalls));
            }

            int maxAcquires = int.Parse(System.GetProperty(SYSPROP_RANDOM_MAXACQUIRES, "0"));
            if (maxAcquires > 0)
            {
                var finalizedSupplier = supplier;
                supplier = (() =>
                {
                    if (randomCalls.IncrementAndGet() > maxAcquires)
                    {
                        throw new Exception("Too many random() calls. Consider using LuceneTestCase.nonAssertingRandom for" + " large loops or data generation.");
                    }

                    return finalizedSupplier.Get();
                });
            }

            var finalizedSupplier = supplier;
            SetTestFrameworkInfra(null, testFrameworkInfra = new AnonymousTestFrameworkInfra(finalizedSupplier));
        }

        protected void AfterAlways(IList<Exception> errors)
        {
            SetTestFrameworkInfra(testFrameworkInfra, null);
        }
    }

    private sealed class AnonymousNoInstanceHooksOverridesRule : NoInstanceHooksOverridesRule
    {
        protected bool Verify(Method key)
        {
            string name = key.GetName();
            return !(name.Equals("setUp") || name.Equals("tearDown"));
        }
    }

    private sealed class AnonymousBeforeAfterCallback : BeforeAfterCallback
    {
        public void Before()
        {
            // Save environment information to reproduce-info listener.
            // This listener can be invoked after all the tests and other callbacks have
            // completed; I don't see any clean way to pass it there.
            RunListenerPrintReproduceInfo.envInfoJunit4 = new TestEnvInfo(setupAndRestoreClassEnv.codec, setupAndRestoreClassEnv.similarity, setupAndRestoreClassEnv.locale, setupAndRestoreClassEnv.timeZone);
        }
    }

    // -----------------------------------------------------------------
    // Test level rules.
    // -----------------------------------------------------------------
    /// <summary>
    /// Enforces {@link #setUp()} and {@link #tearDown()} calls are chained.
    /// </summary>
    private readonly TestRuleSetupTeardownChained parentChainCallRule = new TestRuleSetupTeardownChained();
    /// <summary>
    /// Save test thread and name.
    /// </summary>
    private readonly TestRuleThreadAndTestName threadAndTestNameRule = new TestRuleThreadAndTestName();
    /// <summary>
    /// Taint suite result with individual test failures.
    /// </summary>
    private readonly TestRuleMarkFailure testFailureMarker = new TestRuleMarkFailure(suiteFailureMarker);
    /// <summary>
    /// This controls how individual test rules are nested. It is important that _all_ rules declared
    /// in {@link LuceneTestCase} are executed in proper order if they depend on each other.
    /// </summary>
    public readonly TestRule ruleChain = RuleChain.OuterRule(testFailureMarker).Around(ignoreAfterMaxFailures).Around(threadAndTestNameRule).Around(new CallbacksToRuleAdapter(new TestRuleSetupAndRestoreInstanceEnv())).Around(parentChainCallRule);
    /// <summary>
    /// A counter of calls to {@link #random()} if {@link #SYSPROP_RANDOM_MAXACQUIRES} is defined.
    /// </summary>
    private static AtomicInt64 randomCalls = new AtomicInt64();
    // -----------------------------------------------------------------
    // Suite and test case setup/ cleanup.
    // -----------------------------------------------------------------
    /// <summary>
    /// For subclasses to override. Overrides must call {@code super.setUp()}.
    /// </summary>
    [Before]
    public virtual void SetUp()
    {
        randomCalls.Set(0);
        parentChainCallRule.setupCalled = true;
    }

    /// <summary>
    /// For subclasses to override. Overrides must call {@code super.tearDown()}.
    /// </summary>
    [After]
    public virtual void TearDown()
    {
        parentChainCallRule.teardownCalled = true;
        // Test is supposed to call this itself, but we do this defensively in case it forgot:
        RestoreIndexWriterMaxDocs();
        fieldToType.Reset();
    }

    // -----------------------------------------------------------------
    // Test facilities and facades for subclasses.
    // -----------------------------------------------------------------
    /// <summary>
    /// Return the current class being tested.
    /// </summary>
    public static Type GetTestClass()
    {
        return classNameRule.GetTestClass();
    }

    /// <summary>
    /// Return the name of the currently executing test case.
    /// </summary>
    public virtual string GetTestName()
    {
        return threadAndTestNameRule.testMethodName;
    }

    /// <summary>
    /// Returns true if and only if the calling thread is the primary thread executing the test case.
    /// </summary>
    protected virtual bool IsTestThread()
    {
        AssertNotNull("Test case thread not set?", threadAndTestNameRule.testCaseThread);
        return Thread.CurrentThread() == threadAndTestNameRule.testCaseThread;
    }
}