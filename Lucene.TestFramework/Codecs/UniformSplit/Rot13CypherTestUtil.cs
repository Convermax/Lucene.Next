using Lucene.Store;
using Lucene.Codecs.UniformSplit;
using Lucene.Util;

namespace Lucene.Tests.Codecs.UniformSplit;

public class Rot13CypherTestUtil
{
    private static readonly int EncodingOffset = 7;
    private static readonly int EncodingRotation = 13;
    public static byte[] Encode(DataInput bytesInput, int length)
    {
        byte[] encodedBytes = new byte[length + EncodingOffset];
        for (int i = 0; i < length; i++)
        {
            encodedBytes[i + EncodingOffset] = (byte)(bytesInput.ReadByte() + EncodingRotation);
        }

        return encodedBytes;
    }

    public static byte[] Decode(DataInput bytesInput, long length)
    {
        length -= EncodingOffset;
        bytesInput.SkipBytes(EncodingOffset);
        byte[] decodedBytes = new byte[checked((int)length)];
        for (int i = 0; i < length; i++)
        {
            decodedBytes[i] = (byte)(bytesInput.ReadByte() - EncodingRotation);
        }

        return decodedBytes;
    }

    public static BlockEncoder GetBlockEncoder()
    {
        return (blockBytes, length) =>
        {
            byte[] encodedBytes = Rot13CypherTestUtil.Encode(blockBytes, checked((int)length));
            return new AnonymousWritableBytes(encodedBytes);
        };
    }

    private sealed class AnonymousWritableBytes : IWritableBytes
    {
        public long Size()
        {
            return encodedBytes.Length;
        }

        public void WriteTo(DataOutput dataOutput)
        {
            dataOutput.WriteBytes(encodedBytes, 0, encodedBytes.Length);
        }

        private readonly byte[] encodedBytes;
        public AnonymousWritableBytes(byte[] encodedBytes)
        {
            this.encodedBytes = encodedBytes;
        }
    }

    public static BlockDecoder GetBlockDecoder()
    {
        return (blockBytes, length) => new BytesRef(Rot13CypherTestUtil.Decode(blockBytes, length));
    }
}
