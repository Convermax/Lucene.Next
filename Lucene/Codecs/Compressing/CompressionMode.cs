using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Compress;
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
using System.Globalization;

namespace Lucene.Codecs.Compressing;
public abstract class CompressionMode
{
    /// <summary>
    /// A compression mode that trades compression ratio for speed. Although the compression ratio
    /// might remain high, compression and decompression are very fast. Use this mode with indices that
    /// have a high update rate but should be able to load documents from disk quickly.
    /// </summary>
    public static readonly CompressionMode FAST = new AnonymousCompressionMode();
    private sealed class AnonymousCompressionMode : CompressionMode
    {
        public override Compressor NewCompressor()
        {
            return new LZ4FastCompressor();
        }

        public override Decompressor NewDecompressor()
        {
            return LZ4_DECOMPRESSOR;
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
    public static readonly CompressionMode HIGH_COMPRESSION = new AnonymousCompressionMode1();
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
    /// This compression mode is similar to {@link #FAST} but it spends more time compressing in order
    /// to improve the compression ratio. This compression mode is best used with indices that have a
    /// low update rate but should be able to load documents from disk quickly.
    /// </summary>
    public static readonly CompressionMode FAST_DECOMPRESSION = new AnonymousCompressionMode2();
    private sealed class AnonymousCompressionMode2 : CompressionMode
    {
        public override Compressor NewCompressor()
        {
            return new LZ4HighCompressor();
        }

        public override Decompressor NewDecompressor()
        {
            return LZ4_DECOMPRESSOR;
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
    /// Create a new {@link Compressor} instance.
    /// </summary>
    public abstract Compressor NewCompressor();
    /// <summary>
    /// Create a new {@link Decompressor} instance.
    /// </summary>
    public abstract Decompressor NewDecompressor();
    private static readonly Decompressor LZ4_DECOMPRESSOR = new AnonymousDecompressor();
    private sealed class AnonymousDecompressor : Decompressor
    {
        public override void Decompress(Lucene.Store.DataInput @in, int originalLength, int offset, int length, BytesRef bytes)
        {
            if (Asserts.Enabled && !(offset + length <= originalLength))
                throw new InvalidOperationException("offset+length<=originalLength");
            // add 7 padding bytes, this is not necessary but can help decompression run faster
            if (bytes.bytes.Length < originalLength + 7)
            {
                bytes.bytes = new byte[ArrayUtil.Oversize(originalLength + 7, 1)];
            }

            int decompressedLength = LZ4.Decompress(@in, offset + length, bytes.bytes, 0);
            if (decompressedLength > originalLength)
            {
                throw new Lucene.Index.CorruptIndexException("Corrupted: lengths mismatch: " + decompressedLength + " > " + originalLength, @in);
            }

            bytes.offset = offset;
            bytes.length = length;
        }

        public override Decompressor Clone()
        {
            return this;
        }
    }

    private sealed class LZ4FastCompressor : Compressor
    {
        private readonly LZ4.FastCompressionHashTable ht;
        internal LZ4FastCompressor()
        {
            ht = new LZ4.FastCompressionHashTable();
        }

        public override void Compress(ByteBuffersDataInput buffersInput, Lucene.Store.DataOutput @out)
        {
            int len = (int)(buffersInput.Length());
            byte[] bytes = new byte[len];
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

        public override void Compress(ByteBuffersDataInput buffersInput, Lucene.Store.DataOutput @out)
        {
            int len = (int)(buffersInput.Length());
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

        public override void Decompress(Lucene.Store.DataInput @in, int originalLength, int offset, int length, BytesRef bytes)
        {
            if (Asserts.Enabled && !(offset + length <= originalLength))
                throw new InvalidOperationException("offset+length<=originalLength");
            if (length == 0)
            {
                bytes.length = 0;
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
                bytes.offset = bytes.length = 0;
                bytes.bytes = ArrayUtil.GrowNoCopy(bytes.bytes, originalLength);
                try
                {
                    bytes.length = decompressor.Inflate(bytes.bytes, bytes.length, originalLength);
                }
                catch (DataFormatException e)
                {
                    throw new System.IO.IOException(nameof(DataFormatException), e);
                }

                if (!decompressor.Finished())
                {
                    throw new Lucene.Index.CorruptIndexException("Invalid decoder state: needsInput=" + decompressor.NeedsInput() + ", needsDict=" + decompressor.NeedsDictionary(), @in);
                }
            }
            finally
            {
                decompressor.End();
            }

            if (bytes.length != originalLength)
            {
                throw new Lucene.Index.CorruptIndexException("Lengths mismatch: " + bytes.length + " != " + originalLength, @in);
            }

            bytes.offset = offset;
            bytes.length = length;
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

        public override void Compress(ByteBuffersDataInput buffersInput, Lucene.Store.DataOutput @out)
        {
            int len = (int)(buffersInput.Length());
            byte[] bytes = new byte[len];
            buffersInput.ReadBytes(bytes, 0, len);
            compressor.Reset();
            compressor.SetInput(bytes, 0, len);
            compressor.Finish();
            if (compressor.NeedsInput())
            {
                // no output
                if (Asserts.Enabled && !(len == 0))
                    throw new InvalidOperationException(Convert.ToString(len, CultureInfo.InvariantCulture));
                @out.WriteVInt(0);
                return;
            }

            int totalCount = 0;
            for (;;)
            {
                int count = compressor.Deflate(compressed, totalCount, compressed.Length - totalCount);
                totalCount += count;
                if (Asserts.Enabled && !(totalCount <= compressed.Length))
                    throw new InvalidOperationException("totalCount<=compressed.length");
                if (compressor.Finished())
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