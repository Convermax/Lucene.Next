using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.ExceptionServices;
using Xunit;
using Xunit.Internal;
using Xunit.Sdk;
using Xunit.v3;
using static Lucene.Tests.Util.LuceneTestCase;

namespace Lucene.Tests.Util;

public class LuceneXunitFramework : XunitTestFramework
{
    private readonly string? configFileName;

    public LuceneXunitFramework() : base()
    {
        Trace.Listeners.Clear();
        Trace.Listeners.Add(new XunitFailListener());
    }

    public LuceneXunitFramework(string? configFileName) : base(configFileName)
    {
        this.configFileName = configFileName;
        Trace.Listeners.Clear();
        Trace.Listeners.Add(new XunitFailListener());
    }

    protected override ITestFrameworkDiscoverer CreateDiscoverer(Assembly assembly)
    {
        return new LuceneXunitMethodProvider(new XunitTestAssembly(Guard.ArgumentNotNull(assembly), configFileName, assembly.GetName().Version));
    }

    protected override ITestFrameworkExecutor CreateExecutor(Assembly assembly)
    {
        return new LuceneXunitTestFrameworkExecutor(new XunitTestAssembly(Guard.ArgumentNotNull(assembly), configFileName, assembly.GetName().Version));
    }
}

internal sealed class LuceneXunitTestFrameworkExecutor : XunitTestFrameworkExecutor
{
    public LuceneXunitTestFrameworkExecutor(IXunitTestAssembly testAssembly) : base(testAssembly)
    {
    }

    public override async ValueTask RunTestCases(IReadOnlyCollection<IXunitTestCase> testCases, IMessageSink executionMessageSink, ITestFrameworkExecutionOptions executionOptions, CancellationToken cancellationToken)
    {
        await LuceneXunitTestAssemblyRunner.Instance.Run(TestAssembly, testCases, executionMessageSink, executionOptions, cancellationToken);
    }
}

internal sealed class LuceneXunitTestAssemblyRunner : XunitTestAssemblyRunner
{
    public static new LuceneXunitTestAssemblyRunner Instance { get; } = new();

    protected override async ValueTask<RunSummary> RunTestCollections(XunitTestAssemblyRunnerContext ctxt, Exception? exception)
    {
        if (exception is not null)
            return await base.RunTestCollections(ctxt, exception);

        var summary = new RunSummary();
        foreach (var collection in OrderTestCollections(ctxt))
        {
            summary.Aggregate(await RunTestCollection(ctxt, collection.Collection, collection.TestCases));
            if (ctxt.CancellationTokenSource.IsCancellationRequested)
                break;
        }
        return summary;
    }

    protected override ValueTask<RunSummary> RunTestCollection(XunitTestAssemblyRunnerContext ctxt, IXunitTestCollection testCollection, IReadOnlyCollection<IXunitTestCase> testCases)
    {
        return LuceneXunitTestCollectionRunner.Instance.Run(
            testCollection,
            testCases,
            ctxt.ExplicitOption,
            ctxt.MessageBus,
            ctxt.Aggregator.Clone(),
            ctxt.CancellationTokenSource,
            ctxt.ParallelMode,
            ctxt.Scheduler,
            ctxt.AssemblyFixtureMappings);
    }
}

internal sealed class LuceneXunitTestCollectionRunner : XunitTestCollectionRunner
{
    public static new LuceneXunitTestCollectionRunner Instance { get; } = new();

    protected override ValueTask<RunSummary> RunTestClass(XunitTestCollectionRunnerContext ctxt, IXunitTestClass testClass, IReadOnlyCollection<IXunitTestCase> testCases)
    {
        var failureMarker = new TestRuleMarkFailure();
        var messageBus = new LuceneMessageBus(ctxt.MessageBus, failureMarker);
        var classRunner = new LuceneXunitTestClassRunner(failureMarker);
        return classRunner.Run(
            testClass,
            testCases,
            ctxt.ExplicitOption,
            messageBus,
            ctxt.Aggregator.Clone(),
            ctxt.CancellationTokenSource,
            ctxt.ParallelMode,
            ctxt.Scheduler,
            ctxt.CollectionFixtureMappings);
    }
}

internal sealed class LuceneXunitTestClassRunner : XunitTestClassRunner
{
    private readonly TestRuleMarkFailure failureMarker;
    private readonly ConcurrentQueue<(string Thread, Exception Exception)> uncaughtExceptions = new();
    private readonly List<Exception> deadThreads = new();
    private IDisposable? classScope;
    private SetupAndRestoreStaticEnv? classEnv;
    private TemporaryFilesSupplier? tempFiles;
    private LuceneTestCaseJupiter.OrderedBeforeAfterCallbacks? suiteCallbacks;
    private bool classEnvStarted;
    private bool tempFilesInitialized;
    private string? classSkipReason;

    public LuceneXunitTestClassRunner(TestRuleMarkFailure failureMarker)
    {
        this.failureMarker = failureMarker;
    }

    private bool beforeClassCompleted;

    private static List<MethodInfo> GetLifecycleMethods(Type testClass, Type attributeType, bool baseFirst)
    {
        var hierarchy = new List<Type>();
        for (Type? t = testClass; t is not null && t != typeof(object); t = t.BaseType)
        {
            hierarchy.Add(t);
        }
        if (baseFirst)
        {
            hierarchy.Reverse();
        }
        var methods = new List<MethodInfo>();
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly;
        foreach (Type t in hierarchy)
        {
            foreach (MethodInfo m in t.GetMethods(flags))
            {
                if (m.GetParameters().Length == 0 && m.IsDefined(attributeType, inherit: false))
                {
                    methods.Add(m);
                }
            }
        }
        return methods;
    }

    protected override ValueTask<bool> OnTestClassStarting(XunitTestClassRunnerContext ctxt)
    {
        Type testClass = ctxt.TestClass.Class;
        RandomizedContext.Current().BeginSuite(testClass);
        ThreadWrapper.SetDefaultUncaughtExceptionHandler((thread, e) => uncaughtExceptions.Enqueue((thread.Name, e)));
        if (typeof(LuceneTestCaseParent).IsAssignableFrom(testClass))
        {
            classEnv = new SetupAndRestoreStaticEnv(() => RandomizedContext.Current().GetRandom(), () => testClass);
            tempFiles = new TemporaryFilesSupplier(failureMarker, () => RandomizedContext.Current().GetRandom(), () => testClass);
            classScope = LuceneTestCaseParent.EnterClassScope(failureMarker, classEnv, tempFiles);
            try
            {
                classEnvStarted = true;
                classEnv.Before();
                tempFilesInitialized = true;
                tempFiles.Before();
                suiteCallbacks = new LuceneTestCaseJupiter.OrderedBeforeAfterCallbacks(LuceneTestCaseParent.SuiteCallbacks());
                suiteCallbacks.Before();
                foreach (MethodInfo method in GetLifecycleMethods(testClass, typeof(BeforeClass), baseFirst: true))
                {
                    try
                    {
                        method.Invoke(null, null);
                    }
                    catch (TargetInvocationException tie) when (tie.InnerException is not null)
                    {
                        ExceptionDispatchInfo.Throw(tie.InnerException);
                    }
                }
                beforeClassCompleted = true;
            }
            catch (Exception ex) when (ex is SkipException || ex is AssumptionViolatedException)
            {
                classSkipReason = ex.Message;
            }
        }
        return base.OnTestClassStarting(ctxt);
    }

    protected override ValueTask<RunSummary> RunTestMethods(XunitTestClassRunnerContext ctxt, Exception? exception)
    {
        if (classSkipReason is not null)
        {
            return new ValueTask<RunSummary>(XunitRunnerHelper.SkipTestCases(
                ctxt.MessageBus,
                ctxt.CancellationTokenSource,
                ctxt.TestCases,
                classSkipReason,
                sendTestCollectionMessages: false,
                sendTestClassMessages: false,
                sendTestMethodMessages: true,
                sendTestCaseMessages: true,
                sendTestMessages: true));
        }
        return base.RunTestMethods(ctxt, exception);
    }

    protected override async ValueTask<RunSummary> RunTestMethod(XunitTestClassRunnerContext ctxt, IXunitTestMethod testMethod, IReadOnlyCollection<IXunitTestCase> testCases)
    {
        RandomizedContext.Current().BeginTest(testMethod.MethodName);
        LuceneTestCaseJupiter.OrderedBeforeAfterCallbacks? testCallbacks = null;
        if (typeof(LuceneTestCaseParent).IsAssignableFrom(ctxt.TestClass.Class))
        {
            testCallbacks = new LuceneTestCaseJupiter.OrderedBeforeAfterCallbacks(LuceneTestCaseParent.TestCallbacks());
            testCallbacks.Before();
        }
        try
        {
            RunSummary summary = await base.RunTestMethod(ctxt, testMethod, testCases);
            NoteDeadThreads(summary, "during " + testMethod.MethodName);
            return summary;
        }
        finally
        {
            if (testCallbacks is not null)
                ctxt.Aggregator.Run(() => testCallbacks.After());
            ctxt.Aggregator.Run(() => RandomizedContext.Current().TriggerClose(LifecycleScope.Test));
        }
    }

    /// <summary>
    /// A thread that dies fails the test, unless the test has failed already. It is reported when the class has finished:
    /// what the aggregator holds before that fails every test still to come.
    /// </summary>
    private void NoteDeadThreads(RunSummary summary, string when)
    {
        while (uncaughtExceptions.TryDequeue(out var uncaught))
        {
            if (summary.Failed == 0)
                deadThreads.Add(new Exception($"Captured an uncaught exception in thread {uncaught.Thread} {when}", uncaught.Exception));
        }
    }

    protected override async ValueTask<bool> OnTestClassFinished(XunitTestClassRunnerContext ctxt, RunSummary summary)
    {
        NoteDeadThreads(summary, "after the tests");
        ThreadWrapper.SetDefaultUncaughtExceptionHandler(null);
        foreach (Exception e in deadThreads)
            ctxt.Aggregator.Add(e);
        if (summary.Failed > 0)
            failureMarker.MarkFailed();

        if (beforeClassCompleted && classSkipReason is null && typeof(LuceneTestCaseParent).IsAssignableFrom(ctxt.TestClass.Class))
        {
            foreach (MethodInfo method in GetLifecycleMethods(ctxt.TestClass.Class, typeof(AfterClass), baseFirst: false))
            {
                ctxt.Aggregator.Run(() =>
                {
                    try
                    {
                        method.Invoke(null, null);
                    }
                    catch (TargetInvocationException tie) when (tie.InnerException is not null)
                    {
                        ExceptionDispatchInfo.Throw(tie.InnerException);
                    }
                });
            }
        }

        if (suiteCallbacks is not null)
        {
            var callbacks = suiteCallbacks;
            suiteCallbacks = null;
            ctxt.Aggregator.Run(() => callbacks.After());
        }
        ctxt.Aggregator.Run(() => RandomizedContext.Current().TriggerClose(LifecycleScope.Suite));
        if (tempFilesInitialized && tempFiles is not null)
            ctxt.Aggregator.Run(() => tempFiles.After());
        if (classEnvStarted && classEnv is not null)
            ctxt.Aggregator.Run(() => classEnv.After());
        classScope?.Dispose();
        classScope = null;
        RandomizedContext.Current().EndSuite();

        return await base.OnTestClassFinished(ctxt, summary);
    }
}

internal sealed class LuceneMessageBus : IMessageBus
{
    private readonly IMessageBus inner;
    private readonly TestRuleMarkFailure failureMarker;

    public LuceneMessageBus(IMessageBus inner, TestRuleMarkFailure failureMarker)
    {
        this.inner = inner;
        this.failureMarker = failureMarker;
    }

    public bool QueueMessage(IMessageSinkMessage message)
    {
        if (message is TestFailed failed)
        {
            failureMarker.MarkFailed();
            string repro = $"Reproduce with: TESTS_SEED={RandomizedContext.Current().GetRunnerSeedAsString()}";
            string[] msgs = failed.Messages;
            if (msgs is { Length: > 0 })
            {
                var updated = (string[])msgs.Clone();
                updated[0] = $"{updated[0]}{Environment.NewLine}{repro}";
                failed.Messages = updated;
            }
            else
            {
                failed.Messages = [repro];
            }
            Console.Error.WriteLine(repro);
        }
        return inner.QueueMessage(message);
    }

    public void Dispose() { }
}

internal class XunitFailListener : TraceListener
{
    public override void Fail(string? message)
    {
        Assert.Fail(message);
    }

    public override void Fail(string? message, string? detailMessage)
    {
        Assert.Fail(message);
    }

    public override void Write(string? message)
    {
    }

    public override void WriteLine(string? message)
    {
    }
}

internal class CustomTraceListener
{
    public CustomTraceListener()
    {
    }
}

internal class LuceneXunitMethodProvider : XunitTestFrameworkDiscoverer
{
    // tests.timeout is a setting of Java's runner as well
    internal static readonly int TestTimeoutMs = int.Parse(JavaSystem.GetProperty("tests.timeout")
        ?? (JavaSystem.SystemPropertyAsBoolean(LuceneTestCaseParent.SyspropNightly, false) ? "300000" : "60000"));
    static readonly FactAttribute defaultFactAttribute = new FactAttribute() { Timeout = TestTimeoutMs };
    public LuceneXunitMethodProvider(XunitTestAssembly xunitTestAssembly) : base(xunitTestAssembly)
    {
    }

    /// <summary>
    /// The classes that the command line names. Without this, xunit looks for the tests in all 750 classes and then drops what was not asked for,
    /// which takes longer than most classes run
    /// </summary>
    protected override Type[] GetExportedTypes()
    {
        string[] arguments = Environment.GetCommandLineArgs();
        string[] named =
        [
            .. arguments.Zip(arguments.Skip(1)).Where(pair => pair.First == "-class").Select(pair => pair.Second),
            .. arguments.Zip(arguments.Skip(1)).Where(pair => pair.First == "-method").Select(pair => pair.Second[..Math.Max(0, pair.Second.LastIndexOf('.'))]),
        ];
        Type?[] types = [.. named.Distinct().Select(name => TestAssembly.Assembly.GetType(name))];
        return types.Length > 0 && !types.Contains(null) ? types! : base.GetExportedTypes(); // a pattern names no class
    }

    protected override async ValueTask<bool> FindTestsForType(IXunitTestClass testClass, ITestFrameworkDiscoveryOptions discoveryOptions, Func<ITestCase, ValueTask<bool>> discoveryCallback)
    {
        var baseAttr = (FactAttribute?)testClass.Class.GetCustomAttribute<MonsterAttribute>()
            ?? (FactAttribute?)testClass.Class.GetCustomAttribute<WeeklyAttribute>()
            ?? (FactAttribute?)testClass.Class.GetCustomAttribute<SkippableFactAttribute>()
            ?? (FactAttribute?)testClass.Class.GetCustomAttribute<AwaitsFixAttribute>()
            ?? (FactAttribute?)testClass.Class.GetCustomAttribute<NightlyAttribute>();
        foreach (var method in testClass.Methods)
        {
            var testMethod = new XunitTestMethod(testClass, method, []);
            var methodFactAttr = testMethod.FactAttributes.SingleOrDefault();
            var knownFactAttr = baseAttr?.Skip is not null ? baseAttr : methodFactAttr ?? baseAttr ?? defaultFactAttribute;
            try
            {
                bool isTest = methodFactAttr is null
                    ? typeof(LuceneTestCaseParent).IsAssignableFrom(testClass.Class) && IsTestMethod(testMethod)
                    : true;

                if (!isTest)
                    continue;
                var factAttributeType = knownFactAttr.GetType();

                if (!DiscovererTypeCache.TryGetValue(factAttributeType, out var discovererType))
                {
                    var testCaseDiscovererAttribute = factAttributeType.GetCustomAttribute<XunitTestCaseDiscovererAttribute>();
                    if (testCaseDiscovererAttribute is not null)
                        discovererType = testCaseDiscovererAttribute.Type;

                    DiscovererTypeCache[factAttributeType] = discovererType;
                }

                if (discovererType is null)
                    continue;

                var discoverer = GetDiscoverer(discovererType);
                if (discoverer is null)
                    continue;

                foreach (ITestCase testCase in await discoverer.Discover(discoveryOptions, testMethod, knownFactAttr))
                    if (!await discoveryCallback(testCase))
                        return false;
            }
            catch (Exception ex)
            {
                var details = TestIntrospectionHelper.GetTestCaseDetails(discoveryOptions, testMethod, knownFactAttr);
                var errorTestCase = new ExecutionErrorTestCase(
                    testMethod,
                    details.TestCaseDisplayName,
                    details.UniqueID,
                    details.SourceFilePath,
                    details.SourceLineNumber,
                    string.Format(CultureInfo.CurrentCulture, "Exception during discovery:{0}{1}", Environment.NewLine, ex.Unwrap())
                );
                await discoveryCallback(errorTestCase);
            }
        }

        return true;
    }

    private static bool IsTestMethod(XunitTestMethod testMethod)
    {
        return (testMethod.Method.Name.StartsWith("Test", StringComparison.Ordinal) || testMethod.Method.Name.StartsWith("DoTest", StringComparison.Ordinal)) && !testMethod.Method.IsStatic && testMethod.Method.IsPublic && testMethod.Method.GetParameters().Count() == 0;
    }
}
