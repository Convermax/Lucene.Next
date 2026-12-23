using Lucene.Codecs;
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

namespace Lucene.Util.Bkd;
public sealed class OfflinePointWriter : PointWriter
{
    internal readonly Lucene.Store.Directory tempDir;
    public readonly Lucene.Store.IndexOutput @out;
    public readonly string name;
    internal readonly BKDConfig config;
    internal long count;
    private bool closed;
    internal readonly long expectedCount;
    /// <summary>
    /// Create a new writer with an unknown number of incoming points
    /// </summary>
    public OfflinePointWriter(BKDConfig config, Lucene.Store.Directory tempDir, string tempFileNamePrefix, string desc, long expectedCount)
    {
        this.@out = tempDir.CreateTempOutput(tempFileNamePrefix, "bkd_" + desc, IOContext.DEFAULT);
        this.name = @out.GetName();
        this.tempDir = tempDir;
        this.config = config;
        this.expectedCount = expectedCount;
    }

    public void Append(byte[] packedValue, int docID)
    {
        if (Asserts.Enabled && !(closed == false))
            throw new InvalidOperationException("Point writer is already closed");
        if (Asserts.Enabled && !(packedValue.Length == config.PackedBytesLength()))
            throw new InvalidOperationException("[packedValue] must have length [" + config.PackedBytesLength() + "] but was [" + packedValue.Length + "]");
        @out.WriteBytes(packedValue, 0, packedValue.Length);
        // write bytes in big-endian order for comparing in lexicographically order
        @out.WriteInt(Integer.ReverseBytes(docID));
        count++;
        if (Asserts.Enabled && !(expectedCount == 0 || count <= expectedCount))
            throw new InvalidOperationException("expectedCount=" + expectedCount + " vs count=" + count);
    }

    public void Append(PointValue pointValue)
    {
        if (Asserts.Enabled && !(closed == false))
            throw new InvalidOperationException("Point writer is already closed");
        BytesRef packedValueDocID = pointValue.PackedValueDocIDBytes();
        if (Asserts.Enabled && !(packedValueDocID.length == config.BytesPerDoc()))
            throw new InvalidOperationException("[packedValue and docID] must have length [" + (config.BytesPerDoc()) + "] but was [" + packedValueDocID.length + "]");
        @out.WriteBytes(packedValueDocID.bytes, packedValueDocID.offset, packedValueDocID.length);
        count++;
        if (Asserts.Enabled && !(expectedCount == 0 || count <= expectedCount))
            throw new InvalidOperationException("expectedCount=" + expectedCount + " vs count=" + count);
    }

    public PointReader GetReader(long start, long length)
    {
        byte[] buffer = new byte[config.BytesPerDoc()];
        return GetReader(start, length, buffer);
    }

    internal OfflinePointReader GetReader(long start, long length, byte[] reusableBuffer)
    {
        if (Asserts.Enabled && !(closed))
            throw new InvalidOperationException("point writer is still open and trying to get a reader");
        if (Asserts.Enabled && !(start + length <= count))
            throw new InvalidOperationException("start=" + start + " length=" + length + " count=" + count);
        if (Asserts.Enabled && !(expectedCount == 0 || count == expectedCount))
            throw new InvalidOperationException("expectedCount==0||count==expectedCount");
        return new OfflinePointReader(config, tempDir, name, start, length, reusableBuffer);
    }

    public long Count()
    {
        return count;
    }

    public void Dispose()
    {
        if (closed == false)
        {
            try
            {
                CodecUtil.WriteFooter(@out);
            }
            finally
            {
                @out.Dispose();
                closed = true;
            }
        }
    }

    public void Destroy()
    {
        tempDir.DeleteFile(name);
    }

    public override string ToString()
    {
        return "OfflinePointWriter(count=" + count + " tempFileName=" + name + ")";
    }
}