using static Lucene.Util.ByteBlockPool;

namespace Lucene.Util;

/// <summary>
/// <para>
/// Represents a logical list of ByteRef backed by a <see cref="ByteBlockPool"/>. It uses up to two bytes
/// to record the length of the BytesRef followed by the actual bytes. They can be read using the
/// start position returned when they are appended.
/// </para>
/// <para>
/// The <see cref="BytesRef"/> is written so it never crosses the <see cref="ByteBlockPool.ByteBlockSize"/>
/// boundary. The limit of the largest <see cref="BytesRef"/> is therefore <see cref="ByteBlockPool.ByteBlockSize"/>-2 bytes.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class BytesRefBlockPool : IAccountable
{
    private static readonly long BaseRamBytes = RamUsageEstimator.ShallowSizeOfInstance(typeof(BytesRefBlockPool));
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
    /// <seealso cref="FillBytesRef(BytesRef, int)"/>
    public virtual void FillBytesRef(BytesRef term, int start)
    {
        byte[] bytes = term.Bytes = byteBlockPool.GetBuffer(start >> ByteBlockShift);
        int pos = start & ByteBlockMask;
        if ((bytes[pos] & 0x80) == 0)
        {
            // length is 1 byte
            term.Length = bytes[pos];
            term.Offset = pos + 1;
        }
        else
        {
            // length is 2 bytes
            term.Length = ((short)BitUtil.VhBeShort.Get(bytes, pos)) & 0x7FFF;
            term.Offset = pos + 2;
        }

        if (Asserts.Enabled && !(term.Length >= 0))
            throw new InvalidOperationException("term.length>=0");
    }

    /// <summary>
    /// Add a term returning the start position on the underlying <see cref="ByteBlockPool"/>. THis can be
    /// used to read back the value using <see cref="FillBytesRef(BytesRef, int)"/>.
    /// </summary>
    /// <seealso cref="FillBytesRef(BytesRef, int)"/>
    public virtual int AddBytesRef(BytesRef bytes)
    {
        int length = bytes.Length;
        int len2 = 2 + bytes.Length;
        if (len2 + byteBlockPool.ByteUpto > ByteBlockSize)
        {
            if (len2 > ByteBlockSize)
            {
                throw new BytesRefHash.MaxBytesLengthExceededException("bytes can be at most " + (ByteBlockSize - 2) + " in length; got " + bytes.Length);
            }

            byteBlockPool.NextBuffer();
        }

        byte[] buffer = byteBlockPool.Buffer;
        int bufferUpto = byteBlockPool.ByteUpto;
        int textStart = bufferUpto + byteBlockPool.ByteOffset;
        // We first encode the length, followed by the
        // bytes. Length is encoded as vInt, but will consume
        // 1 or 2 bytes at most (we reject too-long terms,
        // above).
        if (length < 128)
        {
            // 1 byte to store length
            buffer[bufferUpto] = (byte)length;
            byteBlockPool.ByteUpto += length + 1;
            if (Asserts.Enabled && !(length >= 0))
                throw new InvalidOperationException("Length must be positive: " + length);
            Array.Copy(bytes.Bytes, bytes.Offset, buffer, bufferUpto + 1, length);
        }
        else
        {
            // 2 byte to store length
            BitUtil.VhBeShort.Set(buffer, bufferUpto, (short)(length | 0x8000));
            byteBlockPool.ByteUpto += length + 2;
            Array.Copy(bytes.Bytes, bytes.Offset, buffer, bufferUpto + 2, length);
        }

        return textStart;
    }

    /// <summary>
    /// Computes the hash of the BytesRef at the given start. This is equivalent of doing:
    ///
    /// <code>
    ///     BytesRef bytes = new BytesRef();
    ///     fillTerm(bytes, start);
    ///     BytesRefHash.doHash(bytes.bytes, bytes.pos, bytes.len);
    /// </code>
    ///
    /// It just saves the work of filling the BytesRef.
    /// </summary>
    internal virtual int Hash(int start)
    {
        int offset = start & ByteBlockMask;
        byte[] bytes = byteBlockPool.GetBuffer(start >> ByteBlockShift);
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
            len = ((short)BitUtil.VhBeShort.Get(bytes, offset)) & 0x7FFF;
            pos = offset + 2;
        }

        return BytesRefHash.DoHash(bytes, pos, len);
    }

    /// <summary>
    /// Computes the equality between the BytesRef at the start position with the provided BytesRef.
    /// This is equivalent of doing:
    ///
    /// <code>
    ///     BytesRef bytes = new BytesRef();
    ///     fillTerm(bytes, start);
    ///     Arrays.equals(bytes.bytes, bytes.offset, bytes.offset + length, b.bytes, b.offset, b.offset + b.length);
    /// </code>
    ///
    /// It just saves the work of filling the BytesRef.
    /// </summary>
    internal virtual bool Equals(int start, BytesRef b)
    {
        byte[] bytes = byteBlockPool.GetBuffer(start >> ByteBlockShift);
        int pos = start & ByteBlockMask;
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
            length = ((short)BitUtil.VhBeShort.Get(bytes, pos)) & 0x7FFF;
            offset = pos + 2;
        }

        return Arrays.Equals(bytes, offset, offset + length, b.Bytes, b.Offset, b.Offset + b.Length);
    }

    public virtual long RamBytesUsed => BaseRamBytes + byteBlockPool.RamBytesUsed;
}
