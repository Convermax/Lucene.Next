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
public class VerifyTestClassNamingConvention : AbstractBeforeAfterRule
{
    private readonly string packagePrefix;
    private readonly Regex namingConvention;
    public VerifyTestClassNamingConvention(string packagePrefix, Regex namingConvention)
    {
        this.packagePrefix = packagePrefix;
        this.namingConvention = namingConvention;
    }

    protected override void Before()
    {
        if (TestRuleIgnoreTestSuites.IsRunningNested())
        {
            // Ignore nested test suites that test the test framework itself.
            return;
        }

        Check(RandomizedContext.Current().GetTargetClass());
    }

    public virtual void Check(Type clazz)
    {
        string suiteName = clazz.GetName();
        Matcher matcher = namingConvention.Matcher(suiteName);
        if (suiteName.StartsWith(packagePrefix, StringComparison.Ordinal) && !matcher.Matches())
        {
            throw new InvalidOperationException(packagePrefix + " suite must follow " + namingConvention + " naming convention: " + suiteName);
        }
    }
}