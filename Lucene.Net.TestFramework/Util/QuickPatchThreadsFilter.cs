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
public class QuickPatchThreadsFilter : ThreadFilter
{
    internal static readonly bool isJ9;
    static QuickPatchThreadsFilter()
    {
        isJ9 = Constants.JAVA_VENDOR.StartsWith("IBM");
    }

    public virtual bool Reject(ThreadWrapper t)
    {
        if (isJ9)
        {
            // LUCENE-6518
            if ("ClassCache Reaper".Equals(t.GetName()))
            {
                return true;
            }

            // LUCENE-4736
            StackTraceElement[] stack = t.GetStackTrace();
            if (stack.Length > 0 && stack[stack.Length - 1].GetClassName().Equals("java.util.Timer$TimerImpl"))
            {
                return true;
            }
        }

        return false;
    }
}