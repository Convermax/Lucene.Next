using Lucene.Store;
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
public sealed class BKDRadixSelector
{
    // size of the histogram
    private static readonly int HISTOGRAM_SIZE = 256;
    // size of the online buffer: 8 KB
    private static readonly int MAX_SIZE_OFFLINE_BUFFER = 1024 * 8;
    // histogram array
    private readonly long[] histogram;
    // number of bytes to be sorted: config.bytesPerDim() + sizeof(int)
    private readonly int bytesSorted;
    // flag to when we are moving to sort on heap
    private readonly int maxPointsSortInHeap;
    // reusable buffer
    private readonly byte[] offlineBuffer;
    // holder for partition points
    private readonly int[] partitionBucket;
    // scratch array to hold temporary data
    private readonly byte[] scratch;
    // Directory to create new Offline writer
    private readonly Lucene.Store.Directory tempDir;
    // prefix for temp files
    private readonly string tempFileNamePrefix;
    // BKD tree configuration
    private readonly BKDConfig config;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public BKDRadixSelector(BKDConfig config, int maxPointsSortInHeap, Lucene.Store.Directory tempDir, string tempFileNamePrefix)
    {
        this.config = config;
        this.maxPointsSortInHeap = maxPointsSortInHeap;
        this.tempDir = tempDir;
        this.tempFileNamePrefix = tempFileNamePrefix;
        // Selection and sorting is done in a given dimension. In case the value of the dimension are
        // equal
        // between two points we tie break first using the data-only dimensions and if those are still
        // equal
        // we tie-break on the docID. Here we account for all bytes used in the process.
        this.bytesSorted = config.bytesPerDim + (config.numDims - config.numIndexDims) * config.bytesPerDim + sizeof(int);
        int numberOfPointsOffline = MAX_SIZE_OFFLINE_BUFFER / config.BytesPerDoc();
        this.offlineBuffer = new byte[numberOfPointsOffline * config.BytesPerDoc()];
        this.partitionBucket = new int[bytesSorted];
        this.histogram = new long[HISTOGRAM_SIZE];
        this.scratch = new byte[bytesSorted];
    }

    /// <summary>
    /// It uses the provided {@code points} from the given {@code from} to the given {@code to} to
    /// populate the {@code partitionSlices} array holder (length &gt; 1) with two path slices so the
    /// path slice at position 0 contains {@code partition - from} points where the value of the {@code
    /// dim} is lower or equal to the {@code to -from} points on the slice at position 1.
    /// 
    /// <p>The {@code dimCommonPrefix} provides a hint for the length of the common prefix length for
    /// the {@code dim} where are partitioning the points.
    /// 
    /// <p>It return the value of the {@code dim} at the partition point.
    /// 
    /// <p>If the provided {@code points} is wrapping an {@link OfflinePointWriter}, the writer is
    /// destroyed in the process to save disk space.
    /// </summary>
    public byte[] Select(PathSlice points, PathSlice[] partitionSlices, long from, long to, long partitionPoint, int dim, int dimCommonPrefix)
    {
        CheckArgs(from, to, partitionPoint);
        if (Asserts.Enabled && !(partitionSlices.Length > 1))
            throw new InvalidOperationException("[partition alices] must be > 1, got " + partitionSlices.Length);
        // If we are on heap then we just select on heap
        if (points.writer is HeapPointWriter hpw)
        {
            byte[] partition = HeapRadixSelect(hpw, dim, checked((int)from), checked((int)to), checked((int)partitionPoint), dimCommonPrefix);
            partitionSlices[0] = new PathSlice(points.writer, from, partitionPoint - from);
            partitionSlices[1] = new PathSlice(points.writer, partitionPoint, to - partitionPoint);
            return partition;
        }

        OfflinePointWriter offlinePointWriter = (OfflinePointWriter)(points.writer);
        using (PointWriter left = GetPointWriter(partitionPoint - from, "left" + dim))
        using (PointWriter right = GetPointWriter(to - partitionPoint, "right" + dim))
        {
            partitionSlices[0] = new PathSlice(left, 0, partitionPoint - from);
            partitionSlices[1] = new PathSlice(right, 0, to - partitionPoint);
            return BuildHistogramAndPartition(offlinePointWriter, left, right, from, to, partitionPoint, 0, dimCommonPrefix, dim);
        }
    }

    internal void CheckArgs(long from, long to, long partitionPoint)
    {
        if (partitionPoint < from)
        {
            throw new ArgumentException("partitionPoint must be >= from");
        }

        if (partitionPoint >= to)
        {
            throw new ArgumentException("partitionPoint must be < to");
        }
    }

    private int FindCommonPrefixAndHistogram(OfflinePointWriter points, long from, long to, int dim, int dimCommonPrefix)
    {
        // find common prefix
        int commonPrefixPosition = bytesSorted;
        int offset = dim * config.bytesPerDim;
        using (OfflinePointReader reader = points.GetReader(from, to - from, offlineBuffer))
        {
            if (Asserts.Enabled && !(commonPrefixPosition > dimCommonPrefix))
                throw new InvalidOperationException("commonPrefixPosition>dimCommonPrefix");
            reader.Next();
            PointValue pointValue = reader.PointValue();
            BytesRef packedValueDocID = pointValue.PackedValueDocIDBytes();
            // copy dimension
            Array.Copy(packedValueDocID.bytes, packedValueDocID.offset + offset, scratch, 0, config.bytesPerDim);
            // copy data dimensions and docID
            Array.Copy(packedValueDocID.bytes, packedValueDocID.offset + config.PackedIndexBytesLength(), scratch, config.bytesPerDim, (config.numDims - config.numIndexDims) * config.bytesPerDim + sizeof(int));
            for (long i = from + 1; i < to; i++)
            {
                reader.Next();
                pointValue = reader.PointValue();
                if (commonPrefixPosition == dimCommonPrefix)
                {
                    histogram[GetBucket(offset, commonPrefixPosition, pointValue)]++;
                    // we do not need to check for common prefix anymore,
                    // just finish the histogram and break
                    for (long j = i + 1; j < to; j++)
                    {
                        reader.Next();
                        pointValue = reader.PointValue();
                        histogram[GetBucket(offset, commonPrefixPosition, pointValue)]++;
                    }

                    break;
                }
                else
                {
                    // Check common prefix and adjust histogram
                    int startIndex = Math.Min(dimCommonPrefix, config.bytesPerDim);
                    int endIndex = Math.Min(commonPrefixPosition, config.bytesPerDim);
                    packedValueDocID = pointValue.PackedValueDocIDBytes();
                    int j = DummyArrays.Mismatch(scratch, startIndex, endIndex, packedValueDocID.bytes, packedValueDocID.offset + offset + startIndex, packedValueDocID.offset + offset + endIndex);
                    if (j == -1)
                    {
                        if (commonPrefixPosition > config.bytesPerDim)
                        {
                            // Tie-break on data dimensions + docID
                            int startTieBreak = config.PackedIndexBytesLength();
                            int endTieBreak = startTieBreak + commonPrefixPosition - config.bytesPerDim;
                            int k = DummyArrays.Mismatch(scratch, config.bytesPerDim, commonPrefixPosition, packedValueDocID.bytes, packedValueDocID.offset + startTieBreak, packedValueDocID.offset + endTieBreak);
                            if (k != -1)
                            {
                                commonPrefixPosition = config.bytesPerDim + k;
                                DummyArrays.Fill(histogram, 0);
                                histogram[scratch[commonPrefixPosition] & 0xff] = i - from;
                            }
                        }
                    }
                    else
                    {
                        commonPrefixPosition = dimCommonPrefix + j;
                        DummyArrays.Fill(histogram, 0);
                        histogram[scratch[commonPrefixPosition] & 0xff] = i - from;
                    }

                    if (commonPrefixPosition != bytesSorted)
                    {
                        histogram[GetBucket(offset, commonPrefixPosition, pointValue)]++;
                    }
                }
            }
        }

        // Build partition buckets up to commonPrefix
        for (int i = 0; i < commonPrefixPosition; i++)
        {
            partitionBucket[i] = scratch[i] & 0xff;
        }

        return commonPrefixPosition;
    }

    private int GetBucket(int offset, int commonPrefixPosition, PointValue pointValue)
    {
        int bucket;
        if (commonPrefixPosition < config.bytesPerDim)
        {
            BytesRef packedValue = pointValue.PackedValue();
            bucket = packedValue.bytes[packedValue.offset + offset + commonPrefixPosition] & 0xff;
        }
        else
        {
            BytesRef packedValueDocID = pointValue.PackedValueDocIDBytes();
            bucket = packedValueDocID.bytes[packedValueDocID.offset + config.PackedIndexBytesLength() + commonPrefixPosition - config.bytesPerDim] & 0xff;
        }

        return bucket;
    }

    private byte[] BuildHistogramAndPartition(OfflinePointWriter points, PointWriter left, PointWriter right, long from, long to, long partitionPoint, int iteration, int baseCommonPrefix, int dim)
    {
        // Find common prefix from baseCommonPrefix and build histogram
        int commonPrefix = FindCommonPrefixAndHistogram(points, from, to, dim, baseCommonPrefix);
        // If all equals we just partition the points
        if (commonPrefix == bytesSorted)
        {
            OfflinePartition(points, left, right, null, from, to, dim, commonPrefix - 1, partitionPoint);
            return PartitionPointFromCommonPrefix();
        }

        long leftCount = 0;
        long rightCount = 0;
        // Count left points and record the partition point
        for (int i = 0; i < HISTOGRAM_SIZE; i++)
        {
            long size = histogram[i];
            if (leftCount + size > partitionPoint - from)
            {
                partitionBucket[commonPrefix] = i;
                break;
            }

            leftCount += size;
        }

        // Count right points
        for (int i = partitionBucket[commonPrefix] + 1; i < HISTOGRAM_SIZE; i++)
        {
            rightCount += histogram[i];
        }

        long delta = histogram[partitionBucket[commonPrefix]];
        if (Asserts.Enabled && !(leftCount + rightCount + delta == to - from))
            throw new InvalidOperationException((leftCount + rightCount + delta) + " / " + (to - from));
        // Special case when points are equal except last byte, we can just tie-break
        if (commonPrefix == bytesSorted - 1)
        {
            long tieBreakCount = (partitionPoint - from - leftCount);
            OfflinePartition(points, left, right, null, from, to, dim, commonPrefix, tieBreakCount);
            return PartitionPointFromCommonPrefix();
        }

        // Create the delta points writer
        PointWriter deltaPoints;
        using (PointWriter tempDeltaPoints = GetDeltaPointWriter(left, right, delta, iteration))
        {
            // Divide the points. This actually destroys the current writer
            OfflinePartition(points, left, right, tempDeltaPoints, from, to, dim, commonPrefix, 0);
            deltaPoints = tempDeltaPoints;
        }

        long newPartitionPoint = partitionPoint - from - leftCount;
        if (deltaPoints is HeapPointWriter hpw)
        {
            return HeapPartition(hpw, left, right, dim, 0, (int)(deltaPoints.Count()), checked((int)newPartitionPoint), ++commonPrefix);
        }
        else
        {
            return BuildHistogramAndPartition((OfflinePointWriter)(deltaPoints), left, right, 0, deltaPoints.Count(), newPartitionPoint, ++iteration, ++commonPrefix, dim);
        }
    }

    private void OfflinePartition(OfflinePointWriter points, PointWriter left, PointWriter right, PointWriter deltaPoints, long from, long to, int dim, int bytePosition, long numDocsTiebreak)
    {
        if (Asserts.Enabled && !(bytePosition == bytesSorted - 1 || deltaPoints != null))
            throw new InvalidOperationException("bytePosition==bytesSorted-1||deltaPoints!=null");
        int offset = dim * config.bytesPerDim;
        long tiebreakCounter = 0;
        using (OfflinePointReader reader = points.GetReader(from, to - from, offlineBuffer))
        {
            while (reader.Next())
            {
                PointValue pointValue = reader.PointValue();
                int bucket = GetBucket(offset, bytePosition, pointValue);
                if (bucket < this.partitionBucket[bytePosition])
                {
                    // to the left side
                    left.Append(pointValue);
                }
                else if (bucket > this.partitionBucket[bytePosition])
                {
                    // to the right side
                    right.Append(pointValue);
                }
                else
                {
                    if (bytePosition == bytesSorted - 1)
                    {
                        if (tiebreakCounter < numDocsTiebreak)
                        {
                            left.Append(pointValue);
                            tiebreakCounter++;
                        }
                        else
                        {
                            right.Append(pointValue);
                        }
                    }
                    else
                    {
                        deltaPoints.Append(pointValue);
                    }
                }
            }
        }

        // Delete original file
        points.Destroy();
    }

    private byte[] PartitionPointFromCommonPrefix()
    {
        byte[] partition = new byte[config.bytesPerDim];
        for (int i = 0; i < config.bytesPerDim; i++)
        {
            partition[i] = (byte)(partitionBucket[i]);
        }

        return partition;
    }

    private byte[] HeapPartition(HeapPointWriter points, PointWriter left, PointWriter right, int dim, int from, int to, int partitionPoint, int commonPrefix)
    {
        byte[] partition = HeapRadixSelect(points, dim, from, to, partitionPoint, commonPrefix);
        for (int i = from; i < to; i++)
        {
            PointValue value = points.GetPackedValueSlice(i);
            if (i < partitionPoint)
            {
                left.Append(value);
            }
            else
            {
                right.Append(value);
            }
        }

        return partition;
    }

    private byte[] HeapRadixSelect(HeapPointWriter points, int dim, int from, int to, int partitionPoint, int commonPrefixLength)
    {
        int dimOffset = dim * config.bytesPerDim + commonPrefixLength;
        int dimCmpBytes = config.bytesPerDim - commonPrefixLength;
        int dataOffset = config.PackedIndexBytesLength() - dimCmpBytes;
        new AnonymousRadixSelector(bytesSorted - commonPrefixLength, this, points, dimCmpBytes, dimOffset, dataOffset, commonPrefixLength, dim).Select(from, to, partitionPoint);
        byte[] partition = new byte[config.bytesPerDim];
        PointValue pointValue = points.GetPackedValueSlice(partitionPoint);
        BytesRef packedValue = pointValue.PackedValue();
        Array.Copy(packedValue.bytes, packedValue.offset + dim * config.bytesPerDim, partition, 0, config.bytesPerDim);
        return partition;
    }

    private sealed class AnonymousIntroSelector : IntroSelector
    {
        public override void Swap(int i, int j)
        {
            this.aclass.points.Swap(i, j);
        }

        public override void SetPivot(int i)
        {
            if (skypedBytes < this.pclass.config.bytesPerDim)
            {
                this.aclass.points.CopyDim(i, dimStart, this.pclass.scratch, 0);
            }

            points.CopyDataDimsAndDoc(i, this.pclass.scratch, this.pclass.config.bytesPerDim);
        }

        protected override int Compare(int i, int j)
        {
            if (skypedBytes < this.pclass.config.bytesPerDim)
            {
                int cmp = this.aclass.points.CompareDim(i, j, dimStart);
                if (cmp != 0)
                {
                    return cmp;
                }
            }

            return this.aclass.points.CompareDataDimsAndDoc(i, j);
        }

        public override int ComparePivot(int j)
        {
            if (skypedBytes < this.pclass.config.bytesPerDim)
            {
                int cmp = this.aclass.points.CompareDim(j, this.pclass.scratch, 0, dimStart);
                if (cmp != 0)
                {
                    return cmp;
                }
            }

            return points.CompareDataDimsAndDoc(j, this.pclass.scratch, this.pclass.config.bytesPerDim);
        }

        private readonly BKDRadixSelector pclass;
        private readonly AnonymousRadixSelector aclass;
        private readonly int skypedBytes;
        private readonly int dimStart;
        private readonly HeapPointWriter points;

        public AnonymousIntroSelector(BKDRadixSelector pclass, AnonymousRadixSelector aclass, int skypedBytes, int dimStart, HeapPointWriter points)
        {
            this.pclass = pclass;
            this.aclass = aclass;
            this.skypedBytes = skypedBytes;
            this.dimStart = dimStart;
            this.points = points;
        }
    }

    private sealed class AnonymousRadixSelector : RadixSelector
    {
        public override void Swap(int i, int j)
        {
            points.Swap(i, j);
        }

        protected override int ByteAt(int i, int k)
        {
            if (Asserts.Enabled && !(k >= 0))
                throw new InvalidOperationException("negative prefix " + k);
            return points.ByteAt(i, k < dimCmpBytes ? dimOffset + k : dataOffset + k);
        }

        protected override Selector GetFallbackSelector(int d)
        {
            int skypedBytes = d + commonPrefixLength;
            int dimStart = dim * this.pclass.config.bytesPerDim;
            return new AnonymousIntroSelector(this.pclass, this, skypedBytes, dimStart, points);
        }

        private readonly int maxLength;
        private readonly BKDRadixSelector pclass;
        internal readonly HeapPointWriter points;
        private readonly int dimCmpBytes;
        private readonly int dimOffset;
        private readonly int dataOffset;
        private readonly int commonPrefixLength;
        private readonly int dim;
        public AnonymousRadixSelector(int maxLength, BKDRadixSelector pclass, HeapPointWriter points, int dimCmpBytes, int dimOffset, int dataOffset, int commonPrefixLength, int dim) : base(maxLength)
        {
            this.pclass = pclass;
            this.points = points;
            this.dimCmpBytes = dimCmpBytes;
            this.dimOffset = dimOffset;
            this.dataOffset = dataOffset;
            this.commonPrefixLength = commonPrefixLength;
            this.dim = dim;
        }
    }

    /// <summary>
    /// Sort the heap writer by the specified dim. It is used to sort the leaves of the tree
    /// </summary>
    public void HeapRadixSort(HeapPointWriter points, int from, int to, int dim, int commonPrefixLength)
    {
        int dimOffset = dim * config.bytesPerDim + commonPrefixLength;
        int dimCmpBytes = config.bytesPerDim - commonPrefixLength;
        int dataOffset = config.PackedIndexBytesLength() - dimCmpBytes;
        new AnonymousMSBRadixSorter(bytesSorted - commonPrefixLength, this, points, dimCmpBytes, dimOffset, dataOffset, commonPrefixLength, dim).Sort(from, to);
    }

    private sealed class AnonymousIntroSorter : IntroSorter
    {
        protected override void Swap(int i, int j)
        {
            points.Swap(i, j);
        }

        protected override void SetPivot(int i)
        {
            if (skypedBytes < this.pclass.config.bytesPerDim)
            {
                points.CopyDim(i, dimStart, this.pclass.scratch, 0);
            }

            points.CopyDataDimsAndDoc(i, this.pclass.scratch, this.pclass.config.bytesPerDim);
        }

        protected override int Compare(int i, int j)
        {
            if (skypedBytes < this.pclass.config.bytesPerDim)
            {
                int cmp = points.CompareDim(i, j, dimStart);
                if (cmp != 0)
                {
                    return cmp;
                }
            }

            return points.CompareDataDimsAndDoc(i, j);
        }

        protected override int ComparePivot(int j)
        {
            if (skypedBytes < this.pclass.config.bytesPerDim)
            {
                int cmp = points.CompareDim(j, this.pclass.scratch, 0, dimStart);
                if (cmp != 0)
                {
                    return cmp;
                }
            }

            return points.CompareDataDimsAndDoc(j, this.pclass.scratch, this.pclass.config.bytesPerDim);
        }

        private readonly BKDRadixSelector pclass;
        private readonly int skypedBytes;
        private readonly int dimStart;
        private readonly HeapPointWriter points;

        public AnonymousIntroSorter(BKDRadixSelector pclass, int skypedBytes, int dimStart, HeapPointWriter points)
        {
            this.pclass = pclass;
            this.skypedBytes = skypedBytes;
            this.dimStart = dimStart;
            this.points = points;
        }
    }

    private sealed class AnonymousMSBRadixSorter : MSBRadixSorter
    {
        protected override int ByteAt(int i, int k)
        {
            if (Asserts.Enabled && !(k >= 0))
                throw new InvalidOperationException("negative prefix " + k);
            return points.ByteAt(i, k < dimCmpBytes ? dimOffset + k : dataOffset + k);
        }

        protected override void Swap(int i, int j)
        {
            points.Swap(i, j);
        }

        protected override Lucene.Util.Sorter GetFallbackSorter(int k)
        {
            int skypedBytes = k + commonPrefixLength;
            int dimStart = dim * this.pclass.config.bytesPerDim;
            return new AnonymousIntroSorter(this.pclass, skypedBytes, dimStart, points);
        }

        private readonly int maxLength;
        private readonly BKDRadixSelector pclass;
        private readonly HeapPointWriter points;
        private readonly int dimCmpBytes;
        private readonly int dimOffset;
        private readonly int dataOffset;
        private readonly int commonPrefixLength;
        private readonly int dim;
        public AnonymousMSBRadixSorter(int maxLength, BKDRadixSelector pclass, HeapPointWriter points, int dimCmpBytes, int dimOffset, int dataOffset, int commonPrefixLength, int dim) : base(maxLength)
        {
            this.pclass = pclass;
            this.points = points;
            this.dimCmpBytes = dimCmpBytes;
            this.dimOffset = dimOffset;
            this.dataOffset = dataOffset;
            this.commonPrefixLength = commonPrefixLength;
            this.dim = dim;
        }
    }

    private PointWriter GetDeltaPointWriter(PointWriter left, PointWriter right, long delta, int iteration)
    {
        if (delta <= GetMaxPointsSortInHeap(left, right))
        {
            return new HeapPointWriter(config, checked((int)delta));
        }
        else
        {
            return new OfflinePointWriter(config, tempDir, tempFileNamePrefix, "delta" + iteration, delta);
        }
    }

    private int GetMaxPointsSortInHeap(PointWriter left, PointWriter right)
    {
        int pointsUsed = 0;
        if (left is HeapPointWriter hpw)
        {
            pointsUsed += hpw.size;
        }

        if (right is HeapPointWriter rhpw)
        {
            pointsUsed += rhpw.size;
        }

        if (Asserts.Enabled && !(maxPointsSortInHeap >= pointsUsed))
            throw new InvalidOperationException("maxPointsSortInHeap>=pointsUsed");
        return maxPointsSortInHeap - pointsUsed;
    }

    internal PointWriter GetPointWriter(long count, string desc)
    {
        // As we recurse, we hold two on-heap point writers at any point. Therefore the
        // max size for these objects is half of the total points we can have on-heap.
        if (count <= maxPointsSortInHeap / 2)
        {
            int size = checked((int)count);
            return new HeapPointWriter(config, size);
        }
        else
        {
            return new OfflinePointWriter(config, tempDir, tempFileNamePrefix, desc, count);
        }
    }

    /// <summary>
    /// Sliced reference to points in an PointWriter.
    /// </summary>
    public record PathSlice(PointWriter writer, long start, long count)
    {
    }
}