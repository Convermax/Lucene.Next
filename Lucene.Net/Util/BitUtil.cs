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

namespace Org.Apache.Lucene.Util;
public sealed class BitUtil
{
    // no instance
    private BitUtil()
    {
    }

    /// <summary>
    /// Native byte order.
    /// 
    /// <p>Warning: This constant is {@link ByteOrder#nativeOrder()} only in production environments,
    /// during testing we randomize it. If you need to communicate with native APIs (e.g., Java's
    /// Panama API), use {@link ByteOrder#nativeOrder()}.
    /// </summary>
    public static readonly ByteOrder NATIVE_BYTE_ORDER = GetNativeByteOrder();
    private static ByteOrder GetNativeByteOrder()
    {
        try
        {
            var prop = System.GetProperty("tests.seed");
            if (prop != null)
            {
                return (prop.GetHashCode() % 2 == 0) ? ByteOrder.LITTLE_ENDIAN : ByteOrder.BIG_ENDIAN;
            }
        }
        catch (SecurityException se)
        {
        }

        return ByteOrder.NativeOrder();
    }

    /// <summary>
    /// A {@link VarHandle} to read/write little endian {@code short} from/to a byte array. Shape:
    /// {@code short vh.get(byte[] arr, int ofs)} and {@code void vh.set(byte[] arr, int ofs, short
    /// val)}
    /// </summary>
    public static readonly VarHandle VH_LE_SHORT = MethodHandles.ByteArrayViewVarHandle(typeof(short[]), ByteOrder.LITTLE_ENDIAN);
    /// <summary>
    /// A {@link VarHandle} to read/write little endian {@code int} from a byte array. Shape: {@code
    /// int vh.get(byte[] arr, int ofs)} and {@code void vh.set(byte[] arr, int ofs, int val)}
    /// </summary>
    public static readonly VarHandle VH_LE_INT = MethodHandles.ByteArrayViewVarHandle(typeof(int[]), ByteOrder.LITTLE_ENDIAN);
    /// <summary>
    /// A {@link VarHandle} to read/write little endian {@code long} from a byte array. Shape: {@code
    /// long vh.get(byte[] arr, int ofs)} and {@code void vh.set(byte[] arr, int ofs, long val)}
    /// </summary>
    public static readonly VarHandle VH_LE_LONG = MethodHandles.ByteArrayViewVarHandle(typeof(long[]), ByteOrder.LITTLE_ENDIAN);
    /// <summary>
    /// A {@link VarHandle} to read/write little endian {@code float} from a byte array. Shape: {@code
    /// float vh.get(byte[] arr, int ofs)} and {@code void vh.set(byte[] arr, int ofs, float val)}
    /// </summary>
    public static readonly VarHandle VH_LE_FLOAT = MethodHandles.ByteArrayViewVarHandle(typeof(float[]), ByteOrder.LITTLE_ENDIAN);
    /// <summary>
    /// A {@link VarHandle} to read/write little endian {@code double} from a byte array. Shape: {@code
    /// double vh.get(byte[] arr, int ofs)} and {@code void vh.set(byte[] arr, int ofs, double val)}
    /// </summary>
    public static readonly VarHandle VH_LE_DOUBLE = MethodHandles.ByteArrayViewVarHandle(typeof(double[]), ByteOrder.LITTLE_ENDIAN);
    /// <summary>
    /// A {@link VarHandle} to read/write native endian {@code short} from/to a byte array. Shape:
    /// {@code short vh.get(byte[] arr, int ofs)} and {@code void vh.set(byte[] arr, int ofs, short
    /// val)}
    /// 
    /// <p>Warning: This handle uses default order only in production environments, during testing we
    /// randomize it. If you need to communicate with native APIs (e.g., Java's Panama API), use {@link
    /// ByteOrder#nativeOrder()}.
    /// </summary>
    public static readonly VarHandle VH_NATIVE_SHORT = MethodHandles.ByteArrayViewVarHandle(typeof(short[]), NATIVE_BYTE_ORDER);
    /// <summary>
    /// A {@link VarHandle} to read/write native endian {@code int} from a byte array. Shape: {@code
    /// int vh.get(byte[] arr, int ofs)} and {@code void vh.set(byte[] arr, int ofs, int val)}
    /// 
    /// <p>Warning: This handle uses default order only in production environments, during testing we
    /// randomize it. If you need to communicate with native APIs (e.g., Java's Panama API), use {@link
    /// ByteOrder#nativeOrder()}.
    /// </summary>
    public static readonly VarHandle VH_NATIVE_INT = MethodHandles.ByteArrayViewVarHandle(typeof(int[]), NATIVE_BYTE_ORDER);
    /// <summary>
    /// A {@link VarHandle} to read/write native endian {@code long} from a byte array. Shape: {@code
    /// long vh.get(byte[] arr, int ofs)} and {@code void vh.set(byte[] arr, int ofs, long val)}
    /// 
    /// <p>Warning: This handle uses default order only in production environments, during testing we
    /// randomize it. If you need to communicate with native APIs (e.g., Java's Panama API), use {@link
    /// ByteOrder#nativeOrder()}.
    /// </summary>
    public static readonly VarHandle VH_NATIVE_LONG = MethodHandles.ByteArrayViewVarHandle(typeof(long[]), NATIVE_BYTE_ORDER);
    /// <summary>
    /// A {@link VarHandle} to read/write native endian {@code float} from a byte array. Shape: {@code
    /// float vh.get(byte[] arr, int ofs)} and {@code void vh.set(byte[] arr, int ofs, float val)}
    /// 
    /// <p>Warning: This handle uses default order only in production environments, during testing we
    /// randomize it. If you need to communicate with native APIs (e.g., Java's Panama API), use {@link
    /// ByteOrder#nativeOrder()}.
    /// </summary>
    public static readonly VarHandle VH_NATIVE_FLOAT = MethodHandles.ByteArrayViewVarHandle(typeof(float[]), NATIVE_BYTE_ORDER);
    /// <summary>
    /// A {@link VarHandle} to read/write native endian {@code double} from a byte array. Shape: {@code
    /// double vh.get(byte[] arr, int ofs)} and {@code void vh.set(byte[] arr, int ofs, double val)}
    /// 
    /// <p>Warning: This handle uses default order only in production environments, during testing we
    /// randomize it. If you need to communicate with native APIs (e.g., Java's Panama API), use {@link
    /// ByteOrder#nativeOrder()}.
    /// </summary>
    public static readonly VarHandle VH_NATIVE_DOUBLE = MethodHandles.ByteArrayViewVarHandle(typeof(double[]), NATIVE_BYTE_ORDER);
    /// <summary>
    /// A {@link VarHandle} to read/write big endian {@code short} from a byte array. Shape: {@code
    /// short vh.get(byte[] arr, int ofs)} and {@code void vh.set(byte[] arr, int ofs, short val)}
    /// </summary>
    /// <remarks>@deprecatedBetter use little endian unless it is needed for backwards compatibility.</remarks>
    public static readonly VarHandle VH_BE_SHORT = MethodHandles.ByteArrayViewVarHandle(typeof(short[]), ByteOrder.BIG_ENDIAN);
    /// <summary>
    /// A {@link VarHandle} to read/write big endian {@code int} from a byte array. Shape: {@code int
    /// vh.get(byte[] arr, int ofs)} and {@code void vh.set(byte[] arr, int ofs, int val)}
    /// </summary>
    /// <remarks>@deprecatedBetter use little endian unless it is needed for backwards compatibility.</remarks>
    public static readonly VarHandle VH_BE_INT = MethodHandles.ByteArrayViewVarHandle(typeof(int[]), ByteOrder.BIG_ENDIAN);
    /// <summary>
    /// A {@link VarHandle} to read/write big endian {@code long} from a byte array. Shape: {@code long
    /// vh.get(byte[] arr, int ofs)} and {@code void vh.set(byte[] arr, int ofs, long val)}
    /// </summary>
    /// <remarks>@deprecatedBetter use little endian unless it is needed for backwards compatibility.</remarks>
    public static readonly VarHandle VH_BE_LONG = MethodHandles.ByteArrayViewVarHandle(typeof(long[]), ByteOrder.BIG_ENDIAN);
    /// <summary>
    /// A {@link VarHandle} to read/write big endian {@code float} from a byte array. Shape: {@code
    /// float vh.get(byte[] arr, int ofs)} and {@code void vh.set(byte[] arr, int ofs, float val)}
    /// </summary>
    /// <remarks>@deprecatedBetter use little endian unless it is needed for backwards compatibility.</remarks>
    public static readonly VarHandle VH_BE_FLOAT = MethodHandles.ByteArrayViewVarHandle(typeof(float[]), ByteOrder.BIG_ENDIAN);
    /// <summary>
    /// A {@link VarHandle} to read/write big endian {@code double} from a byte array. Shape: {@code
    /// double vh.get(byte[] arr, int ofs)} and {@code void vh.set(byte[] arr, int ofs, double val)}
    /// </summary>
    /// <remarks>@deprecatedBetter use little endian unless it is needed for backwards compatibility.</remarks>
    public static readonly VarHandle VH_BE_DOUBLE = MethodHandles.ByteArrayViewVarHandle(typeof(double[]), ByteOrder.BIG_ENDIAN);
    /// <summary>
    /// returns the next highest power of two, or the current value if it's already a power of two or
    /// zero
    /// </summary>
    public static int NextHighestPowerOfTwo(int v)
    {
        v--;
        v |= v >> 1;
        v |= v >> 2;
        v |= v >> 4;
        v |= v >> 8;
        v |= v >> 16;
        v++;
        return v;
    }

    /// <summary>
    /// returns the next highest power of two, or the current value if it's already a power of two or
    /// zero
    /// </summary>
    public static long NextHighestPowerOfTwo(long v)
    {
        v--;
        v |= v >> 1;
        v |= v >> 2;
        v |= v >> 4;
        v |= v >> 8;
        v |= v >> 16;
        v |= v >> 32;
        v++;
        return v;
    }

    // magic numbers for bit interleaving
    private static readonly long MAGIC0 = 0x5555555555555555L;
    private static readonly long MAGIC1 = 0x3333333333333333L;
    private static readonly long MAGIC2 = 0x0F0F0F0F0F0F0F0FL;
    private static readonly long MAGIC3 = 0x00FF00FF00FF00FFL;
    private static readonly long MAGIC4 = 0x0000FFFF0000FFFFL;
    private static readonly long MAGIC5 = 0x00000000FFFFFFFFL;
    private static readonly long MAGIC6 = 0xAAAAAAAAAAAAAAAAL;
    // shift values for bit interleaving
    private static readonly long SHIFT0 = 1;
    private static readonly long SHIFT1 = 2;
    private static readonly long SHIFT2 = 4;
    private static readonly long SHIFT3 = 8;
    private static readonly long SHIFT4 = 16;
    /// <summary>
    /// Interleaves the first 32 bits of each long value
    /// 
    /// <p>Adapted from: http://graphics.stanford.edu/~seander/bithacks.html#InterleaveBMN
    /// </summary>
    public static long Interleave(int even, int odd)
    {
        long v1 = 0x00000000FFFFFFFFL & even;
        long v2 = 0x00000000FFFFFFFFL & odd;
        v1 = (v1 | (v1 << SHIFT4)) & MAGIC4;
        v1 = (v1 | (v1 << SHIFT3)) & MAGIC3;
        v1 = (v1 | (v1 << SHIFT2)) & MAGIC2;
        v1 = (v1 | (v1 << SHIFT1)) & MAGIC1;
        v1 = (v1 | (v1 << SHIFT0)) & MAGIC0;
        v2 = (v2 | (v2 << SHIFT4)) & MAGIC4;
        v2 = (v2 | (v2 << SHIFT3)) & MAGIC3;
        v2 = (v2 | (v2 << SHIFT2)) & MAGIC2;
        v2 = (v2 | (v2 << SHIFT1)) & MAGIC1;
        v2 = (v2 | (v2 << SHIFT0)) & MAGIC0;
        return (v2 << 1) | v1;
    }

    /// <summary>
    /// Extract just the even-bits value as a long from the bit-interleaved value
    /// </summary>
    public static long Deinterleave(long b)
    {
        b &= MAGIC0;
        b = (b ^ (b >>> SHIFT0)) & MAGIC1;
        b = (b ^ (b >>> SHIFT1)) & MAGIC2;
        b = (b ^ (b >>> SHIFT2)) & MAGIC3;
        b = (b ^ (b >>> SHIFT3)) & MAGIC4;
        b = (b ^ (b >>> SHIFT4)) & MAGIC5;
        return b;
    }

    /// <summary>
    /// flip flops odd with even bits
    /// </summary>
    public static long FlipFlop(long b)
    {
        return ((b & MAGIC6) >>> 1) | ((b & MAGIC0) << 1);
    }

    /// <summary>
    /// Same as {@link #zigZagEncode(long)} but on integers.
    /// </summary>
    public static int ZigZagEncode(int i)
    {
        return (i >> 31) ^ (i << 1);
    }

    /// <summary>
    /// <a href="https://developers.google.com/protocol-buffers/docs/encoding#types">Zig-zag</a> encode
    /// the provided long. Assuming the input is a signed long whose absolute value can be stored on
    /// <code>n</code> bits, the returned value will be an unsigned long that can be stored on <code>
    /// n+1</code> bits.
    /// </summary>
    public static long ZigZagEncode(long l)
    {
        return (l >> 63) ^ (l << 1);
    }

    /// <summary>
    /// Decode an int previously encoded with {@link #zigZagEncode(int)}.
    /// </summary>
    public static int ZigZagDecode(int i)
    {
        return ((i >>> 1) ^ -(i & 1));
    }

    /// <summary>
    /// Decode a long previously encoded with {@link #zigZagEncode(long)}.
    /// </summary>
    public static long ZigZagDecode(long l)
    {
        return ((l >>> 1) ^ -(l & 1));
    }

    /// <summary>
    /// Return true if, and only if, the provided integer - treated as an unsigned integer - is either
    /// 0 or a power of two.
    /// </summary>
    public static bool IsZeroOrPowerOfTwo(int x)
    {
        return (x & (x - 1)) == 0;
    }
}