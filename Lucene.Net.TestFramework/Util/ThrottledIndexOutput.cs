using Org.Apache.Lucene.Store;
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
public class ThrottledIndexOutput : FilterIndexOutput
{
    public static readonly int DEFAULT_MIN_WRITTEN_BYTES = 1024;
    private readonly int bytesPerSecond;
    private long flushDelayMillis;
    private long closeDelayMillis;
    private long seekDelayMillis;
    private long pendingBytes;
    private long minBytesWritten;
    private long timeElapsed;
    private readonly byte[] bytes = new byte[1];
    public virtual ThrottledIndexOutput NewFromDelegate(Org.Apache.Lucene.Store.IndexOutput @out)
    {
        return new ThrottledIndexOutput(bytesPerSecond, flushDelayMillis, closeDelayMillis, seekDelayMillis, minBytesWritten, @out);
    }

    public ThrottledIndexOutput(int bytesPerSecond, long delayInMillis, Org.Apache.Lucene.Store.IndexOutput @out) : this(bytesPerSecond, delayInMillis, delayInMillis, delayInMillis, DEFAULT_MIN_WRITTEN_BYTES, @out)
    {
    }

    public ThrottledIndexOutput(int bytesPerSecond, long delays, int minBytesWritten, Org.Apache.Lucene.Store.IndexOutput @out) : this(bytesPerSecond, delays, delays, delays, minBytesWritten, @out)
    {
    }

    public static int MBitsToBytes(int mbits)
    {
        return mbits * 125000000;
    }

    public ThrottledIndexOutput(int bytesPerSecond, long flushDelayMillis, long closeDelayMillis, long seekDelayMillis, long minBytesWritten, Org.Apache.Lucene.Store.IndexOutput @out) : base("ThrottledIndexOutput(" + @out + ")", @out == null ? "n/a" : @out.GetName(), @out)
    {
        if (!(bytesPerSecond > 0))
            Debug.Fail("bytesPerSecond>0");
        this.bytesPerSecond = bytesPerSecond;
        this.flushDelayMillis = flushDelayMillis;
        this.closeDelayMillis = closeDelayMillis;
        this.seekDelayMillis = seekDelayMillis;
        this.minBytesWritten = minBytesWritten;
    }

    public override void Dispose()
    {
        try
        {
            Sleep(closeDelayMillis + GetDelay(true));
        }
        finally
        {
            @out.Dispose();
        }
    }

    public override void WriteByte(byte b)
    {
        bytes[0] = b;
        WriteBytes(bytes, 0, 1);
    }

    public override void WriteBytes(byte[] b, int offset, int length)
    {
        long before = System.NanoTime();
        // TODO: sometimes, write only half the bytes, then
        // sleep, then 2nd half, then sleep, so we sometimes
        // interrupt having only written not all bytes
        @out.WriteBytes(b, offset, length);
        timeElapsed += System.NanoTime() - before;
        pendingBytes += length;
        Sleep(GetDelay(false));
    }

    protected virtual long GetDelay(bool closing)
    {
        if (pendingBytes > 0 && (closing || pendingBytes > minBytesWritten))
        {
            // nano to sec
            long actualBps = (timeElapsed / pendingBytes) * 1000000000L;
            if (actualBps > bytesPerSecond)
            {
                long expected = (pendingBytes * 1000L / bytesPerSecond);
                long delay = expected - TimeUnit.NANOSECONDS.ToMillis(timeElapsed);
                pendingBytes = 0;
                timeElapsed = 0;
                return delay;
            }
        }

        return 0;
    }

    [SuppressForbidden(reason: "Thread sleep")]
    private static void Sleep(long ms)
    {
        if (ms <= 0)
        {
            return;
        }

        try
        {
            Thread.Sleep(ms);
        }
        catch (InterruptedException e)
        {
            throw new ThreadInterruptedException(e);
        }
    }
}