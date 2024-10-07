using Org.Apache.Lucene.Codecs;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util.Bkd;
public sealed class OfflinePointWriter : PointWriter
{
    internal readonly Org.Apache.Lucene.Store.Directory tempDir;
    public readonly Org.Apache.Lucene.Store.IndexOutput @out;
    public readonly string name;
    internal readonly BKDConfig config;
    internal long count;
    private bool closed;
    internal readonly long expectedCount;
    /// <summary>
    /// Create a new writer with an unknown number of incoming points
    /// </summary>
    public OfflinePointWriter(BKDConfig config, Org.Apache.Lucene.Store.Directory tempDir, string tempFileNamePrefix, string desc, long expectedCount)
    {
        this.@out = tempDir.CreateTempOutput(tempFileNamePrefix, "bkd_" + desc, IOContext.DEFAULT);
        this.name = @out.GetName();
        this.tempDir = tempDir;
        this.config = config;
        this.expectedCount = expectedCount;
    }

    public void Append(byte[] packedValue, int docID)
    {
        @out.WriteBytes(packedValue, 0, packedValue.Length);
        // write bytes in big-endian order for comparing in lexicographically order
        @out.WriteInt(Integer.ReverseBytes(docID));
        count++;
    }

    public void Append(PointValue pointValue)
    {
        BytesRef packedValueDocID = pointValue.PackedValueDocIDBytes();
        @out.WriteBytes(packedValueDocID.bytes, packedValueDocID.offset, packedValueDocID.length);
        count++;
    }

    public PointReader GetReader(long start, long length)
    {
        byte[] buffer = new byte[config.BytesPerDoc()];
        return GetReader(start, length, buffer);
    }

    protected OfflinePointReader GetReader(long start, long length, byte[] reusableBuffer)
    {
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