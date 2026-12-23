using Lucene.Store;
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

namespace Lucene.Util.Fst;
internal sealed class GrowableByteArrayDataOutput : Lucene.Store.DataOutput, Accountable
{
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(GrowableByteArrayDataOutput));
    private static readonly int INITIAL_SIZE = 1 << 8;
    // holds an initial size of 256 bytes. this byte array will only grow, but not shrink
    private byte[] bytes = new byte[INITIAL_SIZE];
    private int nextWrite;
    public override void WriteByte(byte b)
    {
        EnsureCapacity(1);
        bytes[nextWrite++] = b;
    }

    public override void WriteBytes(byte[] b, int offset, int len)
    {
        if (len == 0)
        {
            return;
        }

        EnsureCapacity(len);
        Array.Copy(b, offset, bytes, nextWrite, len);
        nextWrite += len;
    }

    public int GetPosition()
    {
        return nextWrite;
    }

    public byte[] GetBytes()
    {
        return bytes;
    }

    /// <summary>
    /// Set the position of the byte[], increasing the capacity if needed
    /// </summary>
    public void SetPosition(int newLen)
    {
        if (Asserts.Enabled && !(newLen >= 0))
            throw new InvalidOperationException("newLen>=0");
        if (newLen > nextWrite)
        {
            EnsureCapacity(newLen - nextWrite);
        }

        nextWrite = newLen;
    }

    /// <summary>
    /// Ensure we can write additional capacityToWrite bytes.
    /// </summary>
    /// <param name = "capacityToWrite">the additional bytes to write</param>
    private void EnsureCapacity(int capacityToWrite)
    {
        if (Asserts.Enabled && !(capacityToWrite > 0))
            throw new InvalidOperationException("capacityToWrite>0");
        bytes = ArrayUtil.Grow(bytes, nextWrite + capacityToWrite);
    }

    /// <summary>
    /// Writes all of our bytes to the target {@link DataOutput}.
    /// </summary>
    public void WriteTo(Lucene.Store.DataOutput @out)
    {
        @out.WriteBytes(bytes, 0, nextWrite);
    }

    /// <summary>
    /// Copies bytes from this store to a target byte array.
    /// </summary>
    public void WriteTo(int srcOffset, byte[] dest, int destOffset, int len)
    {
        if (Asserts.Enabled && !(srcOffset + len <= nextWrite))
            throw new InvalidOperationException("srcOffset+len<=nextWrite");
        Array.Copy(bytes, srcOffset, dest, destOffset, len);
    }

    public long RamBytesUsed()
    {
        return BASE_RAM_BYTES_USED + RamUsageEstimator.SizeOf(bytes);
    }
}