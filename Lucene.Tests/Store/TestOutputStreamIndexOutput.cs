using J2N;
using J2N.IO;
using Lucene.Tests.Util;

namespace Lucene.Store;

public class TestOutputStreamIndexOutput : LuceneTestCase
{
    public virtual void TestDataTypes()
    {
        for (int i = 0; i < 12; i++)
        {
            DoTestDataTypes(i);
        }
    }

    private void DoTestDataTypes(int offset)
    {
        System.IO.MemoryStream bos = new System.IO.MemoryStream();
        Lucene.Store.IndexOutput @out = new OutputStreamIndexOutput("test" + offset, "test", bos, 12);
        for (int i = 0; i < offset; i++)
        {
            @out.WriteByte((byte)(i));
        }

        @out.WriteShort((short)(12345));
        @out.WriteInt(1234567890);
        @out.WriteLong(1234567890123456789L);
        AssertEquals(offset + 14, @out.GetFilePointer());
        @out.Dispose();
        // read the primitives using Special.ByteBuffer to ensure encoding in byte array is LE:
        Special.ByteBuffer buf = Special.ByteBuffer.Wrap(bos.ToArray()).Order(ByteOrder.LittleEndian);
        for (int i = 0; i < offset; i++)
        {
            AssertEquals(i, buf.Get());
        }

        AssertEquals(12345, buf.GetShort());
        AssertEquals(1234567890, buf.GetInt());
        AssertEquals(1234567890123456789L, buf.GetLong());
        AssertEquals(0, buf.Remaining);
    }
}
