using Lucene.Tests.Util;

namespace Lucene.Facet.Ranges;

public class TestDynamicRangeUtil : LuceneTestCase
{
    public virtual void TestComputeDynamicNumericRangesBasic()
    {
        IList<DynamicRangeUtil.DynamicRangeInfo> expectedRangeInfoList = new List<DynamicRangeUtil.DynamicRangeInfo>();
        long[] values = new long[1000];
        long[] weights = new long[1000];

        long totalWeight = 0;
        for (int i = 0; i < 1000; i++)
        {
            values[i] = i + 1;
            weights[i] = i;
            totalWeight += i;
        }

        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(501, 125250L, 1L, 501L, 251D));
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(207, 125028L, 502L, 708L, 605D));
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(159, 125133L, 709L, 867L, 788D));
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(133, 124089L, 868L, 1000L, 934D));
        AssertDynamicNumericRangeResults(values, weights, 4, totalWeight, expectedRangeInfoList);
    }

    public virtual void TestComputeDynamicNumericRangesWithSameValues()
    {
        IList<DynamicRangeUtil.DynamicRangeInfo> expectedRangeInfoList = new List<DynamicRangeUtil.DynamicRangeInfo>();
        long totalWeight = 0;
        long[] values = new long[100];
        long[] weights = new long[100];
        for (int i = 0; i < 100; i++)
        {
            values[i] = 50;
            weights[i] = i;
            totalWeight += i;
        }

        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(51, 1275L, 50L, 50L, 50D));
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(21, 1281L, 50L, 50L, 50D));
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(16, 1272L, 50L, 50L, 50D));
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(12, 1122L, 50L, 50L, 50D));

        AssertDynamicNumericRangeResults(values, weights, 4, totalWeight, expectedRangeInfoList);
    }

    public virtual void TestComputeDynamicNumericRangesWithSameWeights()
    {
        IList<DynamicRangeUtil.DynamicRangeInfo> expectedRangeInfoList = new List<DynamicRangeUtil.DynamicRangeInfo>();
        long[] values = new long[100];
        long[] weights = new long[100];
        for (int i = 0; i < 100; i++)
        {
            values[i] = i;
            weights[i] = 50;
        }

        // Supplying only equal weights should return ranges with equal counts - excluding the last
        // range
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(25, 1250L, 0L, 24L, 12.0D));
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(25, 1250L, 25L, 49L, 37.0D));
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(25, 1250L, 50L, 74L, 62.0D));
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(25, 1250L, 75L, 99L, 87.0D));
        AssertDynamicNumericRangeResults(values, weights, 4, 5000L, expectedRangeInfoList);
    }

    public virtual void TestComputeDynamicNumericRangesWithOneValue()
    {
        long[] values = new long[] { 50 };
        long[] weights = new long[] { 1 };
        IList<DynamicRangeUtil.DynamicRangeInfo> expectedRangeInfoList = new List<DynamicRangeUtil.DynamicRangeInfo>();

        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(1, 1L, 50L, 50L, 50D));
        AssertDynamicNumericRangeResults(values, weights, 4, 1, expectedRangeInfoList);
    }

    public virtual void TestComputeDynamicNumericRangesWithOneLargeWeight()
    {
        IList<DynamicRangeUtil.DynamicRangeInfo> expectedRangeInfoList = new List<DynamicRangeUtil.DynamicRangeInfo>();
        long[] values = new long[] { 45, 32, 52, 14, 455, 342, 53 };
        long[] weights = new long[] { 143, 23, 1, 52343, 53, 12, 2534 };

        // value 14 has its own bin since the weight is large, and the rest of the values fall in the
        // other bin
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(1, 52343L, 14L, 14L, 14D));
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(6, 2766L, 32L, 455L, 163.16666666666666D));
        AssertDynamicNumericRangeResults(values, weights, 4, 55109, expectedRangeInfoList);
    }

    public virtual void TestComputeDynamicNumericRangesWithLargeTopN()
    {
        IList<DynamicRangeUtil.DynamicRangeInfo> expectedRangeInfoList = new List<DynamicRangeUtil.DynamicRangeInfo>();
        long[] values = new long[] { 487, 439, 794, 277 };
        long[] weights = new long[] { 59, 508, 736, 560 };

        // More requested ranges (TopN) than values should return ranges with weights larger than the
        // average weight - excluding the last range
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(1, 560L, 277L, 277L, 277D));
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(1, 508L, 439L, 439L, 439D));
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(2, 795L, 487L, 794L, 640.5D));
        AssertDynamicNumericRangeResults(values, weights, 42, 1863L, expectedRangeInfoList);
    }

    public virtual void TestComputeDynamicNumericRangesWithZeroTopN()
    {
        IList<DynamicRangeUtil.DynamicRangeInfo> expectedRangeInfoList = new List<DynamicRangeUtil.DynamicRangeInfo>();
        long[] values = new long[] { 487, 439, 794, 277 };
        long[] weights = new long[] { 59, 508, 736, 560 };

        // Zero requested ranges (TopN) should return a empty list of ranges regardless of inputs
        AssertDynamicNumericRangeResults(values, weights, 0, 1863L, expectedRangeInfoList);
    }

    public virtual void TestComputeDynamicNumericRangesWithSingleTopN()
    {
        IList<DynamicRangeUtil.DynamicRangeInfo> expectedRangeInfoList = new List<DynamicRangeUtil.DynamicRangeInfo>();
        long[] values = new long[] { 487, 439, 794, 277 };
        long[] weights = new long[] { 59, 508, 736, 560 };

        // A single requested range (TopN) should return a single range regardless of the weights
        // provided
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(4, 1863L, 277L, 794L, 499.25D));
        AssertDynamicNumericRangeResults(values, weights, 1, 1863L, expectedRangeInfoList);
    }

    public virtual void TestComputeDynamicNumericRangesWithTwoTopN()
    {
        IList<DynamicRangeUtil.DynamicRangeInfo> expectedRangeInfoList = new List<DynamicRangeUtil.DynamicRangeInfo>();
        long[] values = new long[] { 487, 439, 794, 277 };
        long[] weights = new long[] { 59, 508, 736, 560 };

        // Two requested ranges (TopN) should return two ranges where the first range's weight is equal
        // or larger than half of the total weight
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(2, 1068L, 277L, 439L, 358.0D));
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(2, 795L, 487L, 794L, 640.5D));
        AssertDynamicNumericRangeResults(values, weights, 2, 1863L, expectedRangeInfoList);
    }

    public virtual void TestComputeDynamicNumericRangesWithSameWeightsShuffled()
    {
        IList<DynamicRangeUtil.DynamicRangeInfo> expectedRangeInfoList = new List<DynamicRangeUtil.DynamicRangeInfo>();
        long[] values = new long[100];
        long[] weights = new long[100];
        for (int i = 0; i < 100; i++)
        {
            values[i] = i;
            weights[i] = 50;
        }

        // Shuffling the values and weights should not change the answer between runs
        // We expect that returned ranges should come in a strict, deterministic order
        // with the same values and weights
        ShuffleValuesWeights(values, weights);
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(25, 1250L, 0L, 24L, 12.0D));
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(25, 1250L, 25L, 49L, 37.0D));
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(25, 1250L, 50L, 74L, 62.0D));
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(25, 1250L, 75L, 99L, 87.0D));
        AssertDynamicNumericRangeResults(values, weights, 4, 5000L, expectedRangeInfoList);
    }

    public virtual void TestComputeDynamicNumericRangesWithSameValuesShuffled()
    {
        IList<DynamicRangeUtil.DynamicRangeInfo> expectedRangeInfoList = new List<DynamicRangeUtil.DynamicRangeInfo>();
        long totalWeight = 0;
        long[] values = new long[100];
        long[] weights = new long[100];
        for (int i = 0; i < 100; i++)
        {
            values[i] = 50;
            weights[i] = i;
            totalWeight += i;
        }

        // Shuffling the values and weights should not change the answer between runs
        // We expect that returned ranges should come in a strict, deterministic order
        // with the same values and weights
        ShuffleValuesWeights(values, weights);
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(51, 1275L, 50L, 50L, 50D));
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(21, 1281L, 50L, 50L, 50D));
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(16, 1272L, 50L, 50L, 50D));
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(12, 1122L, 50L, 50L, 50D));

        AssertDynamicNumericRangeResults(values, weights, 4, totalWeight, expectedRangeInfoList);
    }

    public virtual void TestComputeDynamicNumericRangesWithMisplacedValue()
    {
        IList<DynamicRangeUtil.DynamicRangeInfo> expectedRangeInfoList = new List<DynamicRangeUtil.DynamicRangeInfo>();
        long[] values = new long[] { 1, 2, 11, 101, 102, 103, 104, 105, 106, 107, 108, 109, 110, 12, 111, 112, 113, 114, 115 };
        long[] weights = new long[] { 2, 3, 12, 102, 103, 104, 105, 106, 107, 108, 109, 110, 111, 13, 112, 113, 114, 115, 116 };

        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(8, 444L, 1L, 104L, 54.5D));
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(4, 430L, 105L, 108L, 106.5D));
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(4, 446L, 109L, 112L, 110.5D));
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(3, 345L, 113L, 115L, 114.0D));
        AssertDynamicNumericRangeResults(values, weights, 4, 1665, expectedRangeInfoList);
    }

    public virtual void TestComputeDynamicNumericRangesWithSameWeightsOutOfOrder()
    {
        IList<DynamicRangeUtil.DynamicRangeInfo> expectedRangeInfoList = new List<DynamicRangeUtil.DynamicRangeInfo>();
        long[] values = new long[] { 20, 15, 59, 49, 13, 93, 72, 21, 36, 81, 57, 1, 90, 79, 16, 51, 7, 17, 25, 63, 12, 5, 83, 66, 48, 43, 55, 78, 64, 77, 65, 73, 80, 37, 54, 50, 95, 31, 97, 3, 82, 29, 70, 26, 4, 46, 34, 67, 87, 0, 30, 19, 41, 85, 84, 89, 8, 10, 22, 28, 6, 23, 88, 40, 33, 44, 18, 27, 69, 38, 91, 98, 62, 14, 35, 2, 92, 47, 94, 75, 32, 99, 86, 71, 74, 24, 52, 96, 9, 58, 39, 76, 56, 11, 53, 61, 42, 68, 60, 45 };
        long[] weights = new long[] { 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50 };

        // This is testComputeDynamicNumericRangesWithSameWeightsShuffled with seed
        // 9AE79D72C8DD56D8 that failed a previous test
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(25, 1250L, 0L, 24L, 12.0D));
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(25, 1250L, 25L, 49L, 37.0D));
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(25, 1250L, 50L, 74L, 62.0D));
        expectedRangeInfoList.Add(new DynamicRangeUtil.DynamicRangeInfo(25, 1250L, 75L, 99L, 87.0D));
        AssertDynamicNumericRangeResults(values, weights, 4, 5000L, expectedRangeInfoList);
    }

    public virtual void TestComputeDynamicNumericRangesWithRandomValues()
    {
        int arraySize = Random().NextInt(100);
        long[] values = new long[arraySize];
        long[] weights = new long[arraySize];

        for (int i = 0; i < arraySize; i++)
        {
            values[i] = Random().NextLong(1000);
            weights[i] = Random().NextLong(1000);
        }

        int topN = Random().NextInt(100);

        long totalWeight = 0;
        foreach (long weight in weights)
        {
            totalWeight += weight;
        }

        AssertDynamicNumericRangeValidProperties(values, weights, topN, totalWeight);
    }

    /// <summary>
    /// Implementation of Durstenfeld's algorithm for shuffling values and weights
    /// </summary>
    private static void ShuffleValuesWeights(long[] values, long[] weights)
    {
        for (int i = values.Length - 1; i > 0; i--)
        {
            int rdmIdx = Random().NextInt(i + 1);
            long tmpValue = values[i];
            long tmpWeight = weights[i];
            values[i] = values[rdmIdx];
            weights[i] = weights[rdmIdx];
            values[rdmIdx] = tmpValue;
            weights[rdmIdx] = tmpWeight;
        }
    }

    private static void AssertDynamicNumericRangeValidProperties(long[] values, long[] weights, int topN, long totalWeight)
    {
        IList<WeightedPair> sortedPairs = new List<WeightedPair>();
        for (int i = 0; i < values.Length; i++)
        {
            long value = values[i];
            long weight = weights[i];
            WeightedPair pair = new WeightedPair(value, weight);
            sortedPairs.Add(pair);
        }

        sortedPairs.Sort(Comparer<WeightedPair>.Create((a, b) =>
        {
            int cmp = a.Value.CompareTo(b.Value);
            return cmp != 0 ? cmp : a.Weight.CompareTo(b.Weight);
        }));

        int len = values.Length;

        double rangeWeightTarget = (double)totalWeight / Math.Min(topN, len);

        IList<DynamicRangeUtil.DynamicRangeInfo> mockDynamicRangeResult = DynamicRangeUtil.ComputeDynamicNumericRanges(values, weights, values.Length, totalWeight, topN);

        // Zero requested ranges (TopN) should return a empty list of ranges regardless of inputs
        if (topN == 0)
        {
            AssertTrue(mockDynamicRangeResult.Count == 0);
            return; // Early return; do not check anything else
        }

        // Adjacent ranges do not overlap - only adjacent max-min can overlap
        for (int i = 0; i < mockDynamicRangeResult.Count - 1; i++)
        {
            DynamicRangeUtil.DynamicRangeInfo rangeInfo = mockDynamicRangeResult[i];
            DynamicRangeUtil.DynamicRangeInfo nextRangeInfo = mockDynamicRangeResult[i + 1];
            AssertTrue(rangeInfo.Max <= nextRangeInfo.Min);
        }

        // The count of every range sums to the number of values
        int accuCount = 0;
        for (int i = 0; i < mockDynamicRangeResult.Count; i++)
        {
            DynamicRangeUtil.DynamicRangeInfo rangeInfo = mockDynamicRangeResult[i];
            int count = rangeInfo.Count;
            accuCount += count;
        }

        AssertTrue(accuCount == len);

        // The sum of every range weight equals the total weight
        long accuWeight = 0;
        for (int i = 0; i < mockDynamicRangeResult.Count; i++)
        {
            DynamicRangeUtil.DynamicRangeInfo rangeInfo = mockDynamicRangeResult[i];
            long weight = rangeInfo.Weight;
            accuWeight += weight;
        }

        AssertTrue(accuWeight == totalWeight);

        // All values appear in atleast one range
        for (int pairOffset = 0, rangeIdx = 0; rangeIdx < mockDynamicRangeResult.Count; rangeIdx++)
        {
            DynamicRangeUtil.DynamicRangeInfo rangeInfo = mockDynamicRangeResult[rangeIdx];
            int count = rangeInfo.Count;
            for (int i = pairOffset; i < pairOffset + count; i++)
            {
                WeightedPair pair = sortedPairs[i];
                long value = pair.Value;
                AssertTrue(rangeInfo.Min <= value && value <= rangeInfo.Max);
            }

            pairOffset += count;
        }

        // The minimum/maximum of each range is actually the smallest/largest value
        for (int pairOffset = 0, rangeIdx = 0; rangeIdx < mockDynamicRangeResult.Count; rangeIdx++)
        {
            DynamicRangeUtil.DynamicRangeInfo rangeInfo = mockDynamicRangeResult[rangeIdx];
            int count = rangeInfo.Count;
            WeightedPair minPair = sortedPairs[pairOffset];
            WeightedPair maxPair = sortedPairs[pairOffset + count - 1];
            long min = minPair.Value;
            long max = maxPair.Value;
            AssertTrue(rangeInfo.Min == min);
            AssertTrue(rangeInfo.Max == max);
            pairOffset += count;
        }

        // Weights of each range is over the rangeWeightTarget - exclude last range
        for (int i = 0; i < mockDynamicRangeResult.Count - 1; i++)
        {
            DynamicRangeUtil.DynamicRangeInfo rangeInfo = mockDynamicRangeResult[i];
            AssertTrue(rangeInfo.Weight >= rangeWeightTarget);
        }

        // Removing the last weight from a range brings it under the rangeWeightTarget - exclude last
        // range
        for (int pairOffset = 0, rangeIdx = 0; rangeIdx < mockDynamicRangeResult.Count - 1; rangeIdx++)
        {
            DynamicRangeUtil.DynamicRangeInfo rangeInfo = mockDynamicRangeResult[rangeIdx];
            int count = rangeInfo.Count;
            WeightedPair lastPair = sortedPairs[pairOffset + count - 1];
            long lastWeight = lastPair.Weight;
            pairOffset += count;
            AssertTrue(rangeInfo.Weight - lastWeight < rangeWeightTarget);
        }

        // Centroids for each range are correct
        for (int pairOffset = 0, rangeIdx = 0; rangeIdx < mockDynamicRangeResult.Count; rangeIdx++)
        {
            DynamicRangeUtil.DynamicRangeInfo rangeInfo = mockDynamicRangeResult[rangeIdx];
            int count = rangeInfo.Count;
            long accuValue = 0;
            for (int i = pairOffset; i < pairOffset + count; i++)
            {
                WeightedPair pair = sortedPairs[i];
                long value = pair.Value;
                accuValue += value;
            }

            pairOffset += count;
            AssertTrue(rangeInfo.Centroid == ((double)accuValue / count));
        }
    }

    private static void AssertDynamicNumericRangeResults(long[] values, long[] weights, int topN, long totalWeight, IList<DynamicRangeUtil.DynamicRangeInfo> expectedDynamicRangeResult)
    {
        IList<DynamicRangeUtil.DynamicRangeInfo> mockDynamicRangeResult = DynamicRangeUtil.ComputeDynamicNumericRanges(values, weights, values.Length, totalWeight, topN);
        AssertEquals(expectedDynamicRangeResult, mockDynamicRangeResult);
    }

    /// <summary>
    /// Holds parameters of a weighted pair.
    /// </summary>
    /// <param name="value">the value of the pair</param>
    /// <param name="weight">the weight of the pair</param>
    private record WeightedPair(long Value, long Weight)
    {
    }
}
