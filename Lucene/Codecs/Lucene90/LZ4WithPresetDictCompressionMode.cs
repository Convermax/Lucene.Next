using Lucene.Index;
using Lucene.Codecs.Compressing;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Compress;

namespace Lucene.Codecs.Lucene90;

/// <summary>
/// A compression mode that compromises on the compression ratio to provide fast compression and
/// decompression.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class LZ4WithPresetDictCompressionMode : CompressionMode
{
    // Shoot for 10 sub blocks
    private static readonly int NUM_SUB_BLOCKS = 10;
    // And a dictionary whose size is about 2x smaller than sub blocks
    private static readonly int DICT_SIZE_FACTOR = 2;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public LZ4WithPresetDictCompressionMode()
    {
    }

    public override Compressor NewCompressor()
    {
        return new LZ4WithPresetDictCompressor();
    }

    public override Decompressor NewDecompressor()
    {
        return new LZ4WithPresetDictDecompressor();
    }

    public override string ToString()
    {
        return "BEST_SPEED";
    }

    private sealed class LZ4WithPresetDictDecompressor : Decompressor
    {
        private int[] compressedLengths;
        private byte[] buffer;
        private byte[] compressed;
        internal LZ4WithPresetDictDecompressor()
        {
            compressedLengths = new int[0];
            buffer = new byte[0];
            compressed = new byte[0];
        }

        // Fetches the compressed block at once, where Java reads it from the file token by token.
        private int Decompress(DataInput @in, int compressedLength, int decompressedLength, int offset)
        {
            compressed = ArrayUtil.GrowNoCopy(compressed, compressedLength);
            @in.ReadBytes(compressed, 0, compressedLength);
            try
            {
                return LZ4.Decompress(compressed.AsSpan(0, compressedLength), decompressedLength, buffer, offset);
            }
            catch (Exception e) when (e is IndexOutOfRangeException or ArgumentException)
            {
                throw new CorruptIndexException("Illegal compressed block", @in, e);
            }
        }

        private int ReadCompressedLengths(DataInput @in, int originalLength, int dictLength, int blockLength)
        {
            compressedLengths = ArrayUtil.GrowNoCopy(compressedLengths, originalLength / blockLength + 2);
            int i = 0;
            compressedLengths[i++] = @in.ReadVInt(); // compressed length of the dictionary
            int totalLength = dictLength;
            while (totalLength < originalLength)
            {
                compressedLengths[i++] = @in.ReadVInt();
                totalLength += blockLength;
            }

            return i - 1;
        }

        public override void Decompress(DataInput @in, int originalLength, int offset, int length, BytesRef bytes)
        {
            Decompress(@in, originalLength, offset, length, bytes, false);
        }

        public override void Decompress(DataInput @in, int originalLength, int offset, int length, BytesRef bytes, bool reuseIfPossible)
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
            // Ahead of Java: #16791, damaged lengths are found here, not when dividing or allocating by them
            if (dictLength < 0 || dictLength > originalLength)
            {
                throw new CorruptIndexException("Illegal dict length: " + dictLength + ", originalLength=" + originalLength, @in);
            }

            if (blockLength <= 0 || blockLength > originalLength)
            {
                throw new CorruptIndexException("Illegal block length: " + blockLength + ", originalLength=" + originalLength, @in);
            }

            int numBlocks = ReadCompressedLengths(@in, originalLength, dictLength, blockLength);
            bytes.length = 0;
            if (reuseIfPossible)
            {
                if (Asserts.Enabled && !(buffer.Length >= dictLength + blockLength))
                    throw new InvalidOperationException("buffer.Length>=dictLength+blockLength");
                @in.SkipBytes(compressedLengths[0]);
            }
            else
            {
                // Read the dictionary
                buffer = ArrayUtil.GrowNoCopy(buffer, dictLength + blockLength);
                if (Decompress(@in, compressedLengths[0], dictLength, 0) != dictLength)
                {
                    throw new CorruptIndexException("Illegal dict length", @in);
                }
            }

            int offsetInBlock = dictLength;
            int block = 1;
            int offsetInBytesRef = offset;
            if (offset >= dictLength)
            {
                offsetInBytesRef -= dictLength;
                // Skip unneeded blocks
                int numBytesToSkip = 0;
                for (int i = 0; i < numBlocks && offsetInBlock + blockLength < offset; ++i)
                {
                    int compressedBlockLength = compressedLengths[i + 1];
                    numBytesToSkip += compressedBlockLength;
                    offsetInBlock += blockLength;
                    offsetInBytesRef -= blockLength;
                    block++;
                }

                @in.SkipBytes(numBytesToSkip);
            }
            else
            {
                // The dictionary contains some bytes we need, copy its content to the BytesRef
                bytes.bytes = ArrayUtil.GrowNoCopy(bytes.bytes, dictLength);
                Array.Copy(buffer, 0, bytes.bytes, 0, dictLength);
                bytes.length = dictLength;
            }

            // Read blocks that intersect with the interval we need
            if (offsetInBlock < offset + length)
            {
                bytes.bytes = ArrayUtil.Grow(bytes.bytes, bytes.length + offset + length - offsetInBlock);
            }

            while (offsetInBlock < offset + length)
            {
                int bytesToDecompress = Math.Min(blockLength, offset + length - offsetInBlock);
                Decompress(@in, compressedLengths[block++], bytesToDecompress, dictLength);
                Array.Copy(buffer, dictLength, bytes.bytes, bytes.length, bytesToDecompress);
                bytes.length += bytesToDecompress;
                offsetInBlock += blockLength;
            }

            bytes.offset = offsetInBytesRef;
            bytes.length = length;
            if (Asserts.Enabled && !bytes.IsValid())
                throw new InvalidOperationException("bytes.IsValid()");
        }

        public override Decompressor Clone()
        {
            return new LZ4WithPresetDictDecompressor();
        }
    }

    private class LZ4WithPresetDictCompressor : Compressor
    {
        internal readonly ByteBuffersDataOutput compressed;
        internal readonly LZ4.FastCompressionHashTable hashTable;
        internal byte[] buffer;
        internal LZ4WithPresetDictCompressor()
        {
            compressed = ByteBuffersDataOutput.NewResettableInstance();
            hashTable = new LZ4.FastCompressionHashTable();
            buffer = BytesRef.EMPTY_BYTES;
        }

        private void DoCompress(byte[] bytes, int dictLen, int len, DataOutput @out)
        {
            long prevCompressedSize = compressed.Size();
            LZ4.CompressWithDictionary(bytes, 0, dictLen, len, compressed, hashTable);
            // Write the number of compressed bytes
            @out.WriteVInt(checked((int)(compressed.Size() - prevCompressedSize)));
        }

        public override void Compress(ByteBuffersDataInput buffersInput, DataOutput @out)
        {
            int len = (int)(buffersInput.Length() - buffersInput.Position());
            int dictLength = Math.Min(LZ4.MAX_DISTANCE, len / (NUM_SUB_BLOCKS * DICT_SIZE_FACTOR));
            int blockLength = (len - dictLength + NUM_SUB_BLOCKS - 1) / NUM_SUB_BLOCKS;
            buffer = ArrayUtil.GrowNoCopy(buffer, dictLength + blockLength);
            @out.WriteVInt(dictLength);
            @out.WriteVInt(blockLength);
            compressed.Reset();
            // Compress the dictionary first
            buffersInput.ReadBytes(buffer, 0, dictLength);
            DoCompress(buffer, 0, dictLength, @out);
            // And then sub blocks
            for (int start = dictLength; start < len; start += blockLength)
            {
                int l = Math.Min(blockLength, len - start);
                buffersInput.ReadBytes(buffer, dictLength, l);
                DoCompress(buffer, dictLength, l, @out);
            }

            // We only wrote lengths so far, now write compressed data
            compressed.CopyTo(@out);
        }

        public override void Dispose()
        {
        }
    }
}
