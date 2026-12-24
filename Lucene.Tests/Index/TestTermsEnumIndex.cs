using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestTermsEnumIndex : LuceneTestCase
{
    public virtual void TestPrefix8ToComparableUnsignedLong()
    {
        byte[] b = new byte[]
        {
            1,
            2,
            3,
            4,
            5,
            6,
            7,
            8,
            9,
            10,
            11,
            12
        };
        AssertEquals(0L, TermsEnumIndex.Prefix8ToComparableUnsignedLong(new BytesRef(b, 1, 0)));
        AssertEquals(4L << 56, TermsEnumIndex.Prefix8ToComparableUnsignedLong(new BytesRef(b, 3, 1)));
        AssertEquals((4L << 56) | (5L << 48), TermsEnumIndex.Prefix8ToComparableUnsignedLong(new BytesRef(b, 3, 2)));
        AssertEquals((4L << 56) | (5L << 48) | (6L << 40), TermsEnumIndex.Prefix8ToComparableUnsignedLong(new BytesRef(b, 3, 3)));
        AssertEquals((4L << 56) | (5L << 48) | (6L << 40) | (7L << 32), TermsEnumIndex.Prefix8ToComparableUnsignedLong(new BytesRef(b, 3, 4)));
        AssertEquals((4L << 56) | (5L << 48) | (6L << 40) | (7L << 32) | (8L << 24), TermsEnumIndex.Prefix8ToComparableUnsignedLong(new BytesRef(b, 3, 5)));
        AssertEquals((4L << 56) | (5L << 48) | (6L << 40) | (7L << 32) | (8L << 24) | (9L << 16), TermsEnumIndex.Prefix8ToComparableUnsignedLong(new BytesRef(b, 3, 6)));
        AssertEquals((4L << 56) | (5L << 48) | (6L << 40) | (7L << 32) | (8L << 24) | (9L << 16) | (10L << 8), TermsEnumIndex.Prefix8ToComparableUnsignedLong(new BytesRef(b, 3, 7)));
        AssertEquals((4L << 56) | (5L << 48) | (6L << 40) | (7L << 32) | (8L << 24) | (9L << 16) | (10L << 8) | 11L, TermsEnumIndex.Prefix8ToComparableUnsignedLong(new BytesRef(b, 3, 8)));
        AssertEquals((4L << 56) | (5L << 48) | (6L << 40) | (7L << 32) | (8L << 24) | (9L << 16) | (10L << 8) | 11L, TermsEnumIndex.Prefix8ToComparableUnsignedLong(new BytesRef(b, 3, 9)));
    }
}
