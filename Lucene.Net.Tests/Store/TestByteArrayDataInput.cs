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
public class TestByteArrayDataInput : LuceneTestCase
{
    public virtual void TestBasic()
    {
        byte[] bytes = new byte[]
        {
            1,
            65
        };
        ByteArrayDataInput @in = new ByteArrayDataInput(bytes);
        AssertEquals("A", @in.ReadString());
        AssertTrue(@in.Eof());
        bytes = new byte[]
        {
            1,
            1,
            65
        };
        @in.Reset(bytes, 1, 2);
        AssertEquals("A", @in.ReadString());
        AssertTrue(@in.Eof());
    }

    public virtual void TestDatatypes()
    {
        // write some primitives using ByteArrayDataOutput:
        byte[] bytes = new byte[32];
        ByteArrayDataOutput @out = new ByteArrayDataOutput(bytes);
        @out.WriteByte((byte)(43));
        @out.WriteShort((short)(12345));
        @out.WriteInt(1234567890);
        @out.WriteLong(1234567890123456789L);
        int size = @out.GetPosition();
        AssertEquals(15, size);
        // read the primitives using ByteBuffer to ensure encoding in byte array is LE:
        ByteBuffer buf = ByteBuffer.Wrap(bytes, 0, size).Order(ByteOrder.LITTLE_ENDIAN);
        AssertEquals(43, buf.Get());
        AssertEquals(12345, buf.GetShort());
        AssertEquals(1234567890, buf.GetInt());
        AssertEquals(1234567890123456789L, buf.GetLong());
        AssertEquals(0, buf.Remaining());
        // read the primitives using ByteArrayDataInput:
        ByteArrayDataInput @in = new ByteArrayDataInput(bytes, 0, size);
        AssertEquals(43, @in.ReadByte());
        AssertEquals(12345, @in.ReadShort());
        AssertEquals(1234567890, @in.ReadInt());
        AssertEquals(1234567890123456789L, @in.ReadLong());
        AssertTrue(@in.Eof());
    }
}