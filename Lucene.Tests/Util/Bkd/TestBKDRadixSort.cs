using Lucene.Store;
using Lucene.Tests.Util;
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
public class TestBKDRadixSort : LuceneTestCase
{
    public virtual void TestRandom()
    {
        BKDConfig config = GetRandomConfig();
        int numPoints = TestUtil.NextInt(Random(), 1, BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE);
        HeapPointWriter points = new HeapPointWriter(config, numPoints);
        byte[] value = new byte[config.PackedBytesLength()];
        for (int i = 0; i < numPoints; i++)
        {
            Random().NextBytes(value);
            points.Append(value, i);
        }

        VerifySort(config, points, 0, numPoints);
    }

    public virtual void TestRandomAllEquals()
    {
        BKDConfig config = GetRandomConfig();
        int numPoints = TestUtil.NextInt(Random(), 1, BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE);
        HeapPointWriter points = new HeapPointWriter(config, numPoints);
        byte[] value = new byte[config.PackedBytesLength()];
        Random().NextBytes(value);
        for (int i = 0; i < numPoints; i++)
        {
            points.Append(value, Random().NextInt(numPoints));
        }

        VerifySort(config, points, 0, numPoints);
    }

    public virtual void TestRandomLastByteTwoValues()
    {
        BKDConfig config = GetRandomConfig();
        int numPoints = TestUtil.NextInt(Random(), 1, BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE);
        HeapPointWriter points = new HeapPointWriter(config, numPoints);
        byte[] value = new byte[config.PackedBytesLength()];
        Random().NextBytes(value);
        for (int i = 0; i < numPoints; i++)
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

        VerifySort(config, points, 0, numPoints);
    }

    public virtual void TestRandomFewDifferentValues()
    {
        BKDConfig config = GetRandomConfig();
        int numPoints = TestUtil.NextInt(Random(), 1, BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE);
        HeapPointWriter points = new HeapPointWriter(config, numPoints);
        int numberValues = Random().NextInt(8) + 2;
        byte[][] differentValues = new byte[numberValues][].Init(config.PackedBytesLength());
        for (int i = 0; i < numberValues; i++)
        {
            Random().NextBytes(differentValues[i]);
        }

        for (int i = 0; i < numPoints; i++)
        {
            points.Append(differentValues[Random().NextInt(numberValues)], i);
        }

        VerifySort(config, points, 0, numPoints);
    }

    public virtual void TestRandomDataDimDifferent()
    {
        BKDConfig config = GetRandomConfig();
        int numPoints = TestUtil.NextInt(Random(), 1, BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE);
        HeapPointWriter points = new HeapPointWriter(config, numPoints);
        byte[] value = new byte[config.PackedBytesLength()];
        int totalDataDimension = config.numDims - config.numIndexDims;
        byte[] dataDimensionValues = new byte[totalDataDimension * config.bytesPerDim];
        Random().NextBytes(value);
        for (int i = 0; i < numPoints; i++)
        {
            Random().NextBytes(dataDimensionValues);
            Array.Copy(dataDimensionValues, 0, value, config.PackedIndexBytesLength(), totalDataDimension * config.bytesPerDim);
            points.Append(value, Random().NextInt(numPoints));
        }

        VerifySort(config, points, 0, numPoints);
    }

    private void VerifySort(BKDConfig config, HeapPointWriter points, int start, int end)
    {
        Lucene.Store.Directory dir = NewDirectory();
        BKDRadixSelector radixSelector = new BKDRadixSelector(config, 1000, dir, "test");
        // we check for each dimension
        for (int splitDim = 0; splitDim < config.numDims; splitDim++)
        {
            radixSelector.HeapRadixSort(points, start, end, splitDim, GetRandomCommonPrefix(config, points, start, end, splitDim));
            byte[] previous = new byte[config.PackedBytesLength()];
            int previousDocId = -1;
            DummyArrays.Fill(previous, (byte)(0));
            int dimOffset = splitDim * config.bytesPerDim;
            for (int j = start; j < end; j++)
            {
                PointValue pointValue = points.GetPackedValueSlice(j);
                BytesRef value = pointValue.PackedValue();
                int cmp = DummyArrays.CompareUnsigned(value.bytes, value.offset + dimOffset, value.offset + dimOffset + config.bytesPerDim, previous, dimOffset, dimOffset + config.bytesPerDim);
                AssertTrue(cmp >= 0);
                if (cmp == 0)
                {
                    int dataOffset = config.numIndexDims * config.bytesPerDim;
                    cmp = DummyArrays.CompareUnsigned(value.bytes, value.offset + dataOffset, value.offset + config.PackedBytesLength(), previous, dataOffset, config.PackedBytesLength());
                    AssertTrue(cmp >= 0);
                }

                if (cmp == 0)
                {
                    AssertTrue(pointValue.DocID() >= previousDocId);
                }

                Array.Copy(value.bytes, value.offset, previous, 0, config.PackedBytesLength());
                previousDocId = pointValue.DocID();
            }
        }

        dir.Dispose();
    }

    /// <summary>
    /// returns a common prefix length equal or lower than the current one
    /// </summary>
    private int GetRandomCommonPrefix(BKDConfig config, HeapPointWriter points, int start, int end, int sortDim)
    {
        int commonPrefixLength = config.bytesPerDim;
        PointValue value = points.GetPackedValueSlice(start);
        BytesRef bytesRef = value.PackedValue();
        byte[] firstValue = new byte[config.bytesPerDim];
        int offset = sortDim * config.bytesPerDim;
        Array.Copy(bytesRef.bytes, bytesRef.offset + offset, firstValue, 0, config.bytesPerDim);
        for (int i = start + 1; i < end; i++)
        {
            value = points.GetPackedValueSlice(i);
            bytesRef = value.PackedValue();
            int diff = DummyArrays.Mismatch(bytesRef.bytes, bytesRef.offset + offset, bytesRef.offset + offset + config.bytesPerDim, firstValue, 0, config.bytesPerDim);
            if (diff != -1 && commonPrefixLength > diff)
            {
                if (diff == 0)
                {
                    return diff;
                }

                commonPrefixLength = diff;
            }
        }

        return (Random().NextBoolean()) ? commonPrefixLength : Random().NextInt(commonPrefixLength);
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