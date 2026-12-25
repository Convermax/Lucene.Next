using Lucene.Store;
using static Lucene.Store.ByteBuffersDataOutput;

namespace Lucene.Util.Fst;

/// <summary>
/// An adapter class to use <see cref="ByteBuffersDataOutput"/> as a <see cref="IFSTReader"/>. It allows the FST
/// to be readable immediately after writing
/// </summary>
internal sealed class ReadWriteDataOutput : DataOutput, IFSTReader
{
    private readonly ByteBuffersDataOutput dataOutput;
    private readonly int blockBits;
    private readonly int blockSize;
    private readonly int blockMask;
    private IList<ByteBuffer> byteBuffers;
    // whether this DataOutput is already frozen
    private bool frozen;
    public ReadWriteDataOutput(int blockBits)
    {
        this.dataOutput = new ByteBuffersDataOutput(blockBits, blockBits, ALLOCATE_BB_ON_HEAP, NO_REUSE);
        this.blockBits = blockBits;
        this.blockSize = 1 << blockBits;
        this.blockMask = blockSize - 1;
    }

    public override void WriteByte(byte b)
    {
        if (Asserts.Enabled && !(frozen == false))
            throw new InvalidOperationException("frozen==false");
        dataOutput.WriteByte(b);
    }

    public override void WriteBytes(byte[] b, int offset, int length)
    {
        if (Asserts.Enabled && !(frozen == false))
            throw new InvalidOperationException("frozen==false");
        dataOutput.WriteBytes(b, offset, length);
    }

    public long RamBytesUsed()
    {
        return dataOutput.RamBytesUsed();
    }

    public void Freeze()
    {
        frozen = true;
        // this operation is costly, so we want to compute it once and cache
        this.byteBuffers = dataOutput.ToWritableBufferList();
        // ensure the ByteBuffer internal array is accessible. The call to toWritableBufferList() above
        // would ensure that it is accessible.
        if (Asserts.Enabled && !byteBuffers.Stream().AllMatch(v => v.HasArray))
            throw new InvalidOperationException("byteBuffers.Stream().AllMatch(ByteBuffer.HasArray())");
    }

    public FST.BytesReader GetReverseBytesReader()
    {
        // freeze() must be called first
        if (Asserts.Enabled && !(byteBuffers != null))
            throw new InvalidOperationException("byteBuffers!=null");
        if (byteBuffers.Count == 1)
        {
            // use a faster implementation for single-block case
            return new ReverseBytesReader(byteBuffers[0].Array);
        }

        return new AnonymousBytesReader(this);
    }

    private sealed class AnonymousBytesReader : FST.BytesReader
    {
        private byte[] current;
        private int nextBuffer = -1;
        private int nextRead;
        public override byte ReadByte()
        {
            if (nextRead == -1)
            {
                current = this.pclass.byteBuffers[nextBuffer--].Array;
                nextRead = this.pclass.blockSize - 1;
            }

            return current[nextRead--];
        }

        public override void SkipBytes(long count)
        {
            SetPosition(GetPosition() - count);
        }

        public override void ReadBytes(byte[] b, int offset, int len)
        {
            for (int i = 0; i < len; i++)
            {
                b[offset + i] = ReadByte();
            }
        }

        public override long GetPosition()
        {
            return ((long)nextBuffer + 1) * this.pclass.blockSize + nextRead;
        }

        public override void SetPosition(long pos)
        {
            int bufferIndex = (int)(pos >> this.pclass.blockBits);
            if (nextBuffer != bufferIndex - 1)
            {
                nextBuffer = bufferIndex - 1;
                current = this.pclass.byteBuffers[bufferIndex].Array;
            }

            nextRead = (int)(pos & this.pclass.blockMask);
            if (Asserts.Enabled && !(GetPosition() == pos))
                throw new InvalidOperationException("pos=" + pos + " getPos()=" + GetPosition());
        }

        private readonly ReadWriteDataOutput pclass;
        public AnonymousBytesReader(ReadWriteDataOutput pclass)
        {
            this.pclass = pclass;
            current = this.pclass.byteBuffers[0].Array;
        }
    }

    public void WriteTo(DataOutput @out)
    {
        dataOutput.CopyTo(@out);
    }
}
