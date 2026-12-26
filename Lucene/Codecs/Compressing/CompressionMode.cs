using System.Globalization;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Compress;

namespace Lucene.Codecs.Compressing;

/// <summary>
/// A compression mode. Tells how much effort should be spent on compression and decompression of
/// stored fields.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class CompressionMode
{
    /// <summary>
    /// A compression mode that trades compression ratio for speed. Although the compression ratio
    /// might remain high, compression and decompression are very fast. Use this mode with indices that
    /// have a high update rate but should be able to load documents from disk quickly.
    /// </summary>
    public static readonly CompressionMode Fast = new AnonymousCompressionMode();
    private sealed class AnonymousCompressionMode : CompressionMode
    {
        public override Compressor NewCompressor()
        {
            return new LZ4FastCompressor();
        }

        public override Decompressor NewDecompressor()
        {
            return Lz4Decompressor;
        }

        public override string ToString()
        {
            return "FAST";
        }
    }

    /// <summary>
    /// A compression mode that trades speed for compression ratio. Although compression and
    /// decompression might be slow, this compression mode should provide a good compression ratio.
    /// This mode might be interesting if/when your index size is much bigger than your OS cache.
    /// </summary>
    public static readonly CompressionMode HighCompression = new AnonymousCompressionMode1();
    private sealed class AnonymousCompressionMode1 : CompressionMode
    {
        public override Compressor NewCompressor()
        {
            // notes:
            // 3 is the highest level that doesn't have lazy match evaluation
            // 6 is the default, higher than that is just a waste of cpu
            return new DeflateCompressor(6);
        }

        public override Decompressor NewDecompressor()
        {
            return new DeflateDecompressor();
        }

        public override string ToString()
        {
            return "HIGH_COMPRESSION";
        }
    }

    /// <summary>
    /// This compression mode is similar to <see cref="Fast"/> but it spends more time compressing in order
    /// to improve the compression ratio. This compression mode is best used with indices that have a
    /// low update rate but should be able to load documents from disk quickly.
    /// </summary>
    public static readonly CompressionMode FastDecompression = new AnonymousCompressionMode2();
    private sealed class AnonymousCompressionMode2 : CompressionMode
    {
        public override Compressor NewCompressor()
        {
            return new LZ4HighCompressor();
        }

        public override Decompressor NewDecompressor()
        {
            return Lz4Decompressor;
        }

        public override string ToString()
        {
            return "FAST_DECOMPRESSION";
        }
    }

    /// <summary>
    /// Sole constructor.
    /// </summary>
    protected CompressionMode()
    {
    }

    /// <summary>
    /// Create a new <see cref="Compressor"/> instance.
    /// </summary>
    public abstract Compressor NewCompressor();
    /// <summary>
    /// Create a new <see cref="Decompressor"/> instance.
    /// </summary>
    public abstract Decompressor NewDecompressor();
    private static readonly Decompressor Lz4Decompressor = new AnonymousDecompressor();
    private sealed class AnonymousDecompressor : Decompressor
    {
        public override void Decompress(DataInput @in, int originalLength, int offset, int length, BytesRef bytes)
        {
            if (Asserts.Enabled && !(offset + length <= originalLength))
                throw new InvalidOperationException("offset+length<=originalLength");
            // add 7 padding bytes, this is not necessary but can help decompression run faster
            if (bytes.Bytes.Length < originalLength + 7)
            {
                bytes.Bytes = new byte[ArrayUtil.Oversize(originalLength + 7, 1)];
            }

            int decompressedLength = LZ4.Decompress(@in, offset + length, bytes.Bytes, 0);
            if (decompressedLength > originalLength)
            {
                throw new CorruptIndexException("Corrupted: lengths mismatch: " + decompressedLength + " > " + originalLength, @in);
            }

            bytes.Offset = offset;
            bytes.Length = length;
        }

        public override Decompressor Clone()
        {
            return this;
        }
    }

    private sealed class LZ4FastCompressor : Compressor
    {
        private readonly LZ4.FastCompressionHashTable ht;
        private byte[] bytes = [];
        internal LZ4FastCompressor()
        {
            ht = new LZ4.FastCompressionHashTable();
        }

        public override void Compress(ByteBuffersDataInput buffersInput, DataOutput @out)
        {
            int len = (int)buffersInput.Length;
            bytes = ArrayUtil.GrowNoCopy(bytes, len);
            buffersInput.ReadBytes(bytes, 0, len);
            LZ4.Compress(bytes, 0, len, @out, ht);
        }

        public override void Dispose()
        {
        }
    }

    private sealed class LZ4HighCompressor : Compressor
    {
        private readonly LZ4.HighCompressionHashTable ht;
        internal LZ4HighCompressor()
        {
            ht = new LZ4.HighCompressionHashTable();
        }

        public override void Compress(ByteBuffersDataInput buffersInput, DataOutput @out)
        {
            int len = (int)buffersInput.Length;
            byte[] bytes = new byte[len];
            buffersInput.ReadBytes(bytes, 0, len);
            LZ4.Compress(bytes, 0, len, @out, ht);
        }

        public override void Dispose()
        {
        }
    }

    private sealed class DeflateDecompressor : Decompressor
    {
        internal byte[] compressed;
        internal DeflateDecompressor()
        {
            compressed = new byte[0];
        }

        public override void Decompress(DataInput @in, int originalLength, int offset, int length, BytesRef bytes)
        {
            if (Asserts.Enabled && !(offset + length <= originalLength))
                throw new InvalidOperationException("offset+length<=originalLength");
            if (length == 0)
            {
                bytes.Length = 0;
                return;
            }

            int compressedLength = @in.ReadVInt();
            // pad with extra "dummy byte": see javadocs for using Inflater(true)
            // we do it for compliance, but it's unnecessary for years in zlib.
            int paddedLength = compressedLength + 1;
            compressed = ArrayUtil.GrowNoCopy(compressed, paddedLength);
            @in.ReadBytes(compressed, 0, compressedLength);
            // explicitly set dummy byte to 0
            compressed[compressedLength] = 0;
            Inflater decompressor = new Inflater(true);
            try
            {
                // extra "dummy byte"
                decompressor.SetInput(compressed, 0, paddedLength);
                bytes.Offset = bytes.Length = 0;
                bytes.Bytes = ArrayUtil.GrowNoCopy(bytes.Bytes, originalLength);
                try
                {
                    bytes.Length = decompressor.Inflate(bytes.Bytes, bytes.Length, originalLength);
                }
                catch (DataFormatException e)
                {
                    throw new IOException(nameof(DataFormatException), e);
                }

                if (!decompressor.Finished)
                {
                    throw new CorruptIndexException("Invalid decoder state: needsInput=" + decompressor.NeedsInput + ", needsDict=" + decompressor.NeedsDictionary, @in);
                }
            }
            finally
            {
                decompressor.End();
            }

            if (bytes.Length != originalLength)
            {
                throw new CorruptIndexException("Lengths mismatch: " + bytes.Length + " != " + originalLength, @in);
            }

            bytes.Offset = offset;
            bytes.Length = length;
        }

        public override Decompressor Clone()
        {
            return new DeflateDecompressor();
        }
    }

    private class DeflateCompressor : Compressor
    {
        internal readonly Deflater compressor;
        internal byte[] compressed;
        internal bool closed;
        internal DeflateCompressor(int level)
        {
            compressor = new Deflater(level, true);
            compressed = new byte[64];
        }

        public override void Compress(ByteBuffersDataInput buffersInput, DataOutput @out)
        {
            int len = (int)buffersInput.Length;
            byte[] bytes = new byte[len];
            buffersInput.ReadBytes(bytes, 0, len);
            compressor.Reset();
            compressor.SetInput(bytes, 0, len);
            compressor.Finish();
            if (compressor.NeedsInput)
            {
                // no output
                if (Asserts.Enabled && !(len == 0))
                    throw new InvalidOperationException(Convert.ToString(len, CultureInfo.InvariantCulture));
                @out.WriteVInt(0);
                return;
            }

            int totalCount = 0;
            for (; ; )
            {
                int count = compressor.Deflate(compressed, totalCount, compressed.Length - totalCount);
                totalCount += count;
                if (Asserts.Enabled && !(totalCount <= compressed.Length))
                    throw new InvalidOperationException("totalCount<=compressed.length");
                if (compressor.Finished)
                {
                    break;
                }
                else
                {
                    compressed = ArrayUtil.Grow(compressed);
                }
            }

            @out.WriteVInt(totalCount);
            @out.WriteBytes(compressed, totalCount);
        }

        public override void Dispose()
        {
            if (closed == false)
            {
                compressor.End();
                closed = true;
            }
        }
    }
}
