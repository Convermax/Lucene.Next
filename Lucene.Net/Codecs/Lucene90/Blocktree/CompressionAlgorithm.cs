using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util.Compress;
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

namespace Org.Apache.Lucene.Codecs.Lucene90.Blocktree;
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
// --------------------
// TODO enum body members
// private static final CompressionAlgorithm[] BY_CODE = new CompressionAlgorithm[3];
// static {
//     for (CompressionAlgorithm alg : CompressionAlgorithm.values()) {
//         BY_CODE[alg.code] = alg;
//     }
// }
// /**
//  * Look up a {@link CompressionAlgorithm} by its {@link CompressionAlgorithm#code}.
//  */
// static final CompressionAlgorithm byCode(int code) {
//     if (code < 0 || code >= BY_CODE.length) {
//         throw new IllegalArgumentException("Illegal code for a compression algorithm: " + code);
//     }
//     return BY_CODE[code];
// }
// public final int code;
// private CompressionAlgorithm(int code) {
//     this.code = code;
// }
// abstract void read(DataInput in, byte[] out, int len) throws IOException;
// --------------------
}