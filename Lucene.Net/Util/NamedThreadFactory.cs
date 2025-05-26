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

namespace Org.Apache.Lucene.Util;
public class NamedThreadFactory : ThreadFactory
{
    private static readonly AtomicInt32 threadPoolNumber = new AtomicInt32(1);
    private readonly ThreadGroup group;
    private readonly AtomicInt32 threadNumber = new AtomicInt32(1);
    private static readonly string NAME_PATTERN = "%s-%d-thread";
    private readonly string threadNamePrefix;
    /// <summary>
    /// Creates a new {@link NamedThreadFactory} instance
    /// </summary>
    /// <param name = "threadNamePrefix">the name prefix assigned to each thread created.</param>
    public NamedThreadFactory(string threadNamePrefix)
    {
        group = GetThreadGroup();
        this.threadNamePrefix = String.Format(Locale.ROOT, NAME_PATTERN, CheckPrefix(threadNamePrefix), threadPoolNumber.GetAndIncrement());
    }

    [SuppressForbidden(reason: "security manager")]
    private static ThreadGroup GetThreadGroup()
    {
        SecurityManager s = System.GetSecurityManager();
        if (s != null)
        {
            return s.GetThreadGroup();
        }
        else
        {
            return Thread.CurrentThread().GetThreadGroup();
        }
    }

    private static string CheckPrefix(string prefix)
    {
        return prefix == null || prefix.Length() == 0 ? "Lucene" : prefix;
    }

    /// <summary>
    /// Creates a new {@link Thread}
    /// </summary>
    /// <remarks>@seejava.util.concurrent.ThreadFactory#newThread(java.lang.Runnable)</remarks>
    public virtual ThreadWrapper NewThread(Runnable r)
    {
        ThreadWrapper t = new ThreadWrapper(group, r, String.Format(Locale.ROOT, "%s-%d", this.threadNamePrefix, threadNumber.GetAndIncrement()), 0);
        t.SetDaemon(false);
        t.SetPriority(Thread.NORM_PRIORITY);
        return t;
    }
}