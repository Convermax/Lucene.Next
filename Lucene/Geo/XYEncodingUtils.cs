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
using System.Globalization;

namespace Lucene.Geo;
public sealed class XYEncodingUtils
{
    public static readonly double MIN_VAL_INCL = -float.MaxValue;
    public static readonly double MAX_VAL_INCL = float.MaxValue;
    // No instance:
    private XYEncodingUtils()
    {
    }

    /// <summary>
    /// validates value is a number and finite
    /// </summary>
    internal static float CheckVal(float x)
    {
        if (float.IsFinite(x) == false)
        {
            throw new ArgumentException("invalid value " + x.ToString(CultureInfo.InvariantCulture) + "; must be between " + MIN_VAL_INCL.ToString("F1", CultureInfo.InvariantCulture) + " and " + MAX_VAL_INCL.ToString("F1", CultureInfo.InvariantCulture));
        }

        return x;
    }

    /// <summary>
    /// Quantizes double (64 bit) values into 32 bits
    /// </summary>
    /// <param name = "x">cartesian value</param>
    /// <returns>encoded value as a 32-bit {@code int}</returns>
    /// <exception cref = "IllegalArgumentException">if value is out of bounds</exception>
    public static int Encode(float x)
    {
        return NumericUtils.FloatToSortableInt(CheckVal(x));
    }

    /// <summary>
    /// Turns quantized value from {@link #encode} back into a double.
    /// </summary>
    /// <param name = "encoded">encoded value: 32-bit quantized value.</param>
    /// <returns>decoded value value.</returns>
    public static float Decode(int encoded)
    {
        float result = NumericUtils.SortableIntToFloat(encoded);
        if (!(result >= MIN_VAL_INCL && result <= MAX_VAL_INCL))
            throw new InvalidOperationException("result>=MIN_VAL_INCL&&result<=MAX_VAL_INCL");
        return result;
    }

    /// <summary>
    /// Turns quantized value from byte array back into a double.
    /// </summary>
    /// <param name = "src">byte array containing 4 bytes to decode at {@code offset}</param>
    /// <param name = "offset">offset into {@code src} to decode from.</param>
    /// <returns>decoded value.</returns>
    public static float Decode(byte[] src, int offset)
    {
        return Decode(NumericUtils.SortableBytesToInt(src, offset));
    }

    /// <summary>
    /// Convert an array of {@code float} numbers to {@code double} numbers.
    /// </summary>
    /// <param name = "f">The input floats</param>
    /// <returns>Corresponding double array.</returns>
    public static double[] FloatArrayToDoubleArray(float[] f)
    {
        double[] d = new double[f.Length];
        for (int i = 0; i < f.Length; i++)
        {
            d[i] = f[i];
        }

        return d;
    }
}