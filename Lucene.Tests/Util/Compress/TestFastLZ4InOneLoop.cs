using Lucene.Store;
using Lucene.Tests.Util;

namespace Lucene.Util.Compress;

/// <summary>
/// Our own: <see cref="LZ4.FastCompressionHashTable"/> compresses in a loop that Java does not have. It has to write what the general loop writes when
/// that asks Java's table byte by byte, whatever earlier inputs have left in the table.
/// </summary>
public class TestFastLZ4InOneLoop : LuceneTestCase
{
    // The library's table, asked byte by byte, does not do as a model: in tests it reads numbers in a random byte order
    private sealed class JavasTable : LZ4.HashTable
    {
        private byte[] bytes;
        private int start;
        private int hashLog;
        private int[] places;

        internal override void Reset(byte[] b, int off, int len)
        {
            bytes = b;
            start = off;
            // 16 KB: 8,192 places of 16 bits or 4,096 of 32
            int log = len - LZ4.LastLiterals < 1 << 16 ? 13 : 12;
            if (log != hashLog)
            {
                hashLog = log;
                places = new int[1 << log];
            }
        }

        internal override void InitDictionary(int dictLen)
        {
            for (int i = 0; i < dictLen; i++)
            {
                places[Hash(start + i)] = i;
            }
        }

        internal override int Get(int off)
        {
            int hash = Hash(off), found = start + places[hash];
            places[hash] = off - start;
            return found < off && off - found < LZ4.MaxDistance && BitConverter.ToInt32(bytes, found) == BitConverter.ToInt32(bytes, off) ? found : -1;
        }

        internal override int Previous(int off) => -1;

        internal override bool AssertReset() => true;

        private int Hash(int off) => (BitConverter.ToInt32(bytes, off) * -1640531535) >>> (32 - hashLog);
    }

    private readonly LZ4.HashTable oneLoop = new LZ4.FastCompressionHashTable();
    private readonly LZ4.HashTable byteByByte = new JavasTable();

    public virtual void TestAllShortLengths()
    {
        for (int len = 0; len < 80; len++)
        {
            for (int alphabet = 1; alphabet <= 4; alphabet++)
            {
                Check(len, alphabet, 0);
                Check(len, alphabet, TestUtil.NextInt(Random(), 1, 70));
            }
        }
    }

    public virtual void TestManyInputsWithOneTable()
    {
        int iters = AtLeast(400);
        for (int i = 0; i < iters; i++)
        {
            int len = Random().NextInt(1 << TestUtil.NextInt(Random(), 1, 15));
            int dictLen = Random().NextBoolean() ? 0 : Random().NextInt(1 << TestUtil.NextInt(Random(), 1, 13));
            Check(len, 1 << TestUtil.NextInt(Random(), 0, 8), dictLen);
        }
    }

    public virtual void TestAroundTheLargestSmallTable()
    {
        // up to 65,540 bytes the table has 16 bits for a place, then 32
        for (int total = (1 << 16) - 3; total < (1 << 16) + 12; total++)
        {
            int dictLen = Random().NextBoolean() ? 0 : Random().NextInt(1 << 15);
            Check(total - dictLen, 1 << TestUtil.NextInt(Random(), 1, 8), dictLen);
        }

        Check(300_000, 3, LZ4.MaxDistance);
        Check(300_000, 256, 1000);
        Check(1000, 2, 0);
    }

    private void Check(int len, int alphabet, int dictLen)
    {
        int offset = Random().NextInt(10);
        byte[] bytes = new byte[offset + dictLen + len + Random().NextInt(3)];
        // runs and repetitions of all lengths between bytes that never were there
        for (int i = 0; i < bytes.Length;)
        {
            int count = Math.Min(bytes.Length - i, 1 + Random().NextInt(1 << TestUtil.NextInt(Random(), 0, 10)));
            int back = i == 0 || Random().NextInt(3) == 0 ? 0 : 1 + Random().NextInt(Math.Min(i, 70_000));
            for (int end = i + count; i < end; i++)
            {
                bytes[i] = back == 0 ? (byte)Random().NextInt(alphabet) : bytes[i - back];
            }
        }

        ByteBuffersDataOutput expected = new ByteBuffersDataOutput(), actual = new ByteBuffersDataOutput();
        LZ4.CompressWithDictionary(bytes, offset, dictLen, len, expected, byteByByte);
        LZ4.CompressWithDictionary(bytes, offset, dictLen, len, actual, oneLoop);
        byte[] compressed = actual.ToArrayCopy();
        AssertArrayEquals(expected.ToArrayCopy(), compressed);
        byte[] restored = new byte[dictLen + len];
        Array.Copy(bytes, offset, restored, 0, dictLen);
        AssertEquals(dictLen + len, LZ4.Decompress(compressed, len, restored, dictLen));
        AssertArrayEquals(ArrayUtil.CopyOfSubArray(bytes, offset, offset + dictLen + len), restored);
    }
}
