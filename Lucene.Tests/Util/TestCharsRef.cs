using System.Text;
using J2N;
using J2N.Text;
using Lucene.Tests.Util;

namespace Lucene.Util;
public class TestCharsRef : LuceneTestCase
{

    public virtual void TestAppend()
    {
        CharsRefBuilder @ref = new CharsRefBuilder();
        StringBuilder builder = new StringBuilder();
        int numStrings = AtLeast(10);
        for (int i = 0; i < numStrings; i++)
        {
            char[] charArray = TestUtil.RandomRealisticUnicodeString(Random(), 1, 100).ToCharArray();
            int offset = Random().NextInt(charArray.Length);
            int length = charArray.Length - offset;
            builder.Append(charArray, offset, length);
            @ref.Append(charArray, offset, length);
        }

        AssertEquals(builder.ToString(), @ref.Get().ToString());
    }

    public virtual void TestCopy()
    {
        int numIters = AtLeast(10);
        for (int i = 0; i < numIters; i++)
        {
            CharsRefBuilder @ref = new CharsRefBuilder();
            char[] charArray = TestUtil.RandomRealisticUnicodeString(Random(), 1, 100).ToCharArray();
            int offset = Random().NextInt(charArray.Length);
            int length = charArray.Length - offset;
            string str = new string (charArray, offset, length);
            @ref.CopyChars(charArray, offset, length);
            AssertEquals(str, @ref.ToString());
        }
    }

    // LUCENE-3590: fix charsequence to fully obey interface
    public virtual void TestCharSequenceCharAt()
    {
        CharsRef c = new CharsRef("abc");
        AssertEquals('b', c.CharAt(1));
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), (() =>
        {
            c.CharAt(-1);
        }));
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), (() =>
        {
            c.CharAt(3);
        }));
    }

    // LUCENE-3590: fix off-by-one in subsequence, and fully obey interface
    // LUCENE-4671: fix subSequence
    public virtual void TestCharSequenceSubSequence()
    {
        CharsRef[] sequences = new[]
        {
            new CharsRef("abc"),
            new CharsRef("0abc".ToCharArray(), 1, 3),
            new CharsRef("abc0".ToCharArray(), 0, 3),
            new CharsRef("0abc0".ToCharArray(), 1, 3)
        };
        foreach (CharsRef c in sequences)
        {
            DoTestSequence(c);
        }
    }

    private void DoTestSequence(ICharSequence c)
    {
        // slice
        AssertEquals("a", c.SubSequence(0, 1).ToString());
        // mid subsequence
        AssertEquals("b", c.SubSequence(1, 2).ToString());
        // end subsequence
        AssertEquals("bc", c.SubSequence(1, 3).ToString());
        // empty subsequence
        AssertEquals("", c.SubSequence(0, 0).ToString());
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), (() =>
        {
            c.SubSequence(-1, 1);
        }));
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), (() =>
        {
            c.SubSequence(0, -1);
        }));
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), (() =>
        {
            c.SubSequence(0, 4);
        }));
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), (() =>
        {
            c.SubSequence(2, 1);
        }));
    }

    public virtual void TestInvalidDeepCopy()
    {
        CharsRef from = new CharsRef(new char[] { 'a', 'b' }, 0, 2);
        // now invalid
        from.offset += 1;
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), (() =>
        {
            CharsRef.DeepCopyOf(from);
        }));
    }
}