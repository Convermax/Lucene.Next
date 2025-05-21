using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Util;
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
public class TestBKDRadixSelector : LuceneTestCase
{
    public virtual void TestBasic()
    {
        int values = 4;
        Org.Apache.Lucene.Store.Directory dir = GetDirectory(values);
        int middle = 2;
        int dimensions = 1;
        int bytesPerDimensions = sizeof(int);
        BKDConfig config = new BKDConfig(dimensions, dimensions, bytesPerDimensions, BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE);
        PointWriter points = GetRandomPointWriter(config, dir, values);
        byte[] value = new byte[config.PackedBytesLength()];
        NumericUtils.IntToSortableBytes(1, value, 0);
        points.Append(value, 0);
        NumericUtils.IntToSortableBytes(2, value, 0);
        points.Append(value, 1);
        NumericUtils.IntToSortableBytes(3, value, 0);
        points.Append(value, 2);
        NumericUtils.IntToSortableBytes(4, value, 0);
        points.Append(value, 3);
        points.Dispose();
        PointWriter copy = CopyPoints(config, dir, points);
        Verify(config, dir, copy, 0, values, middle, 0);
        dir.Dispose();
    }

    public virtual void TestRandomBinaryTiny()
    {
        DoTestRandomBinary(10);
    }

    public virtual void TestRandomBinaryMedium()
    {
        DoTestRandomBinary(25000);
    }

    public virtual void TestRandomBinaryBig()
    {
        DoTestRandomBinary(500000);
    }

    private void DoTestRandomBinary(int count)
    {
        BKDConfig config = GetRandomConfig();
        int values = TestUtil.NextInt(Random(), count, count * 2);
        Org.Apache.Lucene.Store.Directory dir = GetDirectory(values);
        int start;
        int end;
        if (Random().NextBoolean())
        {
            start = 0;
            end = values;
        }
        else
        {
            start = TestUtil.NextInt(Random(), 0, values - 3);
            end = TestUtil.NextInt(Random(), start + 2, values);
        }

        int partitionPoint = TestUtil.NextInt(Random(), start + 1, end - 1);
        int sortedOnHeap = Random().NextInt(5000);
        PointWriter points = GetRandomPointWriter(config, dir, values);
        byte[] value = new byte[config.PackedBytesLength()];
        for (int i = 0; i < values; i++)
        {
            Random().NextBytes(value);
            points.Append(value, i);
        }

        points.Dispose();
        Verify(config, dir, points, start, end, partitionPoint, sortedOnHeap);
        dir.Dispose();
    }

    public virtual void TestRandomAllDimensionsEquals()
    {
        int dimensions = TestUtil.NextInt(Random(), 1, BKDConfig.MAX_INDEX_DIMS);
        int bytesPerDimensions = TestUtil.NextInt(Random(), 2, 30);
        BKDConfig config = new BKDConfig(dimensions, dimensions, bytesPerDimensions, BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE);
        int values = TestUtil.NextInt(Random(), 15000, 20000);
        Org.Apache.Lucene.Store.Directory dir = GetDirectory(values);
        int partitionPoint = Random().NextInt(values);
        int sortedOnHeap = Random().NextInt(5000);
        PointWriter points = GetRandomPointWriter(config, dir, values);
        byte[] value = new byte[config.PackedBytesLength()];
        Random().NextBytes(value);
        for (int i = 0; i < values; i++)
        {
            if (Random().NextBoolean())
            {
                points.Append(value, i);
            }
            else
            {
                points.Append(value, Random().NextInt(values));
            }
        }

        points.Dispose();
        Verify(config, dir, points, 0, values, partitionPoint, sortedOnHeap);
        dir.Dispose();
    }

    public virtual void TestRandomLastByteTwoValues()
    {
        int values = Random().NextInt(15000) + 1;
        Org.Apache.Lucene.Store.Directory dir = GetDirectory(values);
        int partitionPoint = Random().NextInt(values);
        int sortedOnHeap = Random().NextInt(5000);
        BKDConfig config = GetRandomConfig();
        PointWriter points = GetRandomPointWriter(config, dir, values);
        byte[] value = new byte[config.PackedBytesLength()];
        Random().NextBytes(value);
        for (int i = 0; i < values; i++)
        {
            if (Random().NextBoolean())
            {
                points.Append(value, 1);
            }
            else
            {
                points.Append(value, 2);
            }
        }

        points.Dispose();
        Verify(config, dir, points, 0, values, partitionPoint, sortedOnHeap);
        dir.Dispose();
    }

    public virtual void TestRandomAllDocsEquals()
    {
        int values = Random().NextInt(15000) + 1;
        Org.Apache.Lucene.Store.Directory dir = GetDirectory(values);
        int partitionPoint = Random().NextInt(values);
        int sortedOnHeap = Random().NextInt(5000);
        BKDConfig config = GetRandomConfig();
        PointWriter points = GetRandomPointWriter(config, dir, values);
        byte[] value = new byte[config.PackedBytesLength()];
        Random().NextBytes(value);
        for (int i = 0; i < values; i++)
        {
            points.Append(value, 0);
        }

        points.Dispose();
        Verify(config, dir, points, 0, values, partitionPoint, sortedOnHeap);
        dir.Dispose();
    }

    public virtual void TestRandomFewDifferentValues()
    {
        BKDConfig config = GetRandomConfig();
        int values = AtLeast(15000);
        Org.Apache.Lucene.Store.Directory dir = GetDirectory(values);
        int partitionPoint = Random().NextInt(values);
        int sortedOnHeap = Random().NextInt(5000);
        PointWriter points = GetRandomPointWriter(config, dir, values);
        int numberValues = Random().NextInt(8) + 2;
        byte[][] differentValues = new byte[numberValues][config.PackedBytesLength()];
        for (int i = 0; i < numberValues; i++)
        {
            Random().NextBytes(differentValues[i]);
        }

        for (int i = 0; i < values; i++)
        {
            points.Append(differentValues[Random().NextInt(numberValues)], i);
        }

        points.Dispose();
        Verify(config, dir, points, 0, values, partitionPoint, sortedOnHeap);
        dir.Dispose();
    }

    public virtual void TestRandomDataDimDiffValues()
    {
        BKDConfig config = GetRandomConfig();
        int values = AtLeast(15000);
        Org.Apache.Lucene.Store.Directory dir = GetDirectory(values);
        int partitionPoint = Random().NextInt(values);
        int sortedOnHeap = Random().NextInt(5000);
        PointWriter points = GetRandomPointWriter(config, dir, values);
        byte[] value = new byte[config.PackedBytesLength()];
        int dataOnlyDims = config.NumDims() - config.NumIndexDims();
        byte[] dataValue = new byte[dataOnlyDims * config.BytesPerDim()];
        Random().NextBytes(value);
        for (int i = 0; i < values; i++)
        {
            Random().NextBytes(dataValue);
            Array.Copy(dataValue, 0, value, config.NumIndexDims() * config.BytesPerDim(), dataOnlyDims * config.BytesPerDim());
            points.Append(value, i);
        }

        points.Dispose();
        Verify(config, dir, points, 0, values, partitionPoint, sortedOnHeap);
        dir.Dispose();
    }

    private void Verify(BKDConfig config, Org.Apache.Lucene.Store.Directory dir, PointWriter points, long start, long end, long middle, int sortedOnHeap)
    {
        BKDRadixSelector radixSelector = new BKDRadixSelector(config, sortedOnHeap, dir, "test");
        int dataOnlyDims = config.NumDims() - config.NumIndexDims();
        // we only split by indexed dimension so we check for each only those dimension
        for (int splitDim = 0; splitDim < config.NumIndexDims(); splitDim++)
        {
            // We need to make a copy of the data as it is deleted in the process
            BKDRadixSelector.PathSlice inputSlice = new BKDRadixSelector.PathSlice(CopyPoints(config, dir, points), 0, points.Count());
            int commonPrefixLengthInput = GetRandomCommonPrefix(config, inputSlice, splitDim);
            BKDRadixSelector.PathSlice[] slices = new BKDRadixSelector.PathSlice[2];
            byte[] partitionPoint = radixSelector.Select(inputSlice, slices, start, end, middle, splitDim, commonPrefixLengthInput);
            AssertEquals(middle - start, slices[0].Count());
            AssertEquals(end - middle, slices[1].Count());
            // check that left and right slices contain the correct points
            byte[] max = GetMax(config, slices[0], splitDim);
            byte[] min = GetMin(config, slices[1], splitDim);
            int cmp = DummyArrays.CompareUnsigned(max, 0, config.BytesPerDim(), min, 0, config.BytesPerDim());
            AssertTrue(cmp <= 0);
            if (cmp == 0)
            {
                byte[] maxDataDim = GetMaxDataDimension(config, slices[0], max, splitDim);
                byte[] minDataDim = GetMinDataDimension(config, slices[1], min, splitDim);
                cmp = DummyArrays.CompareUnsigned(maxDataDim, 0, dataOnlyDims * config.BytesPerDim(), minDataDim, 0, dataOnlyDims * config.BytesPerDim());
                AssertTrue(cmp <= 0);
                if (cmp == 0)
                {
                    int maxDocID = GetMaxDocId(config, slices[0], splitDim, partitionPoint, maxDataDim);
                    int minDocId = GetMinDocId(config, slices[1], splitDim, partitionPoint, minDataDim);
                    AssertTrue(minDocId >= maxDocID);
                }
            }

            AssertTrue(Arrays.Equals(partitionPoint, min));
            slices[0].Writer().Destroy();
            slices[1].Writer().Destroy();
        }

        points.Destroy();
    }

    private PointWriter CopyPoints(BKDConfig config, Org.Apache.Lucene.Store.Directory dir, PointWriter points)
    {
        using (PointWriter copy = GetRandomPointWriter(config, dir, points.Count()))
        using (PointReader reader = points.GetReader(0, points.Count()))
        {
            while (reader.Next())
            {
                copy.Append(reader.PointValue());
            }

            return copy;
        }
    }

    /// <summary>
    /// returns a common prefix length equal or lower than the current one
    /// </summary>
    private int GetRandomCommonPrefix(BKDConfig config, BKDRadixSelector.PathSlice inputSlice, int splitDim)
    {
        byte[] pointsMax = GetMax(config, inputSlice, splitDim);
        byte[] pointsMin = GetMin(config, inputSlice, splitDim);
        int commonPrefixLength = DummyArrays.Mismatch(pointsMin, 0, config.BytesPerDim(), pointsMax, 0, config.BytesPerDim());
        if (commonPrefixLength == -1)
        {
            commonPrefixLength = config.BytesPerDim();
        }

        return (Random().NextBoolean()) ? commonPrefixLength : commonPrefixLength == 0 ? 0 : Random().NextInt(commonPrefixLength);
    }

    private PointWriter GetRandomPointWriter(BKDConfig config, Org.Apache.Lucene.Store.Directory dir, long numPoints)
    {
        if (numPoints < 4096 && Random().NextBoolean())
        {
            return new HeapPointWriter(config, Math.ToIntExact(numPoints));
        }
        else
        {
            return new OfflinePointWriter(config, dir, "test", "data", numPoints);
        }
    }

    private Org.Apache.Lucene.Store.Directory GetDirectory(int numPoints)
    {
        Org.Apache.Lucene.Store.Directory dir;
        if (numPoints > 100000)
        {
            dir = NewFSDirectory(CreateTempDir("TestBKDTRadixSelector"));
        }
        else
        {
            dir = NewDirectory();
        }

        return dir;
    }

    private byte[] GetMin(BKDConfig config, BKDRadixSelector.PathSlice pathSlice, int dimension)
    {
        byte[] min = new byte[config.BytesPerDim()];
        DummyArrays.Fill(min, (byte)(0xff));
        using (PointReader reader = pathSlice.Writer().GetReader(pathSlice.Start(), pathSlice.Count()))
        {
            byte[] value = new byte[config.BytesPerDim()];
            while (reader.Next())
            {
                PointValue pointValue = reader.PointValue();
                BytesRef packedValue = pointValue.PackedValue();
                Array.Copy(packedValue.bytes, packedValue.offset + dimension * config.BytesPerDim(), value, 0, config.BytesPerDim());
                if (Arrays.CompareUnsigned(min, 0, config.BytesPerDim(), value, 0, config.BytesPerDim()) > 0)
                {
                    Array.Copy(value, 0, min, 0, config.BytesPerDim());
                }
            }
        }

        return min;
    }

    private int GetMinDocId(BKDConfig config, BKDRadixSelector.PathSlice p, int dimension, byte[] partitionPoint, byte[] dataDim)
    {
        int docID = int.MaxValue;
        using (PointReader reader = p.Writer().GetReader(p.Start(), p.Count()))
        {
            while (reader.Next())
            {
                PointValue pointValue = reader.PointValue();
                BytesRef packedValue = pointValue.PackedValue();
                int offset = dimension * config.BytesPerDim();
                int dataOffset = config.PackedIndexBytesLength();
                int dataLength = (config.NumDims() - config.NumIndexDims()) * config.BytesPerDim();
                if (Arrays.CompareUnsigned(packedValue.bytes, packedValue.offset + offset, packedValue.offset + offset + config.BytesPerDim(), partitionPoint, 0, config.BytesPerDim()) == 0 && DummyArrays.CompareUnsigned(packedValue.bytes, packedValue.offset + dataOffset, packedValue.offset + dataOffset + dataLength, dataDim, 0, dataLength) == 0)
                {
                    int newDocID = pointValue.DocID();
                    if (newDocID < docID)
                    {
                        docID = newDocID;
                    }
                }
            }
        }

        return docID;
    }

    private byte[] GetMinDataDimension(BKDConfig config, BKDRadixSelector.PathSlice p, byte[] minDim, int splitDim)
    {
        int numDataDims = config.NumDims() - config.NumIndexDims();
        byte[] min = new byte[numDataDims * config.BytesPerDim()];
        DummyArrays.Fill(min, (byte)(0xff));
        int offset = splitDim * config.BytesPerDim();
        using (PointReader reader = p.Writer().GetReader(p.Start(), p.Count()))
        {
            byte[] value = new byte[numDataDims * config.BytesPerDim()];
            while (reader.Next())
            {
                PointValue pointValue = reader.PointValue();
                BytesRef packedValue = pointValue.PackedValue();
                if (Arrays.Mismatch(minDim, 0, config.BytesPerDim(), packedValue.bytes, packedValue.offset + offset, packedValue.offset + offset + config.BytesPerDim()) == -1)
                {
                    Array.Copy(packedValue.bytes, packedValue.offset + config.NumIndexDims() * config.BytesPerDim(), value, 0, numDataDims * config.BytesPerDim());
                    if (Arrays.CompareUnsigned(min, 0, numDataDims * config.BytesPerDim(), value, 0, numDataDims * config.BytesPerDim()) > 0)
                    {
                        Array.Copy(value, 0, min, 0, numDataDims * config.BytesPerDim());
                    }
                }
            }
        }

        return min;
    }

    private byte[] GetMax(BKDConfig config, BKDRadixSelector.PathSlice p, int dimension)
    {
        byte[] max = new byte[config.BytesPerDim()];
        DummyArrays.Fill(max, (byte)(0));
        using (PointReader reader = p.Writer().GetReader(p.Start(), p.Count()))
        {
            byte[] value = new byte[config.BytesPerDim()];
            while (reader.Next())
            {
                PointValue pointValue = reader.PointValue();
                BytesRef packedValue = pointValue.PackedValue();
                Array.Copy(packedValue.bytes, packedValue.offset + dimension * config.BytesPerDim(), value, 0, config.BytesPerDim());
                if (Arrays.CompareUnsigned(max, 0, config.BytesPerDim(), value, 0, config.BytesPerDim()) < 0)
                {
                    Array.Copy(value, 0, max, 0, config.BytesPerDim());
                }
            }
        }

        return max;
    }

    private byte[] GetMaxDataDimension(BKDConfig config, BKDRadixSelector.PathSlice p, byte[] maxDim, int splitDim)
    {
        int numDataDims = config.NumDims() - config.NumIndexDims();
        byte[] max = new byte[numDataDims * config.BytesPerDim()];
        DummyArrays.Fill(max, (byte)(0));
        int offset = splitDim * config.BytesPerDim();
        using (PointReader reader = p.Writer().GetReader(p.Start(), p.Count()))
        {
            byte[] value = new byte[numDataDims * config.BytesPerDim()];
            while (reader.Next())
            {
                PointValue pointValue = reader.PointValue();
                BytesRef packedValue = pointValue.PackedValue();
                if (Arrays.Mismatch(maxDim, 0, config.BytesPerDim(), packedValue.bytes, packedValue.offset + offset, packedValue.offset + offset + config.BytesPerDim()) == -1)
                {
                    Array.Copy(packedValue.bytes, packedValue.offset + config.PackedIndexBytesLength(), value, 0, numDataDims * config.BytesPerDim());
                    if (Arrays.CompareUnsigned(max, 0, numDataDims * config.BytesPerDim(), value, 0, numDataDims * config.BytesPerDim()) < 0)
                    {
                        Array.Copy(value, 0, max, 0, numDataDims * config.BytesPerDim());
                    }
                }
            }
        }

        return max;
    }

    private int GetMaxDocId(BKDConfig config, BKDRadixSelector.PathSlice p, int dimension, byte[] partitionPoint, byte[] dataDim)
    {
        int docID = int.MinValue;
        using (PointReader reader = p.Writer().GetReader(p.Start(), p.Count()))
        {
            while (reader.Next())
            {
                PointValue pointValue = reader.PointValue();
                BytesRef packedValue = pointValue.PackedValue();
                int offset = dimension * config.BytesPerDim();
                int dataOffset = config.PackedIndexBytesLength();
                int dataLength = (config.NumDims() - config.NumIndexDims()) * config.BytesPerDim();
                if (Arrays.CompareUnsigned(packedValue.bytes, packedValue.offset + offset, packedValue.offset + offset + config.BytesPerDim(), partitionPoint, 0, config.BytesPerDim()) == 0 && DummyArrays.CompareUnsigned(packedValue.bytes, packedValue.offset + dataOffset, packedValue.offset + dataOffset + dataLength, dataDim, 0, dataLength) == 0)
                {
                    int newDocID = pointValue.DocID();
                    if (newDocID > docID)
                    {
                        docID = newDocID;
                    }
                }
            }
        }

        return docID;
    }

    private BKDConfig GetRandomConfig()
    {
        int numIndexDims = TestUtil.NextInt(Random(), 1, BKDConfig.MAX_INDEX_DIMS);
        int numDims = TestUtil.NextInt(Random(), numIndexDims, BKDConfig.MAX_DIMS);
        int bytesPerDim = TestUtil.NextInt(Random(), 2, 30);
        int maxPointsInLeafNode = TestUtil.NextInt(Random(), 50, 2000);
        return new BKDConfig(numDims, numIndexDims, bytesPerDim, maxPointsInLeafNode);
    }
}