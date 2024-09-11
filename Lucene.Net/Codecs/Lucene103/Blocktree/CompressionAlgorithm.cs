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
    NO_COMPRESSION,
    // LOWERCASE_ASCII(0x01) {
    // 
    //     @Override
    //     void read(DataInput in, byte[] out, int len) throws IOException {
    //         LowercaseAsciiCompression.decompress(in, out, len);
    //     }
    // }
    // 
    LOWERCASE_ASCII,
    // LZ4(0x02) {
    // 
    //     @Override
    //     void read(DataInput in, byte[] out, int len) throws IOException {
    //         org.apache.lucene.util.compress.LZ4.decompress(in, len, out, 0);
    //     }
    // }
    // 
    LZ4
}
abstract class CompressionAlgorithmStatics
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
    public int code;
    private CompressionAlgorithmStatics(int code)
    {
        this.code = code;
    }
    public abstract void Read(DataInput @in, byte[] @out, int len);
}