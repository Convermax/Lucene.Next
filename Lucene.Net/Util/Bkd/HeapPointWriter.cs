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
        this.block = new byte[config.bytesPerDoc * size];
        this.size = size;
        this.dimComparator = ArrayUtil.GetUnsignedComparator(config.bytesPerDim);
        this.dataDimsAndDocLength = config.bytesPerDoc - config.packedIndexBytesLength;
        this.scratch = new byte[config.bytesPerDoc];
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
        pointValue.SetOffset(index * config.bytesPerDoc);
        return pointValue;
    }

    public void Append(byte[] packedValue, int docID)
    {
        int position = nextWrite * config.bytesPerDoc;
        Array.Copy(packedValue, 0, block, position, config.packedBytesLength);
        BitUtil.VH_BE_INT.Set(block, position + config.packedBytesLength, docID);
        nextWrite++;
    }

    public void Append(PointValue pointValue)
    {
        BytesRef packedValueDocID = pointValue.PackedValueDocIDBytes();
        int position = nextWrite * config.bytesPerDoc;
        Array.Copy(packedValueDocID.bytes, packedValueDocID.offset, block, position, config.bytesPerDoc);
        nextWrite++;
    }

    /// <summary>
    /// Swaps the point at point {@code i} with the point at position {@code j}
    /// </summary>
    internal void Swap(int i, int j)
    {
        int indexI = i * config.bytesPerDoc;
        int indexJ = j * config.bytesPerDoc;
        // scratch1 = values[i]
        Array.Copy(block, indexI, scratch, 0, config.bytesPerDoc);
        // values[i] = values[j]
        Array.Copy(block, indexJ, block, indexI, config.bytesPerDoc);
        // values[j] = scratch1
        Array.Copy(scratch, 0, block, indexJ, config.bytesPerDoc);
    }

    /// <summary>
    /// Return the byte at position {@code k} of the point at position {@code i}
    /// </summary>
    internal int ByteAt(int i, int k)
    {
        return block[i * config.bytesPerDoc + k] & 0xff;
    }

    /// <summary>
    /// Copy the dimension {@code dim} of the point at position {@code i} in the provided {@code bytes}
    /// at the given offset
    /// </summary>
    internal void CopyDim(int i, int dim, byte[] bytes, int offset)
    {
        Array.Copy(block, i * config.bytesPerDoc + dim, bytes, offset, config.bytesPerDim);
    }

    /// <summary>
    /// Copy the data dimensions and doc value of the point at position {@code i} in the provided
    /// {@code bytes} at the given offset
    /// </summary>
    internal void CopyDataDimsAndDoc(int i, byte[] bytes, int offset)
    {
        Array.Copy(block, i * config.bytesPerDoc + config.packedIndexBytesLength, bytes, offset, dataDimsAndDocLength);
    }

    /// <summary>
    /// Compares the dimension {@code dim} value of the point at position {@code i} with the point at
    /// position {@code j}
    /// </summary>
    internal int CompareDim(int i, int j, int dim)
    {
        int iOffset = i * config.bytesPerDoc + dim;
        int jOffset = j * config.bytesPerDoc + dim;
        return CompareDim(block, iOffset, block, jOffset);
    }

    /// <summary>
    /// Compares the dimension {@code dim} value of the point at position {@code j} with the provided
    /// value
    /// </summary>
    internal int CompareDim(int j, byte[] dimValue, int offset, int dim)
    {
        int jOffset = j * config.bytesPerDoc + dim;
        return CompareDim(dimValue, offset, block, jOffset);
    }

    private int CompareDim(byte[] blockI, int offsetI, byte[] blockJ, int offsetJ)
    {
        return dimComparator.Compare(blockI, offsetI, blockJ, offsetJ);
    }

    /// <summary>
    /// Compares the data dimensions and doc values of the point at position {@code i} with the point
    /// at position {@code j}
    /// </summary>
    internal int CompareDataDimsAndDoc(int i, int j)
    {
        int iOffset = i * config.bytesPerDoc + config.packedIndexBytesLength;
        int jOffset = j * config.bytesPerDoc + config.packedIndexBytesLength;
        return CompareDataDimsAndDoc(block, iOffset, block, jOffset);
    }

    /// <summary>
    /// Compares the data dimensions and doc values of the point at position {@code j} with the
    /// provided value
    /// </summary>
    internal int CompareDataDimsAndDoc(int j, byte[] dataDimsAndDocs, int offset)
    {
        int jOffset = j * config.bytesPerDoc + config.packedIndexBytesLength;
        return CompareDataDimsAndDoc(dataDimsAndDocs, offset, block, jOffset);
    }

    private int CompareDataDimsAndDoc(byte[] blockI, int offsetI, byte[] blockJ, int offsetJ)
    {
        return Arrays.CompareUnsigned(blockI, offsetI, offsetI + dataDimsAndDocLength, blockJ, offsetJ, offsetJ + dataDimsAndDocLength);
    }

    /// <summary>
    /// Computes the cardinality of the points between {@code from} tp {@code to}
    /// </summary>
    public int ComputeCardinality(int from, int to, int[] commonPrefixLengths)
    {
        int leafCardinality = 1;
        for (int i = from + 1; i < to; i++)
        {
            int pointOffset = (i - 1) * config.bytesPerDoc;
            int nextPointOffset = pointOffset + config.bytesPerDoc;
            for (int dim = 0; dim < config.numDims; dim++)
            {
                int start = dim * config.bytesPerDim + commonPrefixLengths[dim];
                int end = dim * config.bytesPerDim + config.bytesPerDim;
                if (Arrays.Mismatch(block, nextPointOffset + start, nextPointOffset + end, block, pointOffset + start, pointOffset + end) != -1)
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
        return new HeapPointReader(this.GetPackedValueSlice(), (int)(start), Math.ToIntExact(start + length));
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
            this.packedValueLength = config.packedBytesLength;
            this.packedValue = new BytesRef(value, 0, packedValueLength);
            this.packedValueDocID = new BytesRef(value, 0, config.bytesPerDoc);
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