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
public sealed class HeapPointWriter : PointWriter
{
    private readonly byte[] block;
    internal readonly int size;
    private readonly BKDConfig config;
    private readonly byte[] scratch;
    private readonly ArrayUtil.ByteArrayComparator dimComparator;
    // length is composed by the data dimensions plus the docID
    private readonly int dataDimsAndDocLength;
    private int nextWrite;
    private bool closed;
    private readonly HeapPointValue pointValue;
    public HeapPointWriter(BKDConfig config, int size)
    {
        this.config = config;
        this.block = new byte[config.BytesPerDoc() * size];
        this.size = size;
        this.dimComparator = ArrayUtil.GetUnsignedComparator(config.bytesPerDim);
        this.dataDimsAndDocLength = config.BytesPerDoc() - config.PackedIndexBytesLength();
        this.scratch = new byte[config.BytesPerDoc()];
        if (size > 0)
        {
            pointValue = new HeapPointValue(config, block);
        }
        else
        {
            // no values
            pointValue = null;
        }
    }

    /// <summary>
    /// Returns a reference, in <code>result</code>, to the byte[] slice holding this value
    /// </summary>
    public PointValue GetPackedValueSlice(int index)
    {
        if (Asserts.Enabled && !(index < nextWrite))
            throw new InvalidOperationException("nextWrite=" + (nextWrite) + " vs index=" + index);
        pointValue.SetOffset(index * config.BytesPerDoc());
        return pointValue;
    }

    public void Append(byte[] packedValue, int docID)
    {
        if (Asserts.Enabled && !(closed == false))
            throw new InvalidOperationException("point writer is already closed");
        if (Asserts.Enabled && !(packedValue.Length == config.PackedBytesLength()))
            throw new InvalidOperationException("[packedValue] must have length [" + config.PackedBytesLength() + "] but was [" + packedValue.Length + "]");
        if (Asserts.Enabled && !(nextWrite < size))
            throw new InvalidOperationException("nextWrite=" + (nextWrite + 1) + " vs size=" + size);
        int position = nextWrite * config.BytesPerDoc();
        Array.Copy(packedValue, 0, block, position, config.PackedBytesLength());
        BitUtil.VH_BE_INT.Set(block, position + config.PackedBytesLength(), docID);
        nextWrite++;
    }

    public void Append(PointValue pointValue)
    {
        if (Asserts.Enabled && !(closed == false))
            throw new InvalidOperationException("point writer is already closed");
        if (Asserts.Enabled && !(nextWrite < size))
            throw new InvalidOperationException("nextWrite=" + (nextWrite + 1) + " vs size=" + size);
        BytesRef packedValueDocID = pointValue.PackedValueDocIDBytes();
        if (Asserts.Enabled && !(packedValueDocID.length == config.BytesPerDoc()))
            throw new InvalidOperationException("[packedValue] must have length [" + (config.BytesPerDoc()) + "] but was [" + packedValueDocID.length + "]");
        int position = nextWrite * config.BytesPerDoc();
        Array.Copy(packedValueDocID.bytes, packedValueDocID.offset, block, position, config.BytesPerDoc());
        nextWrite++;
    }

    /// <summary>
    /// Swaps the point at point {@code i} with the point at position {@code j}
    /// </summary>
    internal void Swap(int i, int j)
    {
        int indexI = i * config.BytesPerDoc();
        int indexJ = j * config.BytesPerDoc();
        // scratch1 = values[i]
        Array.Copy(block, indexI, scratch, 0, config.BytesPerDoc());
        // values[i] = values[j]
        Array.Copy(block, indexJ, block, indexI, config.BytesPerDoc());
        // values[j] = scratch1
        Array.Copy(scratch, 0, block, indexJ, config.BytesPerDoc());
    }

    /// <summary>
    /// Return the byte at position {@code k} of the point at position {@code i}
    /// </summary>
    internal int ByteAt(int i, int k)
    {
        return block[i * config.BytesPerDoc() + k] & 0xff;
    }

    /// <summary>
    /// Copy the dimension {@code dim} of the point at position {@code i} in the provided {@code bytes}
    /// at the given offset
    /// </summary>
    internal void CopyDim(int i, int dim, byte[] bytes, int offset)
    {
        Array.Copy(block, i * config.BytesPerDoc() + dim, bytes, offset, config.bytesPerDim);
    }

    /// <summary>
    /// Copy the data dimensions and doc value of the point at position {@code i} in the provided
    /// {@code bytes} at the given offset
    /// </summary>
    internal void CopyDataDimsAndDoc(int i, byte[] bytes, int offset)
    {
        Array.Copy(block, i * config.BytesPerDoc() + config.PackedIndexBytesLength(), bytes, offset, dataDimsAndDocLength);
    }

    /// <summary>
    /// Compares the dimension {@code dim} value of the point at position {@code i} with the point at
    /// position {@code j}
    /// </summary>
    internal int CompareDim(int i, int j, int dim)
    {
        int iOffset = i * config.BytesPerDoc() + dim;
        int jOffset = j * config.BytesPerDoc() + dim;
        return CompareDim(block, iOffset, block, jOffset);
    }

    /// <summary>
    /// Compares the dimension {@code dim} value of the point at position {@code j} with the provided
    /// value
    /// </summary>
    internal int CompareDim(int j, byte[] dimValue, int offset, int dim)
    {
        int jOffset = j * config.BytesPerDoc() + dim;
        return CompareDim(dimValue, offset, block, jOffset);
    }

    private int CompareDim(byte[] blockI, int offsetI, byte[] blockJ, int offsetJ)
    {
        return dimComparator(blockI, offsetI, blockJ, offsetJ);
    }

    /// <summary>
    /// Compares the data dimensions and doc values of the point at position {@code i} with the point
    /// at position {@code j}
    /// </summary>
    internal int CompareDataDimsAndDoc(int i, int j)
    {
        int iOffset = i * config.BytesPerDoc() + config.PackedIndexBytesLength();
        int jOffset = j * config.BytesPerDoc() + config.PackedIndexBytesLength();
        return CompareDataDimsAndDoc(block, iOffset, block, jOffset);
    }

    /// <summary>
    /// Compares the data dimensions and doc values of the point at position {@code j} with the
    /// provided value
    /// </summary>
    internal int CompareDataDimsAndDoc(int j, byte[] dataDimsAndDocs, int offset)
    {
        int jOffset = j * config.BytesPerDoc() + config.PackedIndexBytesLength();
        return CompareDataDimsAndDoc(dataDimsAndDocs, offset, block, jOffset);
    }

    private int CompareDataDimsAndDoc(byte[] blockI, int offsetI, byte[] blockJ, int offsetJ)
    {
        return DummyArrays.CompareUnsigned(blockI, offsetI, offsetI + dataDimsAndDocLength, blockJ, offsetJ, offsetJ + dataDimsAndDocLength);
    }

    /// <summary>
    /// Computes the cardinality of the points between {@code from} tp {@code to}
    /// </summary>
    public int ComputeCardinality(int from, int to, int[] commonPrefixLengths)
    {
        int leafCardinality = 1;
        for (int i = from + 1; i < to; i++)
        {
            int pointOffset = (i - 1) * config.BytesPerDoc();
            int nextPointOffset = pointOffset + config.BytesPerDoc();
            for (int dim = 0; dim < config.numDims; dim++)
            {
                int start = dim * config.bytesPerDim + commonPrefixLengths[dim];
                int end = dim * config.bytesPerDim + config.bytesPerDim;
                if (DummyArrays.Mismatch(block, nextPointOffset + start, nextPointOffset + end, block, pointOffset + start, pointOffset + end) != -1)
                {
                    leafCardinality++;
                    break;
                }
            }
        }

        return leafCardinality;
    }

    public long Count()
    {
        return nextWrite;
    }

    public PointReader GetReader(long start, long length)
    {
        if (Asserts.Enabled && !(closed))
            throw new InvalidOperationException("point writer is still open and trying to get a reader");
        if (Asserts.Enabled && !(start + length <= size))
            throw new InvalidOperationException("start=" + start + " length=" + length + " docIDs.length=" + size);
        if (Asserts.Enabled && !(start + length <= nextWrite))
            throw new InvalidOperationException("start=" + start + " length=" + length + " nextWrite=" + nextWrite);
        return new HeapPointReader(this.GetPackedValueSlice, (int)(start), checked((int)(start + length)));
    }

    public void Dispose()
    {
        closed = true;
    }

    public void Destroy()
    {
    }

    public override string ToString()
    {
        return "HeapPointWriter(count=" + nextWrite + " size=" + size + ")";
    }

    /// <summary>
    /// Reusable implementation for a point value on-heap
    /// </summary>
    private class HeapPointValue : PointValue
    {
        private readonly BytesRef packedValue;
        private readonly BytesRef packedValueDocID;
        private readonly int packedValueLength;
        internal HeapPointValue(BKDConfig config, byte[] value)
        {
            this.packedValueLength = config.PackedBytesLength();
            this.packedValue = new BytesRef(value, 0, packedValueLength);
            this.packedValueDocID = new BytesRef(value, 0, config.BytesPerDoc());
        }

        /// <summary>
        /// Sets a new value by changing the offset.
        /// </summary>
        internal virtual void SetOffset(int offset)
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