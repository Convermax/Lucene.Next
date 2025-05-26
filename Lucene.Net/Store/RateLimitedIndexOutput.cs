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

namespace Org.Apache.Lucene.Store;
public sealed class RateLimitedIndexOutput : FilterIndexOutput
{
    private readonly RateLimiter rateLimiter;
    /// <summary>
    /// How many bytes we've written since we last called rateLimiter.pause.
    /// </summary>
    private long bytesSinceLastPause;
    /// <summary>
    /// Cached here not not always have to call RateLimiter#getMinPauseCheckBytes() which does volatile
    /// read.
    /// </summary>
    private long currentMinPauseCheckBytes;
    public RateLimitedIndexOutput(RateLimiter rateLimiter, Org.Apache.Lucene.Store.IndexOutput @out) : base("RateLimitedIndexOutput(" + @out + ")", @out.GetName(), @out)
    {
        this.rateLimiter = rateLimiter;
        this.currentMinPauseCheckBytes = rateLimiter.GetMinPauseCheckBytes();
    }

    public override void WriteByte(byte b)
    {
        bytesSinceLastPause++;
        CheckRate();
        @out.WriteByte(b);
    }

    public override void WriteBytes(byte[] b, int offset, int length)
    {
        bytesSinceLastPause += length;
        CheckRate();
        // The bytes array slice is written without pauses.
        // This can cause instant write rate to breach rate limit if there have
        // been no writes for enough time to keep the average write rate within limit.
        // See https://issues.apache.org/jira/browse/LUCENE-10448
        @out.WriteBytes(b, offset, length);
    }

    public override void WriteInt(int i)
    {
        bytesSinceLastPause += sizeof(int);
        CheckRate();
        @out.WriteInt(i);
    }

    public override void WriteShort(short i)
    {
        bytesSinceLastPause += sizeof(short);
        CheckRate();
        @out.WriteShort(i);
    }

    public override void WriteLong(long i)
    {
        bytesSinceLastPause += sizeof(long) ;
        CheckRate();
        @out.WriteLong(i);
    }

    private void CheckRate()
    {
        if (bytesSinceLastPause > currentMinPauseCheckBytes)
        {
            rateLimiter.Pause(bytesSinceLastPause);
            bytesSinceLastPause = 0;
            currentMinPauseCheckBytes = rateLimiter.GetMinPauseCheckBytes();
        }
    }
}