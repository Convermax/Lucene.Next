using Lucene.Tests.Util;

namespace Lucene.Util;

public class TestIntsRef : LuceneTestCase
{
    public virtual void TestEmpty()
    {
        IntsRef i = new IntsRef();
        AssertEquals(IntsRef.EmptyInts, i.Ints);
        AssertEquals(0, i.Offset);
        AssertEquals(0, i.Length);
    }

    public virtual void TestFromInts()
    {
        int[] ints = new int[]
        {
            1,
            2,
            3,
            4
        };
        IntsRef i = new IntsRef(ints, 0, 4);
        AssertEquals(ints, i.Ints);
        AssertEquals(0, i.Offset);
        AssertEquals(4, i.Length);
        IntsRef i2 = new IntsRef(ints, 1, 3);
        AssertEquals(new IntsRef(new int[] { 2, 3, 4 }, 0, 3), i2);
        AssertFalse(i.Equals(i2));
    }

    public virtual void TestInvalidDeepCopy()
    {
        IntsRef from = new IntsRef(new int[] { 1, 2 }, 0, 2);
        // now invalid
        from.Offset += 1;
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), () =>
        {
            IntsRef.DeepCopyOf(from);
        });
    }
}
