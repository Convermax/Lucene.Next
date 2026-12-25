using Lucene.Tests.Util;

namespace Lucene.Util.Bkd;

public class TestBKDRadixSort : LuceneTestCase
{
    public virtual void TestRandom()
    {
        BKDConfig config = GetRandomConfig();
        int numPoints = TestUtil.NextInt(Random(), 1, BKDConfig.DefaultMaxPointsInLeafNode);
        HeapPointWriter points = new HeapPointWriter(config, numPoints);
        byte[] value = new byte[config.PackedBytesLength];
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
        int numPoints = TestUtil.NextInt(Random(), 1, BKDConfig.DefaultMaxPointsInLeafNode);
        HeapPointWriter points = new HeapPointWriter(config, numPoints);
        byte[] value = new byte[config.PackedBytesLength];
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
        int numPoints = TestUtil.NextInt(Random(), 1, BKDConfig.DefaultMaxPointsInLeafNode);
        HeapPointWriter points = new HeapPointWriter(config, numPoints);
        byte[] value = new byte[config.PackedBytesLength];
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
        int numPoints = TestUtil.NextInt(Random(), 1, BKDConfig.DefaultMaxPointsInLeafNode);
        HeapPointWriter points = new HeapPointWriter(config, numPoints);
        int numberValues = Random().NextInt(8) + 2;
        byte[][] differentValues = new byte[numberValues][].Init(config.PackedBytesLength);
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
        int numPoints = TestUtil.NextInt(Random(), 1, BKDConfig.DefaultMaxPointsInLeafNode);
        HeapPointWriter points = new HeapPointWriter(config, numPoints);
        byte[] value = new byte[config.PackedBytesLength];
        int totalDataDimension = config.NumDims - config.NumIndexDims;
        byte[] dataDimensionValues = new byte[totalDataDimension * config.BytesPerDim];
        Random().NextBytes(value);
        for (int i = 0; i < numPoints; i++)
        {
            Random().NextBytes(dataDimensionValues);
            Array.Copy(dataDimensionValues, 0, value, config.PackedIndexBytesLength, totalDataDimension * config.BytesPerDim);
            points.Append(value, Random().NextInt(numPoints));
        }

        VerifySort(config, points, 0, numPoints);
    }

    private void VerifySort(BKDConfig config, HeapPointWriter points, int start, int end)
    {
        Directory dir = NewDirectory();
        BKDRadixSelector radixSelector = new BKDRadixSelector(config, 1000, dir, "test");
        // we check for each dimension
        for (int splitDim = 0; splitDim < config.NumDims; splitDim++)
        {
            radixSelector.HeapRadixSort(points, start, end, splitDim, GetRandomCommonPrefix(config, points, start, end, splitDim));
            byte[] previous = new byte[config.PackedBytesLength];
            int previousDocId = -1;
            Arrays.Fill(previous, (byte)0);
            int dimOffset = splitDim * config.BytesPerDim;
            for (int j = start; j < end; j++)
            {
                IPointValue pointValue = points.GetPackedValueSlice(j);
                BytesRef value = pointValue.PackedValue;
                int cmp = Arrays.CompareUnsigned(value.Bytes, value.Offset + dimOffset, value.Offset + dimOffset + config.BytesPerDim, previous, dimOffset, dimOffset + config.BytesPerDim);
                AssertTrue(cmp >= 0);
                if (cmp == 0)
                {
                    int dataOffset = config.NumIndexDims * config.BytesPerDim;
                    cmp = Arrays.CompareUnsigned(value.Bytes, value.Offset + dataOffset, value.Offset + config.PackedBytesLength, previous, dataOffset, config.PackedBytesLength);
                    AssertTrue(cmp >= 0);
                }

                if (cmp == 0)
                {
                    AssertTrue(pointValue.DocID >= previousDocId);
                }

                Array.Copy(value.Bytes, value.Offset, previous, 0, config.PackedBytesLength);
                previousDocId = pointValue.DocID;
            }
        }

        dir.Dispose();
    }

    /// <summary>
    /// returns a common prefix length equal or lower than the current one
    /// </summary>
    private int GetRandomCommonPrefix(BKDConfig config, HeapPointWriter points, int start, int end, int sortDim)
    {
        int commonPrefixLength = config.BytesPerDim;
        IPointValue value = points.GetPackedValueSlice(start);
        BytesRef bytesRef = value.PackedValue;
        byte[] firstValue = new byte[config.BytesPerDim];
        int offset = sortDim * config.BytesPerDim;
        Array.Copy(bytesRef.Bytes, bytesRef.Offset + offset, firstValue, 0, config.BytesPerDim);
        for (int i = start + 1; i < end; i++)
        {
            value = points.GetPackedValueSlice(i);
            bytesRef = value.PackedValue;
            int diff = Arrays.Mismatch(bytesRef.Bytes, bytesRef.Offset + offset, bytesRef.Offset + offset + config.BytesPerDim, firstValue, 0, config.BytesPerDim);
            if (diff != -1 && commonPrefixLength > diff)
            {
                if (diff == 0)
                {
                    return diff;
                }

                commonPrefixLength = diff;
            }
        }

        return Random().NextBoolean() ? commonPrefixLength : Random().NextInt(commonPrefixLength);
    }

    private BKDConfig GetRandomConfig()
    {
        int numIndexDims = TestUtil.NextInt(Random(), 1, BKDConfig.MaxIndexDims);
        int numDims = TestUtil.NextInt(Random(), numIndexDims, BKDConfig.MaxDims);
        int bytesPerDim = TestUtil.NextInt(Random(), 2, 30);
        int maxPointsInLeafNode = TestUtil.NextInt(Random(), 50, 2000);
        return new BKDConfig(numDims, numIndexDims, bytesPerDim, maxPointsInLeafNode);
    }
}
