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
[SuppressForbidden(reason: "security manager")]
public sealed class TestSecurityManager : SecurityManager
{
    private static readonly string JUNIT4_TEST_RUNNER_PACKAGE = "com.carrotsearch.ant.tasks.junit4.";
    private static readonly string ECLIPSE_TEST_RUNNER_PACKAGE = "org.eclipse.jdt.internal.junit.runner.";
    private static readonly string IDEA_TEST_RUNNER_PACKAGE = "com.intellij.rt.execution.junit.";
    private static readonly string GRADLE_TEST_RUNNER_PACKAGE = "worker.org.gradle.process.internal.worker.";
    private static readonly string SYSTEM_CLASS_NAME = typeof(System).GetName();
    private static readonly string RUNTIME_CLASS_NAME = typeof(Runtime).GetName();
    /// <summary>
    /// Creates a new TestSecurityManager. This ctor is called on JVM startup, when {@code
    /// -Djava.security.manager=org.apache.lucene.tests.util.TestSecurityManager} is passed to JVM.
    /// </summary>
    public TestSecurityManager() : base()
    {
    }

    /// <summary>
    /// {@inheritDoc}
    /// 
    /// <p>This method inspects the stack trace and checks who is calling {@link System#exit(int)} and
    /// similar methods
    /// </summary>
    /// <exception cref = "SecurityException">if the caller of this method is not the test runner itself.</exception>
    public void CheckExit(int status)
    {
        if (StackWalker.GetInstance().Walk(((s) => // skip all internal stack frames
 s.DropWhile(Predicate.Not(TestSecurityManager.IsExitStackFrame())).DropWhile(TestSecurityManager.IsExitStackFrame()).Limit(1).Map(StackFrame.GetClassName()).NoneMatch(((c) => c.StartsWith(JUNIT4_TEST_RUNNER_PACKAGE) || c.StartsWith(ECLIPSE_TEST_RUNNER_PACKAGE) || c.StartsWith(IDEA_TEST_RUNNER_PACKAGE) || c.StartsWith(GRADLE_TEST_RUNNER_PACKAGE))))))
        {
            throw new SecurityException(String.Format(Locale.ENGLISH, "System/Runtime.exit(%1$d) or halt(%1$d) calls are not allowed because they terminate the test runner's JVM.", status));
        }

        // we passed the stack check, delegate to super, so default policy can still deny permission:
        base.CheckExit(status);
    }

    private static bool IsExitStackFrame(StackFrame f)
    {
        string methodName = f.GetMethodName(), className = f.GetClassName();
        return ("exit".Equals(methodName) || "halt".Equals(methodName)) && (SYSTEM_CLASS_NAME.Equals(className) || RUNTIME_CLASS_NAME.Equals(className));
    }
}