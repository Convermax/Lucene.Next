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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Tests.Util;
public class FailureMarker : RunListener
{
    internal static readonly AtomicInt32 failures = new AtomicInt32();
    public override void TestFailure(Org.Apache.Lucene.Tests.Store.MockDirectoryWrapper.Failure failure)
    {
        failures.IncrementAndGet();
    }

    public static bool HadFailures()
    {
        return failures.Get() > 0;
    }

    internal static int GetFailures()
    {
        return failures.Get();
    }

    public static void ResetFailures()
    {
        failures.Set(0);
    }
}