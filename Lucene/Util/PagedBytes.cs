using System.Globalization;
using Lucene.Store;

namespace Lucene.Util;

/// <summary>
/// Represents a logical byte[] as a series of pages. You can write-once into the logical byte[]
/// (append only), using copy, and then retrieve slices (BytesRef) into it using fill.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class PagedBytes : IAccountable
{
    private static readonly long BaseRamBytesUsed = RamUsageEstimator.ShallowSizeOfInstance(typeof(PagedBytes));
    private byte[][] blocks = new byte[16][];
    private int numBlocks;
    // TODO: these are unused?
    private readonly int blockSize;
    private readonly int blockBits;
    private readonly int blockMask;
    private bool didSkipBytes;
    private bool frozen;
    private int upto;
    private byte[] currentBlock;
    private readonly long bytesUsedPerBlock;
    private static readonly byte[] EmptyBytes = new byte[0];
    /// <summary>
    /// Provides methods to read BytesRefs from a frozen PagedBytes.
    /// </summary>
    /// <seealso cref="Freeze"/>
    public sealed class Reader : IAccountable
    {
        private static readonly long BaseRamBytesUsed = RamUsageEstimator.ShallowSizeOfInstance(typeof(Reader));
        private readonly byte[][] blocks;
        private readonly int blockBits;
        private readonly int blockMask;
        private readonly int blockSize;
        private readonly long bytesUsedPerBlock;
        internal Reader(PagedBytes pagedBytes)
        {
            blocks = ArrayUtil.CopyOfSubArray(pagedBytes.blocks, 0, pagedBytes.numBlocks);
            blockBits = pagedBytes.blockBits;
            blockMask = pagedBytes.blockMask;
            blockSize = pagedBytes.blockSize;
            bytesUsedPerBlock = pagedBytes.bytesUsedPerBlock;
        }

        /// <summary>
        /// <para>
        /// Gets a slice out of <see cref="PagedBytes"/> starting at <i>start</i> with a given length. Iff the
        /// slice spans across a block border this method will allocate sufficient resources and copy the
        /// paged data.
        /// </para>
        /// <para>
        /// Slices spanning more than two blocks are not supported.
        /// </para>
        /// </summary>
        /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
        public void FillSlice(BytesRef b, long start, int length)
        {
            if (Asserts.Enabled && !(length >= 0))
                throw new InvalidOperationException("length=" + length);
            if (Asserts.Enabled && !(length <= blockSize + 1))
                throw new InvalidOperationException("length=" + length);
            b.Length = length;
            if (length == 0)
            {
                return;
            }

            int index = (int)(start >> blockBits);
            int offset = (int)(start & blockMask);
            if (blockSize - offset >= length)
            {
                // Within block
                b.Bytes = blocks[index];
                b.Offset = offset;
            }
            else
            {
                // Split
                b.Bytes = new byte[length];
                b.Offset = 0;
                Array.Copy(blocks[index], offset, b.Bytes, 0, blockSize - offset);
                Array.Copy(blocks[1 + index], 0, b.Bytes, blockSize - offset, length - (blockSize - offset));
            }
        }

        /// <summary>
        /// Get the byte at the given offset.
        /// </summary>
        /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
        public byte GetByte(long o)
        {
            int index = (int)(o >> blockBits);
            int offset = (int)(o & blockMask);
            return blocks[index][offset];
        }

        // TODO: this really needs to be refactored into fieldcacheimpl
        /// <summary>
        /// <para>
        /// Reads length as 1 or 2 byte vInt prefix, starting at <i>start</i>.
        /// </para>
        /// <para>
        /// <b>Note:</b> this method does not support slices spanning across block borders.
        /// </para>
        /// </summary>
        /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
        public void Fill(BytesRef b, long start)
        {
            int index = (int)(start >> blockBits);
            int offset = (int)(start & blockMask);
            byte[] block = b.Bytes = blocks[index];
            if ((block[offset] & 128) == 0)
            {
                b.Length = block[offset];
                b.Offset = offset + 1;
            }
            else
            {
                b.Length = ((short)BitUtil.VhBeShort.Get(block, offset)) & 0x7FFF;
                b.Offset = offset + 2;
                if (Asserts.Enabled && !(b.Length > 0))
                    throw new InvalidOperationException("b.length>0");
            }
        }

        public long RamBytesUsed
        {
            get
            {
                long size = BaseRamBytesUsed + RamUsageEstimator.ShallowSizeOf(blocks);
                if (blocks.Length > 0)
                {
                    size += (blocks.Length - 1) * bytesUsedPerBlock;
                    size += RamUsageEstimator.SizeOf(blocks[blocks.Length - 1]);
                }

                return size;
            }
        }

        public override string ToString()
        {
            return "PagedBytes(blocksize=" + blockSize + ")";
        }
    }

    /// <summary>
    /// 1&lt; &lt;blockBits must be bigger than biggest single BytesRef slice that will be pulled
    /// </summary>
    public PagedBytes(int blockBits)
    {
        if (Asserts.Enabled && !(blockBits > 0 && blockBits <= 31))
            throw new InvalidOperationException(Convert.ToString(blockBits, CultureInfo.InvariantCulture));
        this.blockSize = 1 << blockBits;
        this.blockBits = blockBits;
        blockMask = blockSize - 1;
        upto = blockSize;
        bytesUsedPerBlock = RamUsageEstimator.AlignObjectSize(blockSize + RamUsageEstimator.NumBytesArrayHeader);
        numBlocks = 0;
    }

    private void AddBlock(byte[] block)
    {
        blocks = ArrayUtil.Grow(blocks, numBlocks + 1);
        blocks[numBlocks++] = block;
    }

    /// <summary>
    /// Read this many bytes from in
    /// </summary>
    public void Copy(IndexInput @in, long byteCount)
    {
        while (byteCount > 0)
        {
            int left = blockSize - upto;
            if (left == 0)
            {
                if (currentBlock != null)
                {
                    AddBlock(currentBlock);
                }

                currentBlock = new byte[blockSize];
                upto = 0;
                left = blockSize;
            }

            if (left < byteCount)
            {
                @in.ReadBytes(currentBlock, upto, left, false);
                upto = blockSize;
                byteCount -= left;
            }
            else
            {
                @in.ReadBytes(currentBlock, upto, (int)byteCount, false);
                upto += (int)byteCount;
                break;
            }
        }
    }

    /// <summary>
    /// Copy BytesRef in, setting BytesRef out to the result. Do not use this if you will use
    /// freeze(true). This only supports bytes.length &lt;= blockSize
    /// </summary>
    public void Copy(BytesRef bytes, BytesRef @out)
    {
        int left = blockSize - upto;
        if (bytes.Length > left || currentBlock == null)
        {
            if (currentBlock != null)
            {
                AddBlock(currentBlock);
                didSkipBytes = true;
            }

            currentBlock = new byte[blockSize];
            upto = 0;
            left = blockSize;
            if (Asserts.Enabled && !(bytes.Length <= blockSize))
                throw new InvalidOperationException("bytes.length<=blockSize"); // TODO: we could also support variable block sizes
        }

        @out.Bytes = currentBlock;
        @out.Offset = upto;
        @out.Length = bytes.Length;
        Array.Copy(bytes.Bytes, bytes.Offset, currentBlock, upto, bytes.Length);
        upto += bytes.Length;
    }

    /// <summary>
    /// Commits final byte[], trimming it if necessary and if trim=true
    /// </summary>
    public Reader Freeze(bool trim)
    {
        if (frozen)
        {
            throw new InvalidOperationException("already frozen");
        }

        if (didSkipBytes)
        {
            throw new InvalidOperationException("cannot freeze when copy(BytesRef, BytesRef) was used");
        }

        if (trim && upto < blockSize)
        {
            currentBlock = ArrayUtil.CopyOfSubArray(currentBlock, 0, upto);
        }

        if (currentBlock == null)
        {
            currentBlock = EmptyBytes;
        }

        AddBlock(currentBlock);
        frozen = true;
        currentBlock = null;
        return new PagedBytes.Reader(this);
    }

    public long Pointer
    {
        get
        {
            if (currentBlock == null)
            {
                return 0;
            }
            else
            {
                return (numBlocks * ((long)blockSize)) + upto;
            }
        }
    }

    public long RamBytesUsed
    {
        get
        {
            long size = BaseRamBytesUsed + RamUsageEstimator.ShallowSizeOf(blocks);
            if (numBlocks > 0)
            {
                size += (numBlocks - 1) * bytesUsedPerBlock;
                size += RamUsageEstimator.SizeOf(blocks[numBlocks - 1]);
            }

            if (currentBlock != null)
            {
                size += RamUsageEstimator.SizeOf(currentBlock);
            }

            return size;
        }
    }

    // TODO: this really needs to be refactored into fieldcacheimpl!
    /// <summary>
    /// Copy bytes in, writing the length as a 1 or 2 byte vInt prefix.
    /// </summary>
    public long CopyUsingLengthPrefix(BytesRef bytes)
    {
        if (bytes.Length >= 32768)
        {
            throw new ArgumentException("max length is 32767 (got " + bytes.Length + ")");
        }

        if (upto + bytes.Length + 2 > blockSize)
        {
            if (bytes.Length + 2 > blockSize)
            {
                throw new ArgumentException("block size " + blockSize + " is too small to store length " + bytes.Length + " bytes");
            }

            if (currentBlock != null)
            {
                AddBlock(currentBlock);
            }

            currentBlock = new byte[blockSize];
            upto = 0;
        }

        long pointer = Pointer;
        if (bytes.Length < 128)
        {
            currentBlock[upto++] = (byte)bytes.Length;
        }
        else
        {
            BitUtil.VhBeShort.Set(currentBlock, upto, (short)(bytes.Length | 0x8000));
            upto += 2;
        }

        Array.Copy(bytes.Bytes, bytes.Offset, currentBlock, upto, bytes.Length);
        upto += bytes.Length;
        return pointer;
    }

    /// <summary>
    /// Input that transparently iterates over pages
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public sealed class PagedBytesDataInput : DataInput
    {
        private int currentBlockIndex;
        private int currentBlockUpto;
        private byte[] currentBlock;
        internal PagedBytesDataInput(PagedBytes pclass)
        {
            this.pclass = pclass;
            currentBlock = this.pclass.blocks[0];
        }

        public override PagedBytesDataInput Clone()
        {
            PagedBytesDataInput clone = this.pclass.GetDataInput();
            clone.Position = Position;
            return clone;
        }

        /// <summary>
        /// Seek to a position previously obtained from <see cref="Position"/>.
        /// </summary>
        public long Position
        {
            get => (long)currentBlockIndex * this.pclass.blockSize + currentBlockUpto;
            set
            {
                currentBlockIndex = (int)(value >> this.pclass.blockBits);
                currentBlock = this.pclass.blocks[currentBlockIndex];
                currentBlockUpto = (int)(value & this.pclass.blockMask);
            }
        }

        public override byte ReadByte()
        {
            if (currentBlockUpto == this.pclass.blockSize)
            {
                NextBlock();
            }

            return currentBlock[currentBlockUpto++];
        }

        public override void ReadBytes(byte[] b, int offset, int len)
        {
            if (Asserts.Enabled && !(b.Length >= offset + len))
                throw new InvalidOperationException("b.length>=offset+len");
            int offsetEnd = offset + len;
            while (true)
            {
                int blockLeft = this.pclass.blockSize - currentBlockUpto;
                int left = offsetEnd - offset;
                if (blockLeft < left)
                {
                    Array.Copy(currentBlock, currentBlockUpto, b, offset, blockLeft);
                    NextBlock();
                    offset += blockLeft;
                }
                else
                {
                    // Last block
                    Array.Copy(currentBlock, currentBlockUpto, b, offset, left);
                    currentBlockUpto += left;
                    break;
                }
            }
        }

        public override void SkipBytes(long numBytes)
        {
            if (numBytes < 0)
            {
                throw new ArgumentException("numBytes must be >= 0, got " + numBytes);
            }

            long skipTo = Position + numBytes;
            Position = skipTo;
        }

        private void NextBlock()
        {
            currentBlockIndex++;
            currentBlockUpto = 0;
            currentBlock = this.pclass.blocks[currentBlockIndex];
        }

        private readonly PagedBytes pclass;
    }

    /// <summary>
    /// Output that transparently spills to new pages as necessary
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public sealed class PagedBytesDataOutput : DataOutput
    {
        public override void WriteByte(byte b)
        {
            if (this.pclass.upto == this.pclass.blockSize)
            {
                if (this.pclass.currentBlock != null)
                {
                    this.pclass.AddBlock(this.pclass.currentBlock);
                }

                this.pclass.currentBlock = new byte[this.pclass.blockSize];
                this.pclass.upto = 0;
            }

            this.pclass.currentBlock[this.pclass.upto++] = b;
        }

        public override void WriteBytes(byte[] b, int offset, int length)
        {
            if (Asserts.Enabled && !(b.Length >= offset + length))
                throw new InvalidOperationException("b.length=" + b.Length + " offset=" + offset + " length=" + length);
            if (length == 0)
            {
                return;
            }

            if (this.pclass.upto == this.pclass.blockSize)
            {
                if (this.pclass.currentBlock != null)
                {
                    this.pclass.AddBlock(this.pclass.currentBlock);
                }

                this.pclass.currentBlock = new byte[this.pclass.blockSize];
                this.pclass.upto = 0;
            }

            int offsetEnd = offset + length;
            while (true)
            {
                int left = offsetEnd - offset;
                int blockLeft = this.pclass.blockSize - this.pclass.upto;
                if (blockLeft < left)
                {
                    Array.Copy(b, offset, this.pclass.currentBlock, this.pclass.upto, blockLeft);
                    this.pclass.AddBlock(this.pclass.currentBlock);
                    this.pclass.currentBlock = new byte[this.pclass.blockSize];
                    this.pclass.upto = 0;
                    offset += blockLeft;
                }
                else
                {
                    // Last block
                    Array.Copy(b, offset, this.pclass.currentBlock, this.pclass.upto, left);
                    this.pclass.upto += left;
                    break;
                }
            }
        }

        /// <summary>
        /// Return the current byte position.
        /// </summary>
        public long Position => this.pclass.Pointer;

        private readonly PagedBytes pclass;

        public PagedBytesDataOutput(PagedBytes pclass)
        {
            this.pclass = pclass;
        }
    }

    /// <summary>
    /// Returns a DataInput to read values from this PagedBytes instance.
    /// </summary>
    public PagedBytesDataInput GetDataInput()
    {
        if (!frozen)
        {
            throw new InvalidOperationException("must call freeze() before getDataInput");
        }

        return new PagedBytesDataInput(this);
    }

    /// <summary>
    /// Returns a DataOutput that you may use to write into this PagedBytes instance. If you do this,
    /// you should not call the other writing methods (eg, copy); results are undefined.
    /// </summary>
    public PagedBytesDataOutput GetDataOutput()
    {
        if (frozen)
        {
            throw new InvalidOperationException("cannot get DataOutput after freeze()");
        }

        return new PagedBytesDataOutput(this);
    }
}
