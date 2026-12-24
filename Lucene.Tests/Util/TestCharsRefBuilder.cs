using J2N;
using J2N.Text;
using Lucene.Tests.Util;

namespace Lucene.Util;

public class TestCharsRefBuilder : LuceneTestCase
{
    public virtual void TestAppend()
    {
        string s = TestUtil.RandomUnicodeString(Random(), 100);
        CharsRefBuilder builder = new CharsRefBuilder();
        while (builder.Length() < s.Length)
        {
            if (Random().NextBoolean())
            {
                builder.Append(s.CharAt(builder.Length()));
            }
            else
            {
                int start = builder.Length();
                int end = TestUtil.NextInt(Random(), start, s.Length);
                if (Random().NextBoolean())
                {
                    builder.Append(s.SubstringFromTo(start, end));
                }
                else
                {
                    builder.Append(s, start, end);
                }
            }
        }

        AssertEquals(s, builder.ToString());
    }

    public virtual void TestAppendNull()
    {
        CharsRefBuilder builder = new CharsRefBuilder();
        builder.Append((ICharSequence)null);
        builder.Append((ICharSequence)(null), 1, 3);
        AssertEquals("nullnull", builder.ToString());
    }
}
