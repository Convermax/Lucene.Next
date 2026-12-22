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
using Xunit.Sdk;
using System.Globalization;
using System.Reflection;
using Xunit.v3;
using Xunit.Internal;
using System.Diagnostics;
using Xunit;
using Lucene.Net.Tests.TestFramework;
using static Lucene.Tests.Util.LuceneTestCase;

namespace Lucene.Net.Tests.TestFramework;

public class LuceneXunitFramework : XunitTestFramework
{
    private readonly string? configFileName;

    public LuceneXunitFramework():base()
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

    static readonly FactAttribute defaultFactAttribute = new FactAttribute() { Timeout = 60_000 };
    public LuceneXunitMethodProvider(XunitTestAssembly xunitTestAssembly):base(xunitTestAssembly)
    {
    }

    protected override async ValueTask<bool> FindTestsForType(IXunitTestClass testClass, ITestFrameworkDiscoveryOptions discoveryOptions, Func<ITestCase, ValueTask<bool>> discoveryCallback)
    {
        var baseAttr = testClass.Class.GetCustomAttribute<NightlyAttribute>() 
            ?? (FactAttribute)testClass.Class.GetCustomAttribute<MonsterAttribute>() 
            ?? (FactAttribute)testClass.Class.GetCustomAttribute<SkippableFactAttribute>();
        //defaultFactAttribute.Timeout = discoveryOptions.GetValue<int>("longRunningTestSeconds") * 1000;
        ThreadWrapper.SetInterruptTimer(defaultFactAttribute.Timeout);
        foreach (var method in testClass.Methods)
        {
            var testMethod = new XunitTestMethod(testClass, method, []);
            var methodFactAttr = testMethod.FactAttributes.SingleOrDefault();
            var knownFactAttr = methodFactAttr ?? baseAttr ?? defaultFactAttribute;
            try
            {
                bool isTest = methodFactAttr is null ? IsTestMethod(testMethod) : true;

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
#pragma warning disable CA2000  // Ownership of this object is handed off to the callback
                var errorTestCase = new ExecutionErrorTestCase(
                    testMethod,
                    details.TestCaseDisplayName,
                    details.UniqueID,
                    string.Format(CultureInfo.CurrentCulture, "Exception during discovery:{0}{1}", Environment.NewLine, ex.Unwrap())
                );
#pragma warning restore CA2000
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