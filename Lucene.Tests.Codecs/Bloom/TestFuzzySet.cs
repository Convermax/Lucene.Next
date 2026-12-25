using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Codecs.Bloom;

public class TestFuzzySet : LuceneTestCase
{
    private const float TargetFpp = 0.1023F;
    private const int SafeValueCount = 1_000_000;

    private static double ObservedFalsePositiveRate(FuzzySet set)
    {
        for (int i = 0; i < 1000; i++)
        {
            set.AddValue(new BytesRef("present-" + i));
        }

        int maybes = 0;
        for (int i = 0; i < 1000; i++)
        {
            if (set.Contains(new BytesRef("absent-" + i)) == FuzzySet.ContainsResult.Maybe)
            {
                maybes++;
            }
        }

        return (double)maybes / 1000;
    }

    private static void AssertRejectsAbsentValues(string desc, FuzzySet set)
    {
        double fpp = ObservedFalsePositiveRate(set);
        AssertTrue(desc + " answered MAYBE for " + (fpp * 100) + "% of absent values; set=" + set, fpp < 0.5);
    }

    private static void AssertNotSmallerThanSafeBaseline(string desc, FuzzySet set)
    {
        FuzzySet baseline = FuzzySet.CreateOptimalSet(SafeValueCount, TargetFpp);
        AssertTrue(desc + " allocated " + set.RamBytesUsed() + " bytes, less than the " + baseline.RamBytesUsed() + " bytes used for only " + SafeValueCount + " values; set=" + set, set.RamBytesUsed() >= baseline.RamBytesUsed());
    }

    public virtual void TestCreateOptimalSetDoesNotOverflow()
    {
        foreach (int valueCount in new int[] { 226_505_854, int.MaxValue })
        {
            FuzzySet set = FuzzySet.CreateOptimalSet(valueCount, TargetFpp);
            AssertNotSmallerThanSafeBaseline("createOptimalSet(" + valueCount + ")", set);
            AssertRejectsAbsentValues("createOptimalSet(" + valueCount + ")", set);
        }
    }

    public virtual void TestCreateSetBasedOnMaxMemoryDoesNotOverflow()
    {
        int maxNumBytes = 1 << 28;
        FuzzySet set = FuzzySet.CreateSetBasedOnMaxMemory(maxNumBytes);
        FuzzySet baseline = FuzzySet.CreateSetBasedOnMaxMemory(1 << 20);
        AssertTrue("createSetBasedOnMaxMemory(" + maxNumBytes + ") allocated " + set.RamBytesUsed() + " bytes, less than the " + baseline.RamBytesUsed() + " bytes used for a 1MB budget; set=" + set, set.RamBytesUsed() >= baseline.RamBytesUsed());
        // Clamping must not overshoot the requested budget. Slack covers the backing long[] header.
        AssertTrue("createSetBasedOnMaxMemory(" + maxNumBytes + ") allocated " + set.RamBytesUsed() + " bytes; set=" + set, set.RamBytesUsed() <= maxNumBytes + 64);
        AssertRejectsAbsentValues("createSetBasedOnMaxMemory(" + maxNumBytes + ")", set);
    }

    public virtual void TestHashCountIsNeverZero()
    {
        float targetFpp = 0.9F;
        FuzzySet set = FuzzySet.CreateOptimalSet(SafeValueCount, targetFpp);
        AssertRejectsAbsentValues("createOptimalSet(" + SafeValueCount + ", " + targetFpp + ")", set);
    }

    public virtual void TestUsableBitSetSizesCanAllBeIncremented()
    {
        foreach (int usableBitSetSize in FuzzySet.usableBitSetSizes)
        {
            AssertTrue("usableBitSetSizes entry " + usableBitSetSize + " overflows when incremented", usableBitSetSize + 1 > 0);
        }
    }
}
