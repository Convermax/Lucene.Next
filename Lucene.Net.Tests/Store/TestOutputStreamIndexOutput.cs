using Org.Apache.Lucene.Tests.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Store;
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
        Org.Apache.Lucene.Store.IndexOutput @out = new OutputStreamIndexOutput("test" + offset, "test", bos, 12);
        for (int i = 0; i < offset; i++)
        {
            @out.WriteByte((byte)(i));
        }

        @out.WriteShort((short)(12345));
        @out.WriteInt(1234567890);
        @out.WriteLong(1234567890123456789L);
        AssertEquals(offset + 14, @out.GetFilePointer());
        @out.Dispose();
        // read the primitives using ByteBuffer to ensure encoding in byte array is LE:
        ByteBuffer buf = ByteBuffer.Wrap(bos.ToByteArray()).Order(ByteOrder.LITTLE_ENDIAN);
        for (int i = 0; i < offset; i++)
        {
            AssertEquals(i, buf.Get());
        }

        AssertEquals(12345, buf.GetShort());
        AssertEquals(1234567890, buf.GetInt());
        AssertEquals(1234567890123456789L, buf.GetLong());
        AssertEquals(0, buf.Remaining());
    }
}