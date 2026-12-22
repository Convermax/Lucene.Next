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
public sealed class RunListenerPrintReproduceInfo : RunListener
{
    /// <summary>
    /// The currently executing scope.
    /// </summary>
    private LifecycleScope scope;
    /// <summary>
    /// Current test failed.
    /// </summary>
    private bool testFailed;
    /// <summary>
    /// Suite-level code (initialization, rule, hook) failed.
    /// </summary>
    private bool suiteFailed;
    /// <summary>
    /// Either a test or something else has failed.
    /// </summary>
    private bool somethingFailed;
    /// <summary>
    /// true if we should skip the reproduce string (diagnostics are independent)
    /// </summary>
    private bool suppressReproduceLine;
    /// <summary>
    /// Environment settings for the run. Set by {@link LuceneTestCase}.
    /// </summary>
    internal static TestEnvInfo envInfoJunit4;
    public void TestRunStarted(Description description)
    {
        suiteFailed = false;
        testFailed = false;
        scope = LifecycleScope.SUITE;
        envInfoJunit4 = null;
        suppressReproduceLine = RandomizedContext.Current().GetTargetClass().IsAnnotationPresent(typeof(LuceneTestCase.SuppressReproduceLineAttribute));
    }

    public void TestStarted(Description description)
    {
        this.testFailed = false;
        this.scope = LifecycleScope.TEST;
    }

    public override void TestFailure(Failure failure)
    {
        if (scope == LifecycleScope.TEST)
        {
            testFailed = true;
        }
        else
        {
            suiteFailed = true;
        }

        somethingFailed = true;
    }

    public void TestFinished(Description description)
    {
        if (testFailed && !suppressReproduceLine)
        {
            DummySystem.err.Println(envInfoJunit4.GetAdditionalFailureInfo(RandomizedContext.Current().GetRunnerSeedAsString(), ((b) =>
            {
                AppendSelectorArguments(b, Optional<string>.Of(StripTestNameAugmentations(description.GetMethodName())));
            })));
        }

        scope = LifecycleScope.SUITE;
        testFailed = false;
    }

    private void AppendSelectorArguments(StringBuilder b, Optional<string> testMethod)
    {
        // Figure out the test case name and method, if any.
        string testClass = RandomizedContext.Current().GetTargetClass().GetSimpleName();
        b.Append("--tests ");
        b.Append(testClass);
        if (testMethod.IsPresent())
        {
            b.Append(".").Append(testMethod.Get());
        }
    }

    /// <summary>
    /// The {@link Description} object in JUnit does not expose the actual test method, instead it has
    /// the concept of a unique "name" of a test. To run the same method (tests) repeatedly,
    /// randomizedtesting must make those "names" unique: it appends the current iteration and seeds to
    /// the test method's name. We strip this information here.
    /// </summary>
    private string StripTestNameAugmentations(string methodName)
    {
        if (methodName != null)
        {
            methodName = methodName.ReplaceAll("\\s*\\{.+?\\}", "");
        }

        return methodName;
    }

    public void TestRunFinished(Special.Result result)
    {
        if (suiteFailed && !suppressReproduceLine)
        {
            DummySystem.err.Println(envInfoJunit4.GetAdditionalFailureInfo(RandomizedContext.Current().GetRunnerSeedAsString(), ((b) =>
            {
                AppendSelectorArguments(b, Optional<string>.Empty());
            })));
        }

        if (somethingFailed || LuceneTestCase.VERBOSE)
        {
            DummySystem.err.Println(envInfoJunit4.GetDebuggingInformation());
        }
    }
}