using Lucene.Store;
using Lucene.Util.Compress;

namespace Lucene.Codecs.Lucene103.BlockTree;

/// <summary>
/// Compression algorithm used for suffixes of a block of terms.
/// </summary>
internal enum CompressionAlgorithm
{
    // NO_COMPRESSION(0x00) {
    //
    //     @Override
    //     void read(DataInput in, byte[] out, int len) throws IOException {
    //         in.readBytes(out, 0, len);
    //     }
    // }
    //
    NO_COMPRESSION = 0x00,
    // LOWERCASE_ASCII(0x01) {
    //
    //     @Override
    //     void read(DataInput in, byte[] out, int len) throws IOException {
    //         LowercaseAsciiCompression.decompress(in, out, len);
    //     }
    // }
    //
    LOWERCASE_ASCII = 0x01,
    // LZ4(0x02) {
    //
    //     @Override
    //     void read(DataInput in, byte[] out, int len) throws IOException {
    //         lucene.util.compress.LZ4.decompress(in, len, out, 0);
    //     }
    // }
    //
    LZ4 = 0x02
}

internal static class CompressionAlgorithmStatics
{
    private static CompressionAlgorithm[] BY_CODE = new CompressionAlgorithm[3];
    static CompressionAlgorithmStatics()
    {
        foreach (CompressionAlgorithm alg in Enum.GetValues<CompressionAlgorithm>())
        {
            BY_CODE[(int)alg] = alg;
        }
    }

    /// <summary>
    /// /**
    /// Look up a <see cref="CompressionAlgorithm"/> by its <c>CompressionAlgorithm.Code</c>.
    /// </summary>
    public static CompressionAlgorithm ByCode(int code)
    {
        if (code < 0 || code >= BY_CODE.Length)
        {
            throw new ArgumentException("Illegal code for a compression algorithm: " + code);
        }
        return BY_CODE[code];
    }

    public static void Read(this CompressionAlgorithm alg, DataInput @in, byte[] @out, int len)
    {
        switch (alg)
        {
            case CompressionAlgorithm.NO_COMPRESSION:
                @in.ReadBytes(@out, 0, len);
                break;
            case CompressionAlgorithm.LOWERCASE_ASCII:
                LowercaseAsciiCompression.Decompress(@in, @out, len);
                break;
            case CompressionAlgorithm.LZ4:
                LZ4.Decompress(@in, len, @out, 0);
                break;
            default:
                throw new NotImplementedException();
        }
    }
}
