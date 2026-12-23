using Lucene.Codecs.Compressing;
using Lucene.Index;
using Lucene.Store;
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
using System.IO;

namespace Lucene.Codecs.Lucene90;
public sealed class DeflateWithPresetDictCompressionMode : CompressionMode
{
    // Shoot for 10 sub blocks
    private static readonly int NUM_SUB_BLOCKS = 10;
    // And a dictionary whose size is about 6x smaller than sub blocks
    private static readonly int DICT_SIZE_FACTOR = 6;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public DeflateWithPresetDictCompressionMode()
    {
    }

    public override Compressor NewCompressor()
    {
        // notes:
        // 3 is the highest level that doesn't have lazy match evaluation
        // 6 is the default, higher than that is just a waste of cpu
        return new DeflateWithPresetDictCompressor(6);
    }

    public override Decompressor NewDecompressor()
    {
        return new DeflateWithPresetDictDecompressor();
    }

    public override string ToString()
    {
        return "BEST_COMPRESSION";
    }

    private sealed class DeflateWithPresetDictDecompressor : Decompressor
    {
        internal byte[] compressed;
        internal DeflateWithPresetDictDecompressor()
        {
            compressed = new byte[0];
        }

        private void DoDecompress(Lucene.Store.DataInput @in, Inflater decompressor, BytesRef bytes)
        {
            int compressedLength = @in.ReadVInt();
            if (compressedLength == 0)
            {
                return;
            }

            // pad with extra "dummy byte": see javadocs for using Inflater(true)
            // we do it for compliance, but it's unnecessary for years in zlib.
            int paddedLength = compressedLength + 1;
            compressed = ArrayUtil.GrowNoCopy(compressed, paddedLength);
            @in.ReadBytes(compressed, 0, compressedLength);
            // explicitly set dummy byte to 0
            compressed[compressedLength] = 0;
            // extra "dummy byte"
            decompressor.SetInput(compressed, 0, paddedLength);
            try
            {
                bytes.length += decompressor.Inflate(bytes.bytes, bytes.length, bytes.bytes.Length - bytes.length);
            }
            catch (DataFormatException e)
            {
                throw new System.IO.IOException(nameof(DataFormatException), e);
            }

            if (decompressor.Finished() == false)
            {
                throw new Lucene.Index.CorruptIndexException("Invalid decoder state: needsInput=" + decompressor.NeedsInput() + ", needsDict=" + decompressor.NeedsDictionary(), @in);
            }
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

            int dictLength = @in.ReadVInt();
            int blockLength = @in.ReadVInt();
            bytes.bytes = ArrayUtil.GrowNoCopy(bytes.bytes, dictLength);
            bytes.offset = bytes.length = 0;
            Inflater decompressor = new Inflater(true);
            try
            {
                // Read the dictionary
                DoDecompress(@in, decompressor, bytes);
                if (dictLength != bytes.length)
                {
                    throw new Lucene.Index.CorruptIndexException("Unexpected dict length", @in);
                }

                int offsetInBlock = dictLength;
                int offsetInBytesRef = offset;
                // Skip unneeded blocks
                while (offsetInBlock + blockLength < offset)
                {
                    int compressedLength = @in.ReadVInt();
                    @in.SkipBytes(compressedLength);
                    offsetInBlock += blockLength;
                    offsetInBytesRef -= blockLength;
                }

                // Read blocks that intersect with the interval we need
                while (offsetInBlock < offset + length)
                {
                    bytes.bytes = ArrayUtil.Grow(bytes.bytes, bytes.length + blockLength);
                    decompressor.Reset();
                    decompressor.SetDictionary(bytes.bytes, 0, dictLength);
                    DoDecompress(@in, decompressor, bytes);
                    offsetInBlock += blockLength;
                }

                bytes.offset = offsetInBytesRef;
                bytes.length = length;
                if (Asserts.Enabled && !(bytes.IsValid()))
                    throw new InvalidOperationException("bytes.IsValid()");
            }
            finally
            {
                decompressor.End();
            }
        }

        public override Decompressor Clone()
        {
            return new DeflateWithPresetDictDecompressor();
        }
    }

    private class DeflateWithPresetDictCompressor : Compressor
    {
        internal readonly Deflater compressor;
        internal byte[] compressed;
        internal bool closed;
        internal byte[] buffer;
        internal DeflateWithPresetDictCompressor(int level)
        {
            compressor = new Deflater(level, true);
            compressed = new byte[64];
            buffer = BytesRef.EMPTY_BYTES;
        }

        private void DoCompress(byte[] bytes, int off, int len, Lucene.Store.DataOutput @out)
        {
            if (len == 0)
            {
                @out.WriteVInt(0);
                return;
            }

            compressor.SetInput(bytes, off, len);
            compressor.Finish();
            if (compressor.NeedsInput())
            {
                throw new InvalidOperationException();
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

        public override void Compress(ByteBuffersDataInput buffersInput, Lucene.Store.DataOutput @out)
        {
            int len = (int)((buffersInput.Length() - buffersInput.Position()));
            int dictLength = len / (NUM_SUB_BLOCKS * DICT_SIZE_FACTOR);
            int blockLength = (len - dictLength + NUM_SUB_BLOCKS - 1) / NUM_SUB_BLOCKS;
            @out.WriteVInt(dictLength);
            @out.WriteVInt(blockLength);
            // Compress the dictionary first
            compressor.Reset();
            buffer = ArrayUtil.GrowNoCopy(buffer, dictLength + blockLength);
            buffersInput.ReadBytes(buffer, 0, dictLength);
            DoCompress(buffer, 0, dictLength, @out);
            // And then sub blocks
            for (int start = dictLength; start < len; start += blockLength)
            {
                compressor.Reset();
                compressor.SetDictionary(buffer, 0, dictLength);
                int l = Math.Min(blockLength, len - start);
                buffersInput.ReadBytes(buffer, dictLength, l);
                DoCompress(buffer, dictLength, l, @out);
            }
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