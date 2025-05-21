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
public abstract class Counter
{
    /// <summary>
    /// Adds the given delta to the counters current value
    /// </summary>
    /// <param name = "delta">the delta to add</param>
    /// <returns>the counters updated value</returns>
    public abstract long AddAndGet(long delta);
    /// <summary>
    /// Returns the counters current value
    /// </summary>
    /// <returns>the counters current value</returns>
    public abstract long Get();
    /// <summary>
    /// Returns a new counter. The returned counter is not thread-safe.
    /// </summary>
    public static Counter NewCounter()
    {
        return NewCounter(false);
    }

    /// <summary>
    /// Returns a new counter.
    /// </summary>
    /// <param name = "threadSafe"><code>true</code> if the returned counter can be used by multiple threads
    ///     concurrently.</param>
    /// <returns>a new counter.</returns>
    public static Counter NewCounter(bool threadSafe)
    {
        return threadSafe ? new AtomicCounter() : new SerialCounter();
    }

    private sealed class SerialCounter : Counter
    {
        private long count = 0;
        public override long AddAndGet(long delta)
        {
            return count += delta;
        }

        public override long Get()
        {
            return count;
        }
    }

    private sealed class AtomicCounter : Counter
    {
        private readonly AtomicInt64 count = new AtomicInt64();
        public override long AddAndGet(long delta)
        {
            return count.AddAndGet(delta);
        }

        public override long Get()
        {
            return count.Get();
        }
    }
}