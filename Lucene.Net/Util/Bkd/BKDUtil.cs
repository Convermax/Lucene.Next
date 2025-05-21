using static Org.Apache.Lucene.Util.ArrayUtil;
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

namespace Org.Apache.Lucene.Util.Bkd;
internal sealed class BKDUtil
{
    private BKDUtil()
    {
    }

    /// <summary>
    /// Return a comparator that computes the common prefix length across the next {@code numBytes} of
    /// the provided arrays.
    /// </summary>
    public static Org.Apache.Lucene.Util.ArrayUtil.ByteArrayComparator GetPrefixLengthComparator(int numBytes)
    {
        if (numBytes == sizeof(long) )
        {
            // Used by LongPoint, DoublePoint
            return BKDUtil.CommonPrefixLength8();
        }
        else if (numBytes == sizeof(int))
        {
            // Used by IntPoint, FloatPoint, LatLonPoint, LatLonShape
            return BKDUtil.CommonPrefixLength4();
        }
        else
        {
            return ((a, aOffset, b, bOffset) => CommonPrefixLengthN(a, aOffset, b, bOffset, numBytes));
        }
    }

    /// <summary>
    /// Return the length of the common prefix across the next 8 bytes of both provided arrays.
    /// </summary>
    public static int CommonPrefixLength8(byte[] a, int aOffset, byte[] b, int bOffset)
    {
        long aLong = (long)(BitUtil.VH_LE_LONG.Get(a, aOffset));
        long bLong = (long)(BitUtil.VH_LE_LONG.Get(b, bOffset));
        int commonPrefixInBits = Long.NumberOfLeadingZeros(Long.ReverseBytes(aLong ^ bLong));
        return commonPrefixInBits >>> 3;
    }

    /// <summary>
    /// Return the length of the common prefix across the next 4 bytes of both provided arrays.
    /// </summary>
    public static int CommonPrefixLength4(byte[] a, int aOffset, byte[] b, int bOffset)
    {
        int aInt = (int)(BitUtil.VH_LE_INT.Get(a, aOffset));
        int bInt = (int)(BitUtil.VH_LE_INT.Get(b, bOffset));
        int commonPrefixInBits = Integer.NumberOfLeadingZeros(Integer.ReverseBytes(aInt ^ bInt));
        return commonPrefixInBits >>> 3;
    }

    internal static int CommonPrefixLengthN(byte[] a, int aOffset, byte[] b, int bOffset, int numBytes)
    {
        int cmp = DummyArrays.Mismatch(a, aOffset, aOffset + numBytes, b, bOffset, bOffset + numBytes);
        if (cmp == -1)
        {
            return numBytes;
        }
        else
        {
            return cmp;
        }
    }

    /// <summary>
    /// Predicate for a fixed number of bytes.
    /// </summary>
    public interface ByteArrayPredicate
    {
        /// <summary>
        /// Test bytes starting from the given offsets.
        /// </summary>
        bool Test(byte[] a, int aOffset, byte[] b, int bOffset);
    }

    /// <summary>
    /// Return a predicate that tells whether the next {@code numBytes} bytes are equal.
    /// </summary>
    public static Org.Apache.Lucene.Util.Bkd.BKDUtil.ByteArrayPredicate GetEqualsPredicate(int numBytes)
    {
        if (numBytes == sizeof(long) )
        {
            // Used by LongPoint, DoublePoint
            return BKDUtil.Equals8();
        }
        else if (numBytes == sizeof(int))
        {
            // Used by IntPoint, FloatPoint, LatLonPoint, LatLonShape
            return BKDUtil.Equals4();
        }
        else
        {
            return ((a, aOffset, b, bOffset) => DummyArrays.Equals(a, aOffset, aOffset + numBytes, b, bOffset, bOffset + numBytes));
        }
    }

    /// <summary>
    /// Check whether the next 8 bytes are exactly the same in the provided arrays.
    /// </summary>
    public static bool Equals8(byte[] a, int aOffset, byte[] b, int bOffset)
    {
        long aLong = (long)(BitUtil.VH_LE_LONG.Get(a, aOffset));
        long bLong = (long)(BitUtil.VH_LE_LONG.Get(b, bOffset));
        return aLong == bLong;
    }

    /// <summary>
    /// Check whether the next 4 bytes are exactly the same in the provided arrays.
    /// </summary>
    public static bool Equals4(byte[] a, int aOffset, byte[] b, int bOffset)
    {
        int aInt = (int)(BitUtil.VH_LE_INT.Get(a, aOffset));
        int bInt = (int)(BitUtil.VH_LE_INT.Get(b, bOffset));
        return aInt == bInt;
    }
}