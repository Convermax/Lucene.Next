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

namespace Lucene.Index;
internal sealed class SharedIndexingScratch
{
    /// <summary>
    /// Size in bytes of the shared byte scratch buffer.
    /// </summary>
    internal static readonly int BYTES_SCRATCH_SIZE = 4 * 1024;
    /// <summary>
    /// Number of ints in the shared int scratch buffer (4 KB).
    /// </summary>
    internal static readonly int INTS_SCRATCH_SIZE = 1024;
    private readonly Counter bytesUsed;
    private byte[] bytesScratchBuffer;
    private int[] intsScratchBuffer;
    internal SharedIndexingScratch(Counter bytesUsed)
    {
        this.bytesUsed = bytesUsed;
    }

    /// <summary>
    /// Returns the shared byte scratch buffer, allocating it on the first call and tracking its RAM
    /// via the {@link Counter} supplied at construction.
    /// 
    /// <p>Callers must treat the returned array as transient scratch.
    /// </summary>
    internal byte[] BytesScratch()
    {
        if (bytesScratchBuffer == null)
        {
            bytesScratchBuffer = new byte[BYTES_SCRATCH_SIZE];
            bytesUsed.AddAndGet(BYTES_SCRATCH_SIZE);
        }

        return bytesScratchBuffer;
    }

    /// <summary>
    /// Returns the shared int scratch buffer, allocating it on the first call and tracking its RAM via
    /// the {@link Counter} supplied at construction.
    /// 
    /// <p>Callers must treat the returned array as transient scratch.
    /// </summary>
    internal int[] IntsScratch()
    {
        if (intsScratchBuffer == null)
        {
            intsScratchBuffer = new int[INTS_SCRATCH_SIZE];
            bytesUsed.AddAndGet((long)(INTS_SCRATCH_SIZE) * sizeof(int));
        }

        return intsScratchBuffer;
    }
}