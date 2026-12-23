using static Lucene.Store.ByteBuffersDataOutput;
using Lucene.Store;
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
internal sealed class ReadWriteDataOutput : Lucene.Store.DataOutput, FSTReader
{
    private readonly ByteBuffersDataOutput dataOutput;
    private readonly int blockBits;
    private readonly int blockSize;
    private readonly int blockMask;
    private IList<Special.ByteBuffer> byteBuffers;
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
        if (Asserts.Enabled && !(byteBuffers.Stream().AllMatch(v=>v.HasArray)))
            throw new InvalidOperationException("byteBuffers.Stream().AllMatch(Special.ByteBuffer.HasArray())");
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
            return ((long)(nextBuffer) + 1) * this.pclass.blockSize + nextRead;
        }

        public override void SetPosition(long pos)
        {
            int bufferIndex = (int)((pos >> this.pclass.blockBits));
            if (nextBuffer != bufferIndex - 1)
            {
                nextBuffer = bufferIndex - 1;
                current = this.pclass.byteBuffers[bufferIndex].Array;
            }

            nextRead = (int)((pos & this.pclass.blockMask));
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

    public void WriteTo(Lucene.Store.DataOutput @out)
    {
        dataOutput.CopyTo(@out);
    }
}