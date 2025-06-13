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

namespace Lucene.Analysis.Payloads;
public class PayloadHelper
{
    public static byte[] EncodeFloat(float payload)
    {
        return EncodeFloat(payload, new byte[4], 0);
    }

    public static byte[] EncodeFloat(float payload, byte[] data, int offset)
    {
        BitUtil.VH_BE_FLOAT.Set(data, offset, payload);
        return data;
    }

    public static byte[] EncodeInt(int payload)
    {
        return EncodeInt(payload, new byte[4], 0);
    }

    public static byte[] EncodeInt(int payload, byte[] data, int offset)
    {
        BitUtil.VH_BE_INT.Set(data, offset, payload);
        return data;
    }

    /// <summary>
    /// </summary>
    /// <returns>the decoded float</returns>
    /// <remarks>
    /// @see#decodeFloat(byte[], int)
    /// @see#encodeFloat(float)
    /// </remarks>
    public static float DecodeFloat(byte[] bytes)
    {
        return DecodeFloat(bytes, 0);
    }

    /// <summary>
    /// Decode the payload that was encoded using {@link #encodeFloat(float)}. NOTE: the length of the
    /// array must be at least offset + 4 long.
    /// </summary>
    /// <param name = "bytes">The bytes to decode</param>
    /// <param name = "offset">The offset into the array.</param>
    /// <returns>The float that was encoded</returns>
    /// <remarks>@see#encodeFloat(float)</remarks>
    public static float DecodeFloat(byte[] bytes, int offset)
    {
        return (float)(BitUtil.VH_BE_FLOAT.Get(bytes, offset));
    }

    public static int DecodeInt(byte[] bytes, int offset)
    {
        return (int)(BitUtil.VH_BE_INT.Get(bytes, offset));
    }
}