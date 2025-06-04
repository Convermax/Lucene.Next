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
public class IsSystemThread : Predicate<ThreadWrapper>
{
    internal static readonly bool isJ9;
    static IsSystemThread()
    {
        isJ9 = Constants.JAVA_VENDOR.StartsWith("IBM");
    }

    public virtual bool Test(ThreadWrapper t)
    {
        var threadName = t.GetName();
        switch (threadName)
        {
            case "ClassCache Reaper":
            case "junit-jupiter-timeout-watcher":
            case "JNA Cleaner":
                return true;
        }

        if (isJ9 && Stream.Of(t.GetStackTrace()).AnyMatch(((frame) => frame.GetClassName().Equals("java.util.Timer$TimerImpl"))))
        {
            return true;
        }

        return false;
    }
}