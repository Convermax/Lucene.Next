using Lucene.Tests.Util;
using Lucene.Util;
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

namespace Lucene.Store;
public abstract class BaseDataOutputTestCase<T> : LuceneTestCase
    where T: DataOutput
{
    protected abstract T NewInstance();
    protected abstract byte[] ToBytes(T instance);
    private delegate R IOBiFunction<T1, T2, R>(T1 t, T2 u);

    public virtual void TestRandomizedWrites()
    {
        T dst = NewInstance();
        System.IO.MemoryStream baos = new System.IO.MemoryStream();
        Lucene.Store.DataOutput @ref = new OutputStreamDataOutput(baos);
        long seed = Random().NextLong();
        int max = 50000;
        AddRandomData(dst, new Xoroshiro128PlusRandom(seed), max);
        AddRandomData(@ref, new Xoroshiro128PlusRandom(seed), max);
        AssertArrayEquals(baos.ToArray(), ToBytes(dst));
    }

    internal static IList<IOConsumer<Lucene.Store.DataInput>> AddRandomData(Lucene.Store.DataOutput dst, Random rnd, int maxAddCalls)
    {
        try
        {
            rnd = LuceneTestCase.NonAssertingRandom(rnd);
            IList<IOConsumer<Lucene.Store.DataInput>> reply = new List<IOConsumer<Lucene.Store.DataInput>>();
            for (int i = 0; i < maxAddCalls; i++)
            {
                reply.Add(RandomPicks.RandomFrom(rnd, GENERATORS)(dst, rnd));
            }

            return reply;
        }
        catch (Exception e)
        {
            throw new System.IO.IOException(nameof(Exception), e);
        }
    }

    private static readonly IList<IOBiFunction<Lucene.Store.DataOutput, Random, IOConsumer<Lucene.Store.DataInput>>> GENERATORS;
    static BaseDataOutputTestCase()
    {
        GENERATORS = new List<IOBiFunction<Lucene.Store.DataOutput, Random, IOConsumer<Lucene.Store.DataInput>>>();
        // writeByte/ readByte
        GENERATORS.Add(((dst, rnd) =>
        {
            byte value = (byte)(rnd.NextInt());
            dst.WriteByte(value);
            return ((src) => AssertEquals("readByte()", value, src.ReadByte()));
        }));
        // writeBytes/ readBytes (array and buffer version).
        GENERATORS.Add(((dst, rnd) =>
        {
            byte[] bytes = RandomBytes.RandomBytesOfLengthBetween(rnd, 0, 100);
            ByteBuffersDataOutput rdo = dst is ByteBuffersDataOutput ? (ByteBuffersDataOutput)(dst) : null;
            if (rnd.NextBoolean() && rdo != null)
            {
                rdo.WriteBytes(Special.ByteBuffer.Wrap(bytes));
            }
            else
            {
                dst.WriteBytes(bytes, bytes.Length);
            }

            bool useBuffersForRead = rnd.NextBoolean();
            return new IOConsumer<DataInput>((src) =>
            {
                byte[] read = new byte[bytes.Length];
                if (useBuffersForRead && src is ByteBuffersDataInput)
                {
                    ((ByteBuffersDataInput)(src)).ReadBytes(Special.ByteBuffer.Wrap(read), read.Length);
                    AssertArrayEquals("readBytes(Special.ByteBuffer)", bytes, read);
                }
                else
                {
                    src.ReadBytes(read, 0, read.Length);
                    AssertArrayEquals("readBytes(byte[])", bytes, read);
                }
            });
        }));
        // writeBytes/ readBytes (array + offset).
        GENERATORS.Add(((dst, rnd) =>
        {
            byte[] bytes = RandomBytes.RandomBytesOfLengthBetween(rnd, 0, 100);
            int off = RandomNumbers.RandomIntBetween(rnd, 0, bytes.Length);
            int len = RandomNumbers.RandomIntBetween(rnd, 0, bytes.Length - off);
            dst.WriteBytes(bytes, off, len);
            return new IOConsumer<DataInput>((DataInput src) =>
            {
                byte[] read = new byte[bytes.Length + off];
                src.ReadBytes(read, off, len);
                AssertArrayEquals("readBytes(byte[], off)", ArrayUtil.CopyOfSubArray(bytes, off, len + off), ArrayUtil.CopyOfSubArray(read, off, len + off));
            });
        }));
        GENERATORS.Add(((dst, rnd) =>
        {
            int v = rnd.NextInt();
            dst.WriteInt(v);
            return ((src) => AssertEquals("readInt()", v, src.ReadInt()));
        }));
        GENERATORS.Add(((dst, rnd) =>
        {
            long v = rnd.NextLong();
            dst.WriteLong(v);
            return ((src) => AssertEquals("readLong()", v, src.ReadLong()));
        }));
        GENERATORS.Add(((dst, rnd) =>
        {
            short v = (short)(rnd.NextInt());
            dst.WriteShort(v);
            return ((src) => AssertEquals("readShort()", v, src.ReadShort()));
        }));
        GENERATORS.Add(((dst, rnd) =>
        {
            int v = rnd.NextInt();
            dst.WriteVInt(v);
            return ((src) => AssertEquals("readVInt()", v, src.ReadVInt()));
        }));
        GENERATORS.Add(((dst, rnd) =>
        {
            int v = rnd.NextInt();
            dst.WriteZInt(v);
            return ((src) => AssertEquals("readZInt()", v, src.ReadZInt()));
        }));
        GENERATORS.Add(((dst, rnd) =>
        {
            long v = rnd.NextLong() & (-1L >>> 1);
            dst.WriteVLong(v);
            return ((src) => AssertEquals("readVLong()", v, src.ReadVLong()));
        }));
        GENERATORS.Add(((dst, rnd) =>
        {
            long v = rnd.NextLong();
            dst.WriteZLong(v);
            return ((src) => AssertEquals("readZLong()", v, src.ReadZLong()));
        }));
        GENERATORS.Add(((dst, rnd) =>
        {
            string v;
            if (rnd.NextInt(50) == 0)
            {
                // Occasionally a large blob.
                v = RandomStrings.RandomUnicodeOfLength(rnd, RandomNumbers.RandomIntBetween(rnd, 2048, 4096));
            }
            else
            {
                v = RandomStrings.RandomUnicodeOfLength(rnd, RandomNumbers.RandomIntBetween(rnd, 0, 10));
            }

            dst.WriteString(v);
            return ((src) => AssertEquals("readString()", v, src.ReadString()));
        }));
    }
}