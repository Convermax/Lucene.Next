using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Store;

public abstract class BaseDataOutputTestCase<T> : LuceneTestCase
    where T : DataOutput
{
    protected abstract T NewInstance();
    protected abstract byte[] ToBytes(T instance);
    private delegate R IOBiFunction<T1, T2, R>(T1 t, T2 u);

    public virtual void TestRandomizedWrites()
    {
        T dst = NewInstance();
        MemoryStream baos = new MemoryStream();
        DataOutput @ref = new OutputStreamDataOutput(baos);
        long seed = Random().NextLong();
        int max = 50000;
        AddRandomData(dst, new Xoroshiro128PlusRandom(seed), max);
        AddRandomData(@ref, new Xoroshiro128PlusRandom(seed), max);
        AssertArrayEquals(baos.ToArray(), ToBytes(dst));
    }

    internal static IList<IOConsumer<DataInput>> AddRandomData(DataOutput dst, Random rnd, int maxAddCalls)
    {
        try
        {
            rnd = LuceneTestCase.NonAssertingRandom(rnd);
            IList<IOConsumer<DataInput>> reply = new List<IOConsumer<DataInput>>();
            for (int i = 0; i < maxAddCalls; i++)
            {
                reply.Add(RandomPicks.RandomFrom(rnd, Generators)(dst, rnd));
            }

            return reply;
        }
        catch (Exception e)
        {
            throw new IOException(nameof(Exception), e);
        }
    }

    private static readonly IList<IOBiFunction<DataOutput, Random, IOConsumer<DataInput>>> Generators;
    static BaseDataOutputTestCase()
    {
        Generators = new List<IOBiFunction<DataOutput, Random, IOConsumer<DataInput>>>();
        // writeByte/ readByte
        Generators.Add((dst, rnd) =>
        {
            byte value = (byte)rnd.NextInt();
            dst.WriteByte(value);
            return (src) => AssertEquals("readByte()", value, src.ReadByte());
        });
        // writeBytes/ readBytes (array and buffer version).
        Generators.Add((dst, rnd) =>
        {
            byte[] bytes = RandomBytes.RandomBytesOfLengthBetween(rnd, 0, 100);
            ByteBuffersDataOutput rdo = dst is ByteBuffersDataOutput ? (ByteBuffersDataOutput)dst : null;
            if (rnd.NextBoolean() && rdo != null)
            {
                rdo.WriteBytes(ByteBuffer.Wrap(bytes));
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
                    ((ByteBuffersDataInput)src).ReadBytes(ByteBuffer.Wrap(read), read.Length);
                    AssertArrayEquals("readBytes(ByteBuffer)", bytes, read);
                }
                else
                {
                    src.ReadBytes(read, 0, read.Length);
                    AssertArrayEquals("readBytes(byte[])", bytes, read);
                }
            });
        });
        // writeBytes/ readBytes (array + offset).
        Generators.Add((dst, rnd) =>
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
        });
        Generators.Add((dst, rnd) =>
        {
            int v = rnd.NextInt();
            dst.WriteInt(v);
            return (src) => AssertEquals("readInt()", v, src.ReadInt());
        });
        Generators.Add((dst, rnd) =>
        {
            long v = rnd.NextLong();
            dst.WriteLong(v);
            return (src) => AssertEquals("readLong()", v, src.ReadLong());
        });
        Generators.Add((dst, rnd) =>
        {
            short v = (short)rnd.NextInt();
            dst.WriteShort(v);
            return (src) => AssertEquals("readShort()", v, src.ReadShort());
        });
        Generators.Add((dst, rnd) =>
        {
            int v = rnd.NextInt();
            dst.WriteVInt(v);
            return (src) => AssertEquals("readVInt()", v, src.ReadVInt());
        });
        Generators.Add((dst, rnd) =>
        {
            int v = rnd.NextInt();
            dst.WriteZInt(v);
            return (src) => AssertEquals("readZInt()", v, src.ReadZInt());
        });
        Generators.Add((dst, rnd) =>
        {
            long v = rnd.NextLong() & (-1L >>> 1);
            dst.WriteVLong(v);
            return (src) => AssertEquals("readVLong()", v, src.ReadVLong());
        });
        Generators.Add((dst, rnd) =>
        {
            long v = rnd.NextLong();
            dst.WriteZLong(v);
            return (src) => AssertEquals("readZLong()", v, src.ReadZLong());
        });
        Generators.Add((dst, rnd) =>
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
            return (src) => AssertEquals("readString()", v, src.ReadString());
        });
    }
}
