using J2N;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Codecs.Compressing;

public abstract class AbstractTestCompressionMode : LuceneTestCase
{
    internal CompressionMode mode;
    internal static byte[] RandomArray(Random random)
    {
        int bigsize = TEST_NIGHTLY ? 192 * 1024 : 33 * 1024;
        int max = random.NextBoolean() ? random.NextInt(4) : random.NextInt(255);
        int length = random.NextBoolean() ? random.NextInt(20) : random.NextInt(bigsize);
        return RandomArray(random, length, max);
    }

    internal static byte[] RandomArray(Random random, int length, int max)
    {
        byte[] arr = new byte[length];
        for (int i = 0; i < arr.Length; ++i)
        {
            arr[i] = (byte)(RandomNumbers.RandomIntBetween(random, 0, max));
        }

        return arr;
    }

    internal virtual byte[] Compress(byte[] decompressed, int off, int len)
    {
        Compressor compressor = mode.NewCompressor();
        return Compress(compressor, decompressed, off, len);
    }

    internal static byte[] Compress(Compressor compressor, byte[] decompressed, int off, int len)
    {
        // should be enough
        byte[] compressed = new byte[len * 3 + 16];
        Special.ByteBuffer bb = Special.ByteBuffer.Wrap(decompressed);
        ByteBuffersDataInput input = new ByteBuffersDataInput(DummyArrays.AsList(bb)).Slice(off, len);
        ByteArrayDataOutput @out = new ByteArrayDataOutput(compressed);
        compressor.Compress(input, @out);
        int compressedLen = @out.GetPosition();
        return ArrayUtil.CopyOfSubArray(compressed, 0, compressedLen);
    }

    internal virtual byte[] Decompress(byte[] compressed, int originalLength)
    {
        Decompressor decompressor = mode.NewDecompressor();
        return Decompress(decompressor, compressed, originalLength);
    }

    /// <summary>
    /// Checks that a preset-dict block header with the given lengths is rejected as corrupt.
    /// </summary>
    internal virtual void AssertCorruptHeader(int originalLength, int dictLength, int blockLength)
    {
        byte[] header = new byte[10];
        ByteArrayDataOutput @out = new ByteArrayDataOutput(header);
        @out.WriteVInt(dictLength);
        @out.WriteVInt(blockLength);
        byte[] compressed = ArrayUtil.CopyOfSubArray(header, 0, @out.GetPosition());
        ExpectThrows<CorruptIndexException>(typeof(CorruptIndexException), () => Decompress(compressed, originalLength));
    }

    internal static byte[] Decompress(Decompressor decompressor, byte[] compressed, int originalLength)
    {
        BytesRef bytes = new BytesRef();
        decompressor.Decompress(new ByteArrayDataInput(compressed), originalLength, 0, originalLength, bytes);
        return BytesRef.DeepCopyOf(bytes).bytes;
    }

    internal virtual byte[] Decompress(byte[] compressed, int originalLength, int offset, int length)
    {
        Decompressor decompressor = mode.NewDecompressor();
        BytesRef bytes = new BytesRef();
        decompressor.Decompress(new ByteArrayDataInput(compressed), originalLength, offset, length, bytes);
        return BytesRef.DeepCopyOf(bytes).bytes;
    }

    public virtual void TestDecompress()
    {
        Random random = Random();
        int iterations = AtLeast(random, 3);
        for (int i = 0; i < iterations; ++i)
        {
            byte[] decompressed = RandomArray(random);
            int off = random.NextBoolean() ? 0 : TestUtil.NextInt(random, 0, decompressed.Length);
            int len = random.NextBoolean() ? decompressed.Length - off : TestUtil.NextInt(random, 0, decompressed.Length - off);
            byte[] compressed = Compress(decompressed, off, len);
            byte[] restored = Decompress(compressed, len);
            AssertArrayEquals(ArrayUtil.CopyOfSubArray(decompressed, off, off + len), restored);
        }
    }

    public virtual void TestPartialDecompress()
    {
        Random random = Random();
        int iterations = AtLeast(random, 3);
        for (int i = 0; i < iterations; ++i)
        {
            byte[] decompressed = RandomArray(random);
            byte[] compressed = Compress(decompressed, 0, decompressed.Length);
            int offset, length;
            if (decompressed.Length == 0)
            {
                offset = length = 0;
            }
            else
            {
                offset = random.NextInt(decompressed.Length);
                length = random.NextInt(decompressed.Length - offset);
            }

            byte[] restored = Decompress(compressed, decompressed.Length, offset, length);
            AssertArrayEquals(ArrayUtil.CopyOfSubArray(decompressed, offset, offset + length), restored);
        }
    }

    public virtual byte[] Test(byte[] decompressed)
    {
        return Test(decompressed, 0, decompressed.Length);
    }

    public virtual byte[] Test(byte[] decompressed, int off, int len)
    {
        byte[] compressed = Compress(decompressed, off, len);
        byte[] restored = Decompress(compressed, len);
        AssertEquals(len, restored.Length);
        return compressed;
    }

    public virtual void TestEmptySequence()
    {
        Test(new byte[0]);
    }

    public virtual void TestShortSequence()
    {
        Test(new byte[] { (byte)(Random().NextInt(256)) });
    }

    public virtual void TestIncompressible()
    {
        byte[] decompressed = new byte[RandomNumbers.RandomIntBetween(Random(), 20, 256)];
        for (int i = 0; i < decompressed.Length; ++i)
        {
            decompressed[i] = (byte)(i);
        }

        Test(decompressed);
    }

    public virtual void TestConstant()
    {
        byte[] decompressed = new byte[TestUtil.NextInt(Random(), 1, 10000)];
        DummyArrays.Fill(decompressed, (byte)(Random().NextInt()));
        Test(decompressed);
    }

    public virtual void TestExtremelyLargeInput()
    {
        // 16MB
        byte[] decompressed = new byte[1 << 24];
        for (int i = 0; i < decompressed.Length; ++i)
        {
            decompressed[i] = (byte)((i & 0x0F));
        }

        Test(decompressed);
    }
}
