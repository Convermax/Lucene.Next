using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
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
public class TestMutablePointTreeReaderUtils : LuceneTestCase
{
    public virtual void TestSort()
    {
        for (int iter = 0; iter < 10; ++iter)
        {
            DoTestSort(false);
        }
    }

    public virtual void TestSortWithIncrementalDocId()
    {
        for (int iter = 0; iter < 10; ++iter)
        {
            DoTestSort(true);
        }
    }

    private void DoTestSort(bool isDocIdIncremental)
    {
        int bytesPerDim = TestUtil.NextInt(Random(), 1, 16);
        int maxDoc = TestUtil.NextInt(Random(), 1, 1 << Random().NextInt(30));
        BKDConfig config = new BKDConfig(1, 1, bytesPerDim, BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE);
        Point[] points = CreateRandomPoints(config, maxDoc, new int[1], isDocIdIncremental);
        DummyPointsReader reader = new DummyPointsReader(points);
        MutablePointTreeReaderUtils.Sort(config, maxDoc, reader, 0, points.Length);
        DummyArrays.Sort(points, new AnonymousIComparer());
        AssertNotSame(points, reader.points);
        AssertEquals(points.Length, reader.points.length);
        // Check doc IDs are in ascending order.
        // If doc IDs are already increasing, StableMSBRadixSorter should keep doc ID's ordering.
        // If doc IDs are not ordered, StableMSBRadixSorter should compare doc ID to guarantee the
        // ordering.
        Point prevPoint = null;
        for (int i = 0; i < points.Length; i++)
        {
            AssertEquals(points[i].packedValue, reader.points[i].packedValue);
            AssertSame(points[i].packedValue, reader.points[i].packedValue);
            if (prevPoint != null)
            {
                if (reader.points[i].packedValue.Equals(prevPoint.packedValue))
                {
                    AssertTrue(reader.points[i].doc >= prevPoint.doc);
                }
            }

            prevPoint = reader.points[i];
        }
    }

    private sealed class AnonymousIComparer : IComparer<Point>
    {
        public int Compare(Point o1, Point o2)
        {
            int cmp = o1.packedValue.CompareTo(o2.packedValue);
            if (cmp == 0)
            {
                cmp = Integer.Compare(o1.doc, o2.doc);
            }

            return cmp;
        }
    }

    public virtual void TestSortByDim()
    {
        for (int iter = 0; iter < 5; ++iter)
        {
            DoTestSortByDim();
        }
    }

    private void DoTestSortByDim()
    {
        BKDConfig config = CreateRandomConfig();
        int maxDoc = TestUtil.NextInt(Random(), 1, 1 << Random().NextInt(30));
        int[] commonPrefixLengths = new int[config.NumDims()];
        Point[] points = CreateRandomPoints(config, maxDoc, commonPrefixLengths, false);
        DummyPointsReader reader = new DummyPointsReader(points);
        int sortedDim = Random().NextInt(config.NumIndexDims());
        MutablePointTreeReaderUtils.SortByDim(config, sortedDim, commonPrefixLengths, reader, 0, points.Length, new BytesRef(), new BytesRef());
        for (int i = 1; i < points.Length; ++i)
        {
            int offset = sortedDim * config.BytesPerDim();
            BytesRef previousValue = reader.points[i - 1].packedValue;
            BytesRef currentValue = reader.points[i].packedValue;
            int cmp = DummyArrays.CompareUnsigned(previousValue.bytes, previousValue.offset + offset, previousValue.offset + offset + config.BytesPerDim(), currentValue.bytes, currentValue.offset + offset, currentValue.offset + offset + config.BytesPerDim());
            if (cmp == 0)
            {
                int dataDimOffset = config.PackedIndexBytesLength();
                int dataDimsLength = (config.NumDims() - config.NumIndexDims()) * config.BytesPerDim();
                cmp = DummyArrays.CompareUnsigned(previousValue.bytes, previousValue.offset + dataDimOffset, previousValue.offset + dataDimOffset + dataDimsLength, currentValue.bytes, currentValue.offset + dataDimOffset, currentValue.offset + dataDimOffset + dataDimsLength);
                if (cmp == 0)
                {
                    cmp = reader.points[i - 1].doc - reader.points[i].doc;
                }
            }

            AssertTrue(cmp <= 0);
        }
    }

    public virtual void TestPartition()
    {
        for (int iter = 0; iter < 5; ++iter)
        {
            DoTestPartition();
        }
    }

    private void DoTestPartition()
    {
        BKDConfig config = CreateRandomConfig();
        int[] commonPrefixLengths = new int[config.NumDims()];
        int maxDoc = TestUtil.NextInt(Random(), 1, 1 << Random().NextInt(30));
        Point[] points = CreateRandomPoints(config, maxDoc, commonPrefixLengths, false);
        int splitDim = Random().NextInt(config.NumIndexDims());
        DummyPointsReader reader = new DummyPointsReader(points);
        int pivot = TestUtil.NextInt(Random(), 0, points.Length - 1);
        MutablePointTreeReaderUtils.Partition(config, maxDoc, splitDim, commonPrefixLengths[splitDim], reader, 0, points.Length, pivot, new BytesRef(), new BytesRef());
        BytesRef pivotValue = reader.points[pivot].packedValue;
        int offset = splitDim * config.BytesPerDim();
        for (int i = 0; i < points.Length; ++i)
        {
            BytesRef value = reader.points[i].packedValue;
            int cmp = DummyArrays.CompareUnsigned(value.bytes, value.offset + offset, value.offset + offset + config.BytesPerDim(), pivotValue.bytes, pivotValue.offset + offset, pivotValue.offset + offset + config.BytesPerDim());
            if (cmp == 0)
            {
                int dataDimOffset = config.PackedIndexBytesLength();
                int dataDimsLength = (config.NumDims() - config.NumIndexDims()) * config.BytesPerDim();
                cmp = DummyArrays.CompareUnsigned(value.bytes, value.offset + dataDimOffset, value.offset + dataDimOffset + dataDimsLength, pivotValue.bytes, pivotValue.offset + dataDimOffset, pivotValue.offset + dataDimOffset + dataDimsLength);
                if (cmp == 0)
                {
                    cmp = reader.points[i].doc - reader.points[pivot].doc;
                }
            }

            if (i < pivot)
            {
                AssertTrue(cmp <= 0);
            }
            else if (i > pivot)
            {
                AssertTrue(cmp >= 0);
            }
            else
            {
                AssertEquals(0, cmp);
            }
        }
    }

    private static BKDConfig CreateRandomConfig()
    {
        int numIndexDims = TestUtil.NextInt(Random(), 1, BKDConfig.MAX_INDEX_DIMS);
        int numDims = TestUtil.NextInt(Random(), numIndexDims, BKDConfig.MAX_DIMS);
        int bytesPerDim = TestUtil.NextInt(Random(), 1, 16);
        int maxPointsInLeafNode = TestUtil.NextInt(Random(), 50, 2000);
        return new BKDConfig(numDims, numIndexDims, bytesPerDim, maxPointsInLeafNode);
    }

    private static Point[] CreateRandomPoints(BKDConfig config, int maxDoc, int[] commonPrefixLengths, bool isDocIdIncremental)
    {
        AssertTrue(commonPrefixLengths.Length == config.NumDims());
        int numPoints = TestUtil.NextInt(Random(), 1, 100000);
        Point[] points = new Point[numPoints];
        if (Random().NextInt(10) != 0)
        {
            for (int i = 0; i < numPoints; ++i)
            {
                byte[] value = new byte[config.PackedBytesLength()];
                Random().NextBytes(value);
                points[i] = new Point(value, isDocIdIncremental ? Math.Min(i, maxDoc - 1) : Random().NextInt(maxDoc));
            }

            for (int i = 0; i < config.NumDims(); ++i)
            {
                commonPrefixLengths[i] = TestUtil.NextInt(Random(), 0, config.BytesPerDim());
            }

            BytesRef firstValue = points[0].packedValue;
            for (int i = 1; i < points.Length; ++i)
            {
                for (int dim = 0; dim < config.NumDims(); ++dim)
                {
                    int offset = dim * config.BytesPerDim();
                    BytesRef packedValue = points[i].packedValue;
                    Array.Copy(firstValue.bytes, firstValue.offset + offset, packedValue.bytes, packedValue.offset + offset, commonPrefixLengths[dim]);
                }
            }
        }
        else
        {
            // index dim are equal, data dims different
            int numDataDims = config.NumDims() - config.NumIndexDims();
            byte[] indexDims = new byte[config.PackedIndexBytesLength()];
            Random().NextBytes(indexDims);
            byte[] dataDims = new byte[numDataDims * config.BytesPerDim()];
            for (int i = 0; i < numPoints; ++i)
            {
                byte[] value = new byte[config.PackedBytesLength()];
                Array.Copy(indexDims, 0, value, 0, config.PackedIndexBytesLength());
                Random().NextBytes(dataDims);
                Array.Copy(dataDims, 0, value, config.PackedIndexBytesLength(), numDataDims * config.BytesPerDim());
                points[i] = new Point(value, isDocIdIncremental ? Math.Min(i, maxDoc - 1) : Random().NextInt(maxDoc));
            }

            for (int i = 0; i < config.NumIndexDims(); ++i)
            {
                commonPrefixLengths[i] = config.BytesPerDim();
            }

            for (int i = config.NumIndexDims(); i < config.NumDims(); ++i)
            {
                commonPrefixLengths[i] = TestUtil.NextInt(Random(), 0, config.BytesPerDim());
            }

            BytesRef firstValue = points[0].packedValue;
            for (int i = 1; i < points.Length; ++i)
            {
                for (int dim = config.NumIndexDims(); dim < config.NumDims(); ++dim)
                {
                    int offset = dim * config.BytesPerDim();
                    BytesRef packedValue = points[i].packedValue;
                    Array.Copy(firstValue.bytes, firstValue.offset + offset, packedValue.bytes, packedValue.offset + offset, commonPrefixLengths[dim]);
                }
            }
        }

        return points;
    }

    private class Point
    {
        internal readonly BytesRef packedValue;
        internal readonly int doc;
        internal Point(byte[] packedValue, int doc)
        {
            // use a non-null offset to make sure MutablePointsReaderUtils does not ignore it
            this.packedValue = new BytesRef(packedValue.Length + 1);
            this.packedValue.bytes[0] = (byte)(Random().NextInt(256));
            this.packedValue.offset = 1;
            this.packedValue.length = packedValue.Length;
            Array.Copy(packedValue, 0, this.packedValue.bytes, 1, packedValue.Length);
            this.doc = doc;
        }

        public override bool Equals(object obj)
        {
            if (obj == null || obj is Point == false)
            {
                return false;
            }

            Point that = (Point)(obj);
            return packedValue.Equals(that.packedValue) && doc == that.doc;
        }

        public override int GetHashCode()
        {
            return 31 * packedValue.GetHashCode() + doc;
        }

        public override string ToString()
        {
            return "value=" + packedValue + " doc=" + doc;
        }
    }

    private class DummyPointsReader : MutablePointTree
    {
        private readonly Point[] points;
        private Point[] temp;
        internal DummyPointsReader(Point[] points)
        {
            this.points = points.Clone();
        }

        public override void GetValue(int i, BytesRef packedValue)
        {
            packedValue.bytes = points[i].packedValue.bytes;
            packedValue.offset = points[i].packedValue.offset;
            packedValue.length = points[i].packedValue.length;
        }

        public override byte GetByteAt(int i, int k)
        {
            BytesRef packedValue = points[i].packedValue;
            return packedValue.bytes[packedValue.offset + k];
        }

        public override int GetDocID(int i)
        {
            return points[i].doc;
        }

        public override void Swap(int i, int j)
        {
            ArrayUtil.Swap(points, i, j);
        }

        public override void Save(int i, int j)
        {
            if (temp == null)
            {
                temp = new Point[points.Length];
            }

            temp[j] = points[i];
        }

        public override void Restore(int i, int j)
        {
            if (temp != null)
            {
                Array.Copy(temp, i, points, i, j - i);
            }
        }

        public override long Size()
        {
            throw new NotSupportedException();
        }

        public override void VisitDocValues(PointValues.IntersectVisitor visitor)
        {
            throw new NotSupportedException();
        }
    }
}