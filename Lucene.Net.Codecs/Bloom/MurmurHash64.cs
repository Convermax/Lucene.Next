using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Codecs.Bloom;
public class MurmurHash64 : HashFunction
{
    private static readonly long M64 = 0xc6a4a7935bd1e995L;
    private static readonly int R64 = 47;
    public static readonly HashFunction INSTANCE = new MurmurHash64();
    /// <summary>
    /// Generates a 64-bit hash from byte array of the given length and seed.
    /// </summary>
    /// <param name = "data">The input byte array</param>
    /// <param name = "seed">The initial seed value</param>
    /// <param name = "length">The length of the array</param>
    /// <returns>The 64-bit hash of the given array</returns>
    public static long Hash64(byte[] data, int seed, int offset, int length)
    {
        long h = (seed & 0xffffffffL) ^ (length * M64);
        int nblocks = length >> 3;
        // body
        for (int i = 0; i < nblocks; i++)
        {
            long k = (long)(BitUtil.VH_LE_LONG.Get(data, offset));
            k *= M64;
            k ^= k >>> R64;
            k *= M64;
            h ^= k;
            h *= M64;
            offset += sizeof(long) ;
        }

        int remaining = length & 0x07;
        if (0 < remaining)
        {
            for (int i = 0; i < remaining; i++)
            {
                h ^= ((long)(data[offset + i]) & 0xff) << ((sizeof(byte) * 8) * i);
            }

            h *= M64;
        }

        h ^= h >>> R64;
        h *= M64;
        h ^= h >>> R64;
        return h;
    }

    public override long Hash(BytesRef br)
    {
        return Hash64(br.bytes, 0xe17a1465, br.offset, br.length);
    }

    public override string ToString()
    {
        return GetType().GetSimpleName();
    }
}