using static Lucene.Util.ByteBlockPool;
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

namespace Lucene.Util;
public class BytesRefBlockPool : Accountable
{
    private static readonly long BASE_RAM_BYTES = RamUsageEstimator.ShallowSizeOfInstance(typeof(BytesRefBlockPool));
    private readonly ByteBlockPool byteBlockPool;
    public BytesRefBlockPool()
    {
        this.byteBlockPool = new ByteBlockPool(new ByteBlockPool.DirectAllocator());
    }

    public BytesRefBlockPool(ByteBlockPool byteBlockPool)
    {
        this.byteBlockPool = byteBlockPool;
    }

    /// <summary>
    /// Reset this buffer to the empty state.
    /// </summary>
    internal virtual void Reset()
    {
        // we don't need to 0-fill the buffers
        byteBlockPool.Reset(false, false);
    }

    /// <summary>
    /// Populates the given BytesRef with the term starting at <i>start</i>.
    /// </summary>
    /// <remarks>@see#fillBytesRef(BytesRef, int)</remarks>
    public virtual void FillBytesRef(BytesRef term, int start)
    {
        byte[] bytes = term.bytes = byteBlockPool.GetBuffer(start >> BYTE_BLOCK_SHIFT);
        int pos = start & BYTE_BLOCK_MASK;
        if ((bytes[pos] & 0x80) == 0)
        {
            // length is 1 byte
            term.length = bytes[pos];
            term.offset = pos + 1;
        }
        else
        {
            // length is 2 bytes
            term.length = ((short)(BitUtil.VH_BE_SHORT.Get(bytes, pos))) & 0x7FFF;
            term.offset = pos + 2;
        }

        if (Asserts.Enabled && !(term.length >= 0))
            throw new InvalidOperationException("term.length>=0");
    }

    /// <summary>
    /// Add a term returning the start position on the underlying {@link ByteBlockPool}. THis can be
    /// used to read back the value using {@link #fillBytesRef(BytesRef, int)}.
    /// </summary>
    /// <remarks>@see#fillBytesRef(BytesRef, int)</remarks>
    public virtual int AddBytesRef(BytesRef bytes)
    {
        int length = bytes.length;
        int len2 = 2 + bytes.length;
        if (len2 + byteBlockPool.byteUpto > BYTE_BLOCK_SIZE)
        {
            if (len2 > BYTE_BLOCK_SIZE)
            {
                throw new BytesRefHash.MaxBytesLengthExceededException("bytes can be at most " + (BYTE_BLOCK_SIZE - 2) + " in length; got " + bytes.length);
            }

            byteBlockPool.NextBuffer();
        }

        byte[] buffer = byteBlockPool.buffer;
        int bufferUpto = byteBlockPool.byteUpto;
        int textStart = bufferUpto + byteBlockPool.byteOffset;
        // We first encode the length, followed by the
        // bytes. Length is encoded as vInt, but will consume
        // 1 or 2 bytes at most (we reject too-long terms,
        // above).
        if (length < 128)
        {
            // 1 byte to store length
            buffer[bufferUpto] = (byte)(length);
            byteBlockPool.byteUpto += length + 1;
            if (Asserts.Enabled && !(length >= 0))
                throw new InvalidOperationException("Length must be positive: " + length);
            Array.Copy(bytes.bytes, bytes.offset, buffer, bufferUpto + 1, length);
        }
        else
        {
            // 2 byte to store length
            BitUtil.VH_BE_SHORT.Set(buffer, bufferUpto, (short)((length | 0x8000)));
            byteBlockPool.byteUpto += length + 2;
            Array.Copy(bytes.bytes, bytes.offset, buffer, bufferUpto + 2, length);
        }

        return textStart;
    }

    /// <summary>
    /// Computes the hash of the BytesRef at the given start. This is equivalent of doing:
    /// 
    /// <pre>
    ///     BytesRef bytes = new BytesRef();
    ///     fillTerm(bytes, start);
    ///     BytesRefHash.doHash(bytes.bytes, bytes.pos, bytes.len);
    ///  </pre>
    /// 
    /// It just saves the work of filling the BytesRef.
    /// </summary>
    internal virtual int Hash(int start)
    {
        int offset = start & BYTE_BLOCK_MASK;
        byte[] bytes = byteBlockPool.GetBuffer(start >> BYTE_BLOCK_SHIFT);
        int len;
        int pos;
        if ((bytes[offset] & 0x80) == 0)
        {
            // length is 1 byte
            len = bytes[offset];
            pos = offset + 1;
        }
        else
        {
            len = ((short)(BitUtil.VH_BE_SHORT.Get(bytes, offset))) & 0x7FFF;
            pos = offset + 2;
        }

        return BytesRefHash.DoHash(bytes, pos, len);
    }

    /// <summary>
    /// Computes the equality between the BytesRef at the start position with the provided BytesRef.
    /// This is equivalent of doing:
    /// 
    /// <pre>
    ///     BytesRef bytes = new BytesRef();
    ///     fillTerm(bytes, start);
    ///     DummyArrays.equals(bytes.bytes, bytes.offset, bytes.offset + length, b.bytes, b.offset, b.offset + b.length);
    ///  </pre>
    /// 
    /// It just saves the work of filling the BytesRef.
    /// </summary>
    internal virtual bool Equals(int start, BytesRef b)
    {
        byte[] bytes = byteBlockPool.GetBuffer(start >> BYTE_BLOCK_SHIFT);
        int pos = start & BYTE_BLOCK_MASK;
        int length;
        int offset;
        if ((bytes[pos] & 0x80) == 0)
        {
            // length is 1 byte
            length = bytes[pos];
            offset = pos + 1;
        }
        else
        {
            // length is 2 bytes
            length = ((short)(BitUtil.VH_BE_SHORT.Get(bytes, pos))) & 0x7FFF;
            offset = pos + 2;
        }

        return DummyArrays.Equals(bytes, offset, offset + length, b.bytes, b.offset, b.offset + b.length);
    }

    public virtual long RamBytesUsed()
    {
        return BASE_RAM_BYTES + byteBlockPool.RamBytesUsed();
    }
}