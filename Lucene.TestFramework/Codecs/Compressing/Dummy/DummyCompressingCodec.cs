using Lucene.Codecs.Compressing;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Tests.Codecs.Compressing.Dummy;

public class DummyCompressingCodec : CompressingCodec
{
    public static readonly CompressionMode dummy = new AnonymousCompressionMode();
    private sealed class AnonymousCompressionMode : CompressionMode
    {
        public override Compressor NewCompressor()
        {
            return DummyCompressor;
        }

        public override Decompressor NewDecompressor()
        {
            return DummyDecompressor;
        }

        public override string ToString()
        {
            return "DUMMY";
        }
    }

    private static readonly Decompressor DummyDecompressor = new AnonymousDecompressor();
    private sealed class AnonymousDecompressor : Decompressor
    {
        public override void Decompress(DataInput @in, int originalLength, int offset, int length, BytesRef bytes)
        {
            if (Asserts.Enabled && !(offset + length <= originalLength))
                throw new InvalidOperationException("offset+length<=originalLength");
            if (bytes.bytes.Length < originalLength)
            {
                bytes.bytes = new byte[ArrayUtil.Oversize(originalLength, 1)];
            }

            @in.ReadBytes(bytes.bytes, 0, offset + length);
            bytes.offset = offset;
            bytes.length = length;
        }

        public override Decompressor Clone()
        {
            return this;
        }
    }

    private static readonly Compressor DummyCompressor = new AnonymousCompressor();
    private sealed class AnonymousCompressor : Compressor
    {
        public override void Compress(ByteBuffersDataInput buffersInput, DataOutput @out)
        {
            @out.CopyBytes(buffersInput, buffersInput.Length());
        }

        public override void Dispose()
        {
        }
    }

    /// <summary>
    /// Constructor that allows to configure the chunk size.
    /// </summary>
    public DummyCompressingCodec(int chunkSize, int maxDocsPerChunk, bool withSegmentSuffix, int blockSize) : base("DummyCompressingStoredFieldsData", withSegmentSuffix ? "DummyCompressingStoredFields" : "", dummy, chunkSize, maxDocsPerChunk, blockSize)
    {
    }

    /// <summary>
    /// Default constructor.
    /// </summary>
    public DummyCompressingCodec() : this(1 << 14, 128, false, 10)
    {
    }
}
