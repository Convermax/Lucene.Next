using Lucene.Misc.Util;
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

namespace Lucene.Misc;
public class CollectorMemoryTracker : MemoryTracker
{
    private readonly string name;
    private readonly AtomicInt64 memoryUsage;
    private readonly long memoryLimit;
    public CollectorMemoryTracker(string name, long memoryLimit)
    {
        this.name = name;
        this.memoryUsage = new AtomicInt64();
        this.memoryLimit = memoryLimit;
    }

    public virtual void UpdateBytes(long bytes)
    {
        long currentMemoryUsage = memoryUsage.AddAndGet(bytes);
        if (currentMemoryUsage > memoryLimit)
        {
            throw new InvalidOperationException("Memory limit exceeded for " + name);
        }

        if (currentMemoryUsage < 0)
        {
            throw new InvalidOperationException("Illegal Memory State for " + name);
        }
    }

    public virtual long GetBytes()
    {
        return memoryUsage.Get();
    }
}