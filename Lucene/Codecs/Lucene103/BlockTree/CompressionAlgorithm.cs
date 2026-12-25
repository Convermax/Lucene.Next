using Lucene.Store;
using Lucene.Util.Compress;

namespace Lucene.Codecs.Lucene103.BlockTree;

/// <summary>
/// Compression algorithm used for suffixes of a block of terms.
/// </summary>
internal enum CompressionAlgorithm
{
    // NoCompression(0x00) {
    //
    //     @Override
    //     void read(DataInput in, byte[] out, int len) throws IOException {
    //         in.readBytes(out, 0, len);
    //     }
    // }
    //
    NoCompression = 0x00,
    // LowercaseAscii(0x01) {
    //
    //     @Override
    //     void read(DataInput in, byte[] out, int len) throws IOException {
    //         LowercaseAsciiCompression.decompress(in, out, len);
    //     }
    // }
    //
    LowercaseAscii = 0x01,
    // LZ4(0x02) {
    //
    //     @Override
    //     void read(DataInput in, byte[] out, int len) throws IOException {
    //         lucene.util.compress.LZ4.decompress(in, len, out, 0);
    //     }
    // }
    //
    Lz4 = 0x02
}

internal static class CompressionAlgorithmStatics
{
    private static CompressionAlgorithm[] byCode = new CompressionAlgorithm[3];
    static CompressionAlgorithmStatics()
    {
        foreach (CompressionAlgorithm alg in Enum.GetValues<CompressionAlgorithm>())
        {
            byCode[(int)alg] = alg;
        }
    }

    /// <summary>
    /// /**
    /// Look up a <see cref="CompressionAlgorithm"/> by its <c>CompressionAlgorithm.Code</c>.
    /// </summary>
    public static CompressionAlgorithm ByCode(int code)
    {
        if (code < 0 || code >= byCode.Length)
        {
            throw new ArgumentException("Illegal code for a compression algorithm: " + code);
        }
        return byCode[code];
    }

    public static void Read(this CompressionAlgorithm alg, DataInput @in, byte[] @out, int len)
    {
        switch (alg)
        {
            case CompressionAlgorithm.NoCompression:
                @in.ReadBytes(@out, 0, len);
                break;
            case CompressionAlgorithm.LowercaseAscii:
                LowercaseAsciiCompression.Decompress(@in, @out, len);
                break;
            case CompressionAlgorithm.Lz4:
                LZ4.Decompress(@in, len, @out, 0);
                break;
            default:
                throw new NotImplementedException();
        }
    }
}
