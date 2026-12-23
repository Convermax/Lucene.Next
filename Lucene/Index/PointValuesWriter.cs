using Lucene.Codecs;
using Lucene.Document.Column;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Bkd;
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

namespace Lucene.Index;
internal class PointValuesWriter
{
    private readonly FieldInfo fieldInfo;
    private readonly PagedBytes bytes;
    private readonly Lucene.Store.DataOutput bytesOut;
    private readonly Counter iwBytesUsed;
    private readonly SharedIndexingScratch sharedScratch;
    private int[] docIDs;
    private int numPoints;
    private int numDocs;
    private int lastDocID = -1;
    private readonly int packedBytesLength;
    private static readonly int POINTS_BUFFER_INT_VALUES = SharedIndexingScratch.BYTES_SCRATCH_SIZE / sizeof(int);
    private static readonly int POINTS_BUFFER_LONG_VALUES = SharedIndexingScratch.BYTES_SCRATCH_SIZE / sizeof(long);
    static PointValuesWriter()
    {
        // If Lucene ever supports packed points > BYTES_SCRATCH_SIZE either the buffer needs to be
        // increased or a fallback indexing code-path bypassing the buffer needs to be added.
        if (Asserts.Enabled && !(SharedIndexingScratch.BYTES_SCRATCH_SIZE >= PointValues.MAX_NUM_BYTES * BKDConfig.MAX_DIMS))
            throw new InvalidOperationException("BYTES_SCRATCH_SIZE=" + SharedIndexingScratch.BYTES_SCRATCH_SIZE + " must be >= MAX_NUM_BYTES * MAX_DIMS=" + (PointValues.MAX_NUM_BYTES * BKDConfig.MAX_DIMS));
    }

    internal PointValuesWriter(Counter bytesUsed, FieldInfo fieldInfo, SharedIndexingScratch sharedScratch)
    {
        this.fieldInfo = fieldInfo;
        this.iwBytesUsed = bytesUsed;
        this.sharedScratch = sharedScratch;
        this.bytes = new PagedBytes(12);
        bytesOut = bytes.GetDataOutput();
        docIDs = new int[16];
        iwBytesUsed.AddAndGet(16 * sizeof(int));
        packedBytesLength = fieldInfo.GetPointDimensionCount() * fieldInfo.GetPointNumBytes();
    }

    // TODO: if exactly the same value is added to exactly the same doc, should we dedup?
    public virtual void AddPackedValue(int docID, BytesRef value)
    {
        if (value == null)
        {
            throw new ArgumentException("field=" + fieldInfo.name + ": point value must not be null");
        }

        if (value.length != packedBytesLength)
        {
            throw new ArgumentException("field=" + fieldInfo.name + ": this field's value has length=" + value.length + " but should be " + (fieldInfo.GetPointDimensionCount() * fieldInfo.GetPointNumBytes()));
        }

        if (docIDs.Length == numPoints)
        {
            docIDs = ArrayUtil.Grow(docIDs, numPoints + 1);
            iwBytesUsed.AddAndGet((docIDs.Length - numPoints) * (long)(sizeof(int)));
        }

        long bytesRamBytesUsedBefore = bytes.RamBytesUsed();
        bytesOut.WriteBytes(value.bytes, value.offset, value.length);
        iwBytesUsed.AddAndGet(bytes.RamBytesUsed() - bytesRamBytesUsedBefore);
        docIDs[numPoints] = docID;
        if (docID != lastDocID)
        {
            numDocs++;
            lastDocID = docID;
        }

        numPoints++;
    }

    internal virtual void AddDense1DIntValues(int firstDocID, LongValuesCursor cursor)
    {
        Validate1DPacked(sizeof(int));
        int size = cursor.Size();
        if (size == 0)
        {
            return;
        }

        long ramBefore = ReserveDenseRange(firstDocID, size);
        byte[] buffer = sharedScratch.BytesScratch();
        int remaining = size;
        while (remaining > 0)
        {
            int chunk = Math.Min(POINTS_BUFFER_INT_VALUES, remaining);
            cursor.FillIntPoints(buffer, 0, chunk);
            bytesOut.WriteBytes(buffer, 0, chunk * sizeof(int));
            remaining -= chunk;
        }

        CommitDenseRange(firstDocID, size, ramBefore);
    }

    internal virtual void AddDense1DLongValues(int firstDocID, LongValuesCursor cursor)
    {
        Validate1DPacked(sizeof(long));
        int size = cursor.Size();
        if (size == 0)
        {
            return;
        }

        long ramBefore = ReserveDenseRange(firstDocID, size);
        byte[] buffer = sharedScratch.BytesScratch();
        int remaining = size;
        while (remaining > 0)
        {
            int chunk = Math.Min(POINTS_BUFFER_LONG_VALUES, remaining);
            cursor.FillLongPoints(buffer, 0, chunk);
            bytesOut.WriteBytes(buffer, 0, chunk * sizeof(long));
            remaining -= chunk;
        }

        CommitDenseRange(firstDocID, size, ramBefore);
    }

    internal virtual void AddDenseNDValues(int firstDocID, BytesRefValuesCursor cursor)
    {
        int size = cursor.Size();
        if (size == 0)
        {
            return;
        }

        long ramBefore = ReserveDenseRange(firstDocID, size);
        int width = packedBytesLength;
        int perChunk = SharedIndexingScratch.BYTES_SCRATCH_SIZE / width;
        byte[] buffer = sharedScratch.BytesScratch();
        int remaining = size;
        while (remaining > 0)
        {
            int chunk = Math.Min(perChunk, remaining);
            cursor.FillPackedPoints(buffer, 0, chunk, width);
            bytesOut.WriteBytes(buffer, 0, chunk * width);
            remaining -= chunk;
        }

        CommitDenseRange(firstDocID, size, ramBefore);
    }

    private void Validate1DPacked(int byteWidth)
    {
        if (fieldInfo.GetPointDimensionCount() != 1 || fieldInfo.GetPointNumBytes() != byteWidth)
        {
            throw new ArgumentException("field=" + fieldInfo.name + ": 1D dense path requires pointDimensionCount=1 and pointNumBytes=" + byteWidth + ", got pointDimensionCount=" + fieldInfo.GetPointDimensionCount() + " pointNumBytes=" + fieldInfo.GetPointNumBytes());
        }
    }

    private long ReserveDenseRange(int firstDocID, int size)
    {
        if (Asserts.Enabled && !(firstDocID > lastDocID))
            throw new InvalidOperationException("firstDocID=" + firstDocID + " must be > lastDocID=" + lastDocID);
        int oldLength = docIDs.Length;
        if (oldLength < numPoints + size)
        {
            docIDs = ArrayUtil.Grow(docIDs, numPoints + size);
            iwBytesUsed.AddAndGet((docIDs.Length - oldLength) * (long)(sizeof(int)));
        }

        for (int i = 0; i < size; i++)
        {
            docIDs[numPoints + i] = firstDocID + i;
        }

        return bytes.RamBytesUsed();
    }

    private void CommitDenseRange(int firstDocID, int size, long ramBefore)
    {
        iwBytesUsed.AddAndGet(bytes.RamBytesUsed() - ramBefore);
        numDocs += size;
        lastDocID = firstDocID + size - 1;
        numPoints += size;
    }

    /// <summary>
    /// Get number of buffered documents
    /// </summary>
    /// <returns>number of buffered documents</returns>
    public virtual int GetNumDocs()
    {
        return numDocs;
    }

    public virtual void Flush(SegmentWriteState state, Lucene.Index.Sorter.DocMap sortMap, PointsWriter writer)
    {
        PagedBytes.Reader bytesReader = bytes.Freeze(false);
        MutablePointTree points = new AnonymousMutablePointTree(this, bytesReader);
        PointValues.PointTree values;
        if (sortMap == null)
        {
            values = points;
        }
        else
        {
            values = new MutableSortingPointValues(points, sortMap);
        }

        PointsReader reader = new AnonymousPointsReader(this, values);
        writer.WriteField(fieldInfo, reader);
    }

    private sealed class AnonymousMutablePointTree : MutablePointTree
    {
        internal readonly int[] ords;
        internal int[] temp;
        public AnonymousMutablePointTree(PointValuesWriter pclass, PagedBytes.Reader bytesReader)
        {
            this.pclass = pclass;
            this.bytesReader = bytesReader;
            ords = new int[this.pclass.numPoints];
            for (int i = 0; i < this.pclass.numPoints; ++i)
            {
                ords[i] = i;
            }
        }

        public override long Size()
        {
            return this.pclass.numPoints;
        }

        public override void VisitDocValues(PointValues.IntersectVisitor visitor)
        {
            BytesRef scratch = new BytesRef();
            byte[] packedValue = new byte[this.pclass.packedBytesLength];
            for (int i = 0; i < this.pclass.numPoints; i++)
            {
                GetValue(i, scratch);
                if (Asserts.Enabled && !(scratch.length == packedValue.Length))
                    throw new InvalidOperationException("scratch.length==packedValue.length");
                Array.Copy(scratch.bytes, scratch.offset, packedValue, 0, this.pclass.packedBytesLength);
                visitor.Visit(GetDocID(i), packedValue);
            }
        }

        public override void Swap(int i, int j)
        {
            int tmp = ords[i];
            ords[i] = ords[j];
            ords[j] = tmp;
        }

        public override int GetDocID(int i)
        {
            return this.pclass.docIDs[ords[i]];
        }

        public override void GetValue(int i, BytesRef packedValue)
        {
            long offset = (long)(this.pclass.packedBytesLength) * ords[i];
            bytesReader.FillSlice(packedValue, offset, this.pclass.packedBytesLength);
        }

        public override byte GetByteAt(int i, int k)
        {
            long offset = (long)(this.pclass.packedBytesLength) * ords[i] + k;
            return bytesReader.GetByte(offset);
        }

        public override void Save(int i, int j)
        {
            if (temp == null)
            {
                temp = new int[ords.Length];
            }

            temp[j] = ords[i];
        }

        public override void Restore(int i, int j)
        {
            if (temp != null)
            {
                Array.Copy(temp, i, ords, i, j - i);
            }
        }

        private readonly PointValuesWriter pclass;
        private readonly PagedBytes.Reader bytesReader;
    }

    private sealed class AnonymousPointValues : PointValues
    {
        private PointTree values;

        public AnonymousPointValues(PointTree values)
        {
            this.values = values;
        }

        public override Lucene.Index.PointValues.PointTree GetPointTree()
        {
            return values;
        }

        public override byte[] GetMinPackedValue()
        {
            throw new NotSupportedException();
        }

        public override byte[] GetMaxPackedValue()
        {
            throw new NotSupportedException();
        }

        public override int GetNumDimensions()
        {
            throw new NotSupportedException();
        }

        public override int GetNumIndexDimensions()
        {
            throw new NotSupportedException();
        }

        public override int GetBytesPerDimension()
        {
            throw new NotSupportedException();
        }

        public override long Size()
        {
            throw new NotSupportedException();
        }

        public override int GetDocCount()
        {
            throw new NotSupportedException();
        }
    }

    private sealed class AnonymousPointsReader : PointsReader
    {
        public override PointValues GetValues(string fieldName)
        {
            if (fieldName.Equals(this.pclass.fieldInfo.name) == false)
            {
                throw new ArgumentException("fieldName must be the same");
            }

            return new AnonymousPointValues(values);
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            throw new NotSupportedException();
        }

        public override void Dispose()
        {
        }

        private readonly PointValuesWriter pclass;
        private readonly PointValues.PointTree values;

        public AnonymousPointsReader(PointValuesWriter pclass, PointValues.PointTree values)
        {
            this.pclass = pclass;
            this.values = values;
        }
    }

    internal sealed class MutableSortingPointValues : MutablePointTree
    {
        private readonly MutablePointTree @in;
        private readonly Lucene.Index.Sorter.DocMap docMap;
        public MutableSortingPointValues(MutablePointTree @in, Lucene.Index.Sorter.DocMap docMap)
        {
            this.@in = @in;
            this.docMap = docMap;
        }

        public override long Size()
        {
            return @in.Size();
        }

        public override void VisitDocValues(PointValues.IntersectVisitor visitor)
        {
            @in.VisitDocValues(new AnonymousLuceneIndexPointValuesIntersectVisitor(this, visitor));
        }

        private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor : PointValues.IntersectVisitor
        {
            private MutableSortingPointValues pclass;
            private PointValues.IntersectVisitor visitor;

            public AnonymousLuceneIndexPointValuesIntersectVisitor(MutableSortingPointValues pclass, PointValues.IntersectVisitor visitor)
            {
                this.pclass = pclass;
                this.visitor = visitor;
            }

            public override void Visit(int docID)
            {
                visitor.Visit(this.pclass.docMap.OldToNew(docID));
            }

            public override void Visit(int docID, byte[] packedValue)
            {
                visitor.Visit(this.pclass.docMap.OldToNew(docID), packedValue);
            }

            public override PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
            {
                return visitor.Compare(minPackedValue, maxPackedValue);
            }
        }

        public override void GetValue(int i, BytesRef packedValue)
        {
            @in.GetValue(i, packedValue);
        }

        public override byte GetByteAt(int i, int k)
        {
            return @in.GetByteAt(i, k);
        }

        public override int GetDocID(int i)
        {
            return docMap.OldToNew(@in.GetDocID(i));
        }

        public override void Swap(int i, int j)
        {
            @in.Swap(i, j);
        }

        public override void Save(int i, int j)
        {
            @in.Save(i, j);
        }

        public override void Restore(int i, int j)
        {
            @in.Restore(i, j);
        }
    }
}
