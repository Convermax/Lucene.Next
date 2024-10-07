using Lucene.Store;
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

namespace Lucene.Codecs.Lucene103.Blocktree;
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
    //         org.apache.lucene.util.compress.LZ4.decompress(in, len, out, 0);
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
    /**
     * Look up a {@link CompressionAlgorithm} by its {@link CompressionAlgorithm#code}.
     */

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