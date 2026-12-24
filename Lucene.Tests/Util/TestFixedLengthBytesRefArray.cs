using J2N;
using Lucene.Tests.Util;

namespace Lucene.Util;

public class TestFixedLengthBytesRefArray : LuceneTestCase
{
    public virtual void TestBasic()
    {
        FixedLengthBytesRefArray a = new FixedLengthBytesRefArray(sizeof(int));
        int numValues = 100;
        for (int i = 0; i < numValues; i++)
        {
            byte[] bytes = new byte[]
            {
                0,
                0,
                0,
                (byte)((10 - i))
            };
            a.Append(new BytesRef(bytes));
        }

        BytesRefIterator iterator = a.GetEnumerator(Comparator.NaturalOrder<BytesRef>());
        BytesRef last = null;
        int count = 0;
        while (true)
        {
            BytesRef bytes = iterator.Next();
            if (bytes == null)
            {
                break;
            }

            if (last != null)
            {
                AssertTrue("count=" + count + " last=" + last + " bytes=" + bytes, last.CompareTo(bytes) < 0);
            }

            last = BytesRef.DeepCopyOf(bytes);
            count++;
        }

        AssertEquals(numValues, count);
    }

    public virtual void TestRandom()
    {
        int length = TestUtil.NextInt(Random(), 4, 10);
        int count = AtLeast(10000);
        BytesRef[] values = new BytesRef[count];
        BytesRef scratch = new BytesRef();
        scratch.length = length;
        FixedLengthBytesRefArray a = new FixedLengthBytesRefArray(length);
        for (int i = 0; i < count; i++)
        {
            BytesRef value = new BytesRef(new byte[length]);
            Random().NextBytes(value.bytes);
            values[i] = value;
            a.Append(value);
        }

        for (int i = 0; i < count; i++)
        {
            AssertEquals(values[i], a.Get(scratch, i));
        }

        DummyArrays.Sort(values);
        BytesRefIterator iterator = a.GetEnumerator(Comparator.NaturalOrder<BytesRef>());
        for (int i = 0; i < count; i++)
        {
            BytesRef next = iterator.Next();
            AssertNotNull(next);
            AssertEquals(values[i], next);
        }
    }
}
