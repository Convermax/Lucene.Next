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
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util.Bkd;
public sealed class OfflinePointReader : PointReader
{
    internal long countLeft;
    internal readonly IndexInput @in;
    internal byte[] onHeapBuffer;
    internal int offset;
    private bool @checked;
    private readonly BKDConfig config;
    private int pointsInBuffer;
    private readonly int maxPointOnHeap;
    // File name we are reading
    internal readonly string name;
    private readonly OfflinePointValue pointValue;
    public OfflinePointReader(BKDConfig config, Org.Apache.Lucene.Store.Directory tempDir, string tempFileName, long start, long length, byte[] reusableBuffer)
    {
        this.config = config;
        if ((start + length) * config.BytesPerDoc() + CodecUtil.FooterLength() > tempDir.FileLength(tempFileName))
        {
            throw new ArgumentException("requested slice is beyond the length of this file: start=" + start + " length=" + length + " bytesPerDoc=" + config.BytesPerDoc() + " fileLength=" + tempDir.FileLength(tempFileName) + " tempFileName=" + tempFileName);
        }

        if (reusableBuffer == null)
        {
            throw new ArgumentException("[reusableBuffer] cannot be null");
        }

        if (reusableBuffer.Length < config.BytesPerDoc())
        {
            throw new ArgumentException("Length of [reusableBuffer] must be bigger than " + config.BytesPerDoc());
        }

        this.maxPointOnHeap = reusableBuffer.Length / config.BytesPerDoc();
        // Best-effort checksumming:
        if (start == 0 && length * config.BytesPerDoc() == tempDir.FileLength(tempFileName) - CodecUtil.FooterLength())
        {
            // If we are going to read the entire file, e.g. because BKDWriter is now
            // partitioning it, we open with checksums:
            @in = tempDir.OpenChecksumInput(tempFileName);
        }
        else
        {
            // Since we are going to seek somewhere in the middle of a possibly huge
            // file, and not read all bytes from there, don't use ChecksumIndexInput here.
            // This is typically fine, because this same file will later be read fully,
            // at another level of the BKDWriter recursion
            @in = tempDir.OpenInput(tempFileName, IOContext.READONCE);
        }

        name = tempFileName;
        long seekFP = start * config.BytesPerDoc();
        @in.Seek(seekFP);
        countLeft = length;
        this.onHeapBuffer = reusableBuffer;
        this.pointValue = new OfflinePointValue(config, onHeapBuffer);
    }

    public bool Next()
    {
        if (this.pointsInBuffer == 0)
        {
            if (countLeft >= 0)
            {
                if (countLeft == 0)
                {
                    return false;
                }
            }

            try
            {
                if (countLeft > maxPointOnHeap)
                {
                    @in.ReadBytes(onHeapBuffer, 0, maxPointOnHeap * config.BytesPerDoc());
                    pointsInBuffer = maxPointOnHeap - 1;
                    countLeft -= maxPointOnHeap;
                }
                else
                {
                    @in.ReadBytes(onHeapBuffer, 0, (int)(countLeft) * config.BytesPerDoc());
                    pointsInBuffer = Math.ToIntExact(countLeft - 1);
                    countLeft = 0;
                }

                this.offset = 0;
            }
            catch (System.IO.EndOfStreamException eofe)
            {
                if (!(countLeft == -1))
                    Debug.Fail("countLeft==-1");
                return false;
            }
        }
        else
        {
            this.pointsInBuffer--;
            this.offset += config.BytesPerDoc();
        }

        return true;
    }

    public PointValue PointValue()
    {
        pointValue.SetOffset(offset);
        return pointValue;
    }

    public void Dispose()
    {
        try
        {
            if (countLeft == 0 && @in is Org.Apache.Lucene.Store.ChecksumIndexInput && @checked == false)
            {
                // System.out.println("NOW CHECK: " + name);
                @checked = true;
                CodecUtil.CheckFooter((Org.Apache.Lucene.Store.ChecksumIndexInput)(@in));
            }
        }
        finally
        {
            @in.Dispose();
        }
    }

    /// <summary>
    /// Reusable implementation for a point value offline
    /// </summary>
    internal class OfflinePointValue : PointValue
    {
        internal readonly BytesRef packedValue;
        internal readonly BytesRef packedValueDocID;
        internal readonly int packedValueLength;
        internal OfflinePointValue(BKDConfig config, byte[] value)
        {
            this.packedValueLength = config.PackedBytesLength();
            this.packedValue = new BytesRef(value, 0, packedValueLength);
            this.packedValueDocID = new BytesRef(value, 0, config.BytesPerDoc());
        }

        /// <summary>
        /// Sets a new value by changing the offset.
        /// </summary>
        public virtual void SetOffset(int offset)
        {
            packedValue.offset = offset;
            packedValueDocID.offset = offset;
        }

        public virtual BytesRef PackedValue()
        {
            return packedValue;
        }

        public virtual int DocID()
        {
            int position = packedValueDocID.offset + packedValueLength;
            return (int)(BitUtil.VH_BE_INT.Get(packedValueDocID.bytes, position));
        }

        public virtual BytesRef PackedValueDocIDBytes()
        {
            return packedValueDocID;
        }
    }
}