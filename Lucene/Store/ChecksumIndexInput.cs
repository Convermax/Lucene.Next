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

namespace Lucene.Store;
public abstract class ChecksumIndexInput : IndexInput
{
    private static readonly int SKIP_BUFFER_SIZE = 1024;
    /* This buffer is used when skipping bytes in skipBytes(). Skipping bytes
     * still requires reading in the bytes we skip in order to update the checksum.
     * The reason we need to use an instance member instead of sharing a single
     * static instance across threads is that multiple instances invoking skipBytes()
     * concurrently on different threads can clobber the contents of a shared buffer,
     * corrupting the checksum. See LUCENE-5583 for additional context.
     */
    private byte[] skipBuffer;
    /// <summary>
    /// resourceDescription should be a non-null, opaque string describing this resource; it's returned
    /// from {@link #toString}.
    /// </summary>
    protected ChecksumIndexInput(string resourceDescription) : base(resourceDescription)
    {
    }

    /// <summary>
    /// Returns the current checksum value
    /// </summary>
    public abstract long GetChecksum();
    /// <summary>
    /// {@inheritDoc}
    /// 
    /// <p>{@link ChecksumIndexInput} can only seek forward and seeks are expensive since they imply to
    /// read bytes in-between the current position and the target position in order to update the
    /// checksum.
    /// </summary>
    public override void Seek(long pos)
    {
        long curFP = GetFilePointer();
        long skip = pos - curFP;
        if (skip < 0)
        {
            throw new InvalidOperationException(GetType() + " cannot seek backwards (pos=" + pos + " getFilePointer()=" + curFP + ")");
        }

        SkipByReading(skip);
    }

    /// <summary>
    /// Skip over <code>numBytes</code> bytes. The contract on this method is that it should have the
    /// same behavior as reading the same number of bytes into a buffer and discarding its content.
    /// Negative values of <code>numBytes</code> are not supported.
    /// </summary>
    private void SkipByReading(long numBytes)
    {
        if (skipBuffer == null)
        {
            skipBuffer = new byte[SKIP_BUFFER_SIZE];
        }

        if (Asserts.Enabled && !(skipBuffer.Length == SKIP_BUFFER_SIZE))
            throw new InvalidOperationException("skipBuffer.length==SKIP_BUFFER_SIZE");
        for (long skipped = 0; skipped < numBytes;)
        {
            int step = (int)(Math.Min(SKIP_BUFFER_SIZE, numBytes - skipped));
            ReadBytes(skipBuffer, 0, step, false);
            skipped += step;
        }
    }
}