using Lucene.Tests.Util;

namespace Lucene.Util;

public class TestBytesRef : LuceneTestCase
{
    public virtual void TestEmpty()
    {
        BytesRef b = new BytesRef();
        AssertEquals(BytesRef.EMPTY_BYTES, b.bytes);
        AssertEquals(0, b.offset);
        AssertEquals(0, b.length);
    }

    public virtual void TestFromBytes()
    {
        byte[] bytes = new byte[]
        {
            (byte)('a'),
            (byte)('b'),
            (byte)('c'),
            (byte)('d')
        };
        BytesRef b = new BytesRef(bytes);
        AssertEquals(bytes, b.bytes);
        AssertEquals(0, b.offset);
        AssertEquals(4, b.length);
        BytesRef b2 = new BytesRef(bytes, 1, 3);
        AssertEquals("bcd", b2.Utf8ToString());
        AssertFalse(b.Equals(b2));
    }

    public virtual void TestFromChars()
    {
        for (int i = 0; i < 100; i++)
        {
            string s = TestUtil.RandomUnicodeString(Random());
            string s2 = new BytesRef(s).Utf8ToString();
            AssertEquals(s, s2);
        }

        // only for 4.x
        AssertEquals("\uffff", new BytesRef("\uffff").Utf8ToString());
    }

    public virtual void TestInvalidDeepCopy()
    {
        BytesRef from = new BytesRef(new byte[] { 1, 2 });
        // now invalid
        from.offset += 1;
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), (() =>
        {
            BytesRef.DeepCopyOf(from);
        }));
    }
}
