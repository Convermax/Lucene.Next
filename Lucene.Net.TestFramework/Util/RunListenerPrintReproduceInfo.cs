using static Org.Apache.Lucene.Tests.Util.LuceneTestCase;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Tests.Util;
public sealed class RunListenerPrintReproduceInfo : RunListener
{
    /// <summary>
    /// A list of all test suite classes executed so far in this JVM (ehm, under this class's
    /// classloader).
    /// </summary>
    private static IList<string> testClassesRun = new List();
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
    /// A marker to print full env. diagnostics after the suite.
    /// </summary>
    private bool printDiagnosticsAfterClass;
    /// <summary>
    /// true if we should skip the reproduce string (diagnostics are independent)
    /// </summary>
    private bool suppressReproduceLine;
    public void TestRunStarted(Description description)
    {
        suiteFailed = false;
        testFailed = false;
        scope = LifecycleScope.SUITE;
        Type targetClass = RandomizedContext.Current().GetTargetClass();
        suppressReproduceLine = targetClass.IsAnnotationPresent(typeof(LuceneTestCase.SuppressReproduceLine));
        testClassesRun.Add(targetClass.GetSimpleName());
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

        printDiagnosticsAfterClass = true;
    }

    public void TestFinished(Description description)
    {
        if (testFailed)
        {
            ReportAdditionalFailureInfo(StripTestNameAugmentations(description.GetMethodName()));
        }

        scope = LifecycleScope.SUITE;
        testFailed = false;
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

    public void TestRunFinished(Result result)
    {
        if (printDiagnosticsAfterClass || LuceneTestCase.VERBOSE)
        {
            RunListenerPrintReproduceInfo.PrintDebuggingInformation();
        }

        if (suiteFailed)
        {
            ReportAdditionalFailureInfo(null);
        }
    }

    /// <summary>
    /// print some useful debugging information about the environment
    /// </summary>
    private static void PrintDebuggingInformation()
    {
        if (classEnvRule != null && classEnvRule.IsInitialized())
        {
            System.err.Println(("NOTE: test params are: codec=" + classEnvRule.codec) + (", sim=" + classEnvRule.similarity) + (", locale=" + classEnvRule.locale.ToLanguageTag()) + (", timezone=" + (classEnvRule.timeZone == null ? "(null)" : classEnvRule.timeZone.GetID())));
        }

        System.err.Println("NOTE: " + (System.GetProperty("os.name") + " ") + (System.GetProperty("os.version") + " ") + (System.GetProperty("os.arch") + "/" + System.GetProperty("java.vendor")) + (" " + System.GetProperty("java.version")) + (" " + (Constants.JRE_IS_64BIT ? "(64-bit)" : "(32-bit)") + "/" + "cpus=" + Runtime.GetRuntime().AvailableProcessors() + ",") + ("threads=" + Thread.ActiveCount() + ",") + ("free=" + Runtime.GetRuntime().FreeMemory() + ",") + ("total=" + Runtime.GetRuntime().TotalMemory()));
        System.err.Println("NOTE: All tests run in this JVM: " + DummyArrays.ToString(testClassesRun.ToArray()));
    }

    private void ReportAdditionalFailureInfo(string testName)
    {
        if (suppressReproduceLine)
        {
            return;
        }

        if (TEST_LINE_DOCS_FILE.EndsWith(JENKINS_LARGE_LINE_DOCS_FILE))
        {
            System.err.Println("NOTE: large line-docs file was used in this run. You have to download " + "it manually ('gradlew getEnWikiRandomLines') and use -P" + TEST_LINE_DOCS_FILE + "=... property to point to it.");
        }

        StringBuilder b = new StringBuilder();
        b.Append("NOTE: reproduce with: gradlew test ");
        // Figure out the test case name and method, if any.
        string testClass = RandomizedContext.Current().GetTargetClass().GetSimpleName();
        b.Append("--tests ");
        b.Append(testClass);
        if (testName != null)
        {
            b.Append(".").Append(testName);
        }

        // Pass the master seed.
        AddVmOpt(b, "tests.seed", RandomizedContext.Current().GetRunnerSeedAsString());
        // Test groups and multipliers.
        if (RANDOM_MULTIPLIER != LuceneTestCase.DefaultRandomMultiplier())
            AddVmOpt(b, "tests.multiplier", RANDOM_MULTIPLIER);
        if (TEST_NIGHTLY)
            AddVmOpt(b, SYSPROP_NIGHTLY, TEST_NIGHTLY);
        if (TEST_WEEKLY)
            AddVmOpt(b, SYSPROP_WEEKLY, TEST_WEEKLY);
        if (TEST_MONSTER)
            AddVmOpt(b, SYSPROP_MONSTER, TEST_MONSTER);
        if (TEST_AWAITSFIX)
            AddVmOpt(b, SYSPROP_AWAITSFIX, TEST_AWAITSFIX);
        // Codec, postings, directories.
        if (!TEST_CODEC.Equals("random"))
            AddVmOpt(b, "tests.codec", TEST_CODEC);
        if (!TEST_POSTINGSFORMAT.Equals("random"))
            AddVmOpt(b, "tests.postingsformat", TEST_POSTINGSFORMAT);
        if (!TEST_DOCVALUESFORMAT.Equals("random"))
            AddVmOpt(b, "tests.docvaluesformat", TEST_DOCVALUESFORMAT);
        if (!TEST_DIRECTORY.Equals("random"))
            AddVmOpt(b, "tests.directory", TEST_DIRECTORY);
        // Environment.
        if (!TEST_LINE_DOCS_FILE.Equals(DEFAULT_LINE_DOCS_FILE))
            AddVmOpt(b, "tests.linedocsfile", TEST_LINE_DOCS_FILE);
        if (classEnvRule != null && classEnvRule.IsInitialized())
        {
            AddVmOpt(b, "tests.locale", classEnvRule.locale.ToLanguageTag());
            if (classEnvRule.timeZone != null)
            {
                AddVmOpt(b, "tests.timezone", classEnvRule.timeZone.GetID());
            }
        }

        if (LuceneTestCase.assertsAreEnabled)
        {
            AddVmOpt(b, "tests.asserts", "true");
        }
        else
        {
            AddVmOpt(b, "tests.asserts", "false");
        }

        AddVmOpt(b, "tests.file.encoding", System.GetProperty("file.encoding"));
        System.err.Println(b.ToString());
    }

    /// <summary>
    /// Append a VM option (-Dkey=value) to a {@link StringBuilder}. Add quotes if spaces or other
    /// funky characters are detected.
    /// </summary>
    internal static void AddVmOpt(StringBuilder b, string key, object value)
    {
        if (value == null)
            return;
        b.Append(" -D").Append(key).Append("=");
        string v = value.ToString();
        // Add simplistic quoting. This varies a lot from system to system and between
        // shells... ANT should have some code for doing it properly.
        if (Pattern.Compile("[\\s=']").Matcher(v).Find())
        {
            v = '"' + v + '"';
        }

        b.Append(v);
    }
}