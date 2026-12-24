using Lucene.Tests.Util;

namespace Lucene.Util;

public class TestBitUtil : LuceneTestCase
{
    public virtual void TestIsZeroOrPowerOfTwo()
    {
        AssertTrue(BitUtil.IsZeroOrPowerOfTwo(0));
        for (int shift = 0; shift <= 31; ++shift)
        {
            AssertTrue(BitUtil.IsZeroOrPowerOfTwo(1 << shift));
        }

        AssertFalse(BitUtil.IsZeroOrPowerOfTwo(3));
        AssertFalse(BitUtil.IsZeroOrPowerOfTwo(5));
        AssertFalse(BitUtil.IsZeroOrPowerOfTwo(6));
        AssertFalse(BitUtil.IsZeroOrPowerOfTwo(7));
        AssertFalse(BitUtil.IsZeroOrPowerOfTwo(9));
        AssertFalse(BitUtil.IsZeroOrPowerOfTwo(int.MaxValue));
        AssertFalse(BitUtil.IsZeroOrPowerOfTwo(unchecked(int.MaxValue + 2)));
        AssertFalse(BitUtil.IsZeroOrPowerOfTwo(-1));
    }
}
