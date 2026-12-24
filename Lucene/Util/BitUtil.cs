namespace Lucene.Util;

/// <summary>
/// A variety of high efficiency bit twiddling routines and encoders for primitives.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class BitUtil
{
    // no instance
    private BitUtil()
    {
    }

    /// <summary>
    /// <para>
    /// Native byte order.
    /// </para>
    /// <para>
    /// Warning: This constant is <c>ByteOrder.NativeOrder()</c> only in production environments,
    /// during testing we randomize it. If you need to communicate with native APIs (e.g., Java's
    /// Panama API), use <c>ByteOrder.NativeOrder()</c>.
    /// </para>
    /// </summary>
    public static readonly ByteOrder NATIVE_BYTE_ORDER = GetNativeByteOrder();
    private static ByteOrder GetNativeByteOrder()
    {
        try
        {
            var prop = JavaSystem.GetProperty("tests.seed");
            if (prop != null)
            {
                return (prop.HashCode() % 2 == 0) ? ByteOrder.LittleEndian : ByteOrder.BigEndian;
            }
        }
        catch (SecurityException)
        {
        }

        return BitConverter.IsLittleEndian ? ByteOrder.LittleEndian : ByteOrder.BigEndian;
    }

    /// <summary>
    /// A <see cref="VarHandle{T}"/> to read/write little endian <c>short</c> from/to a byte array. Shape:
    /// <c>short vh.get(byte[] arr, int ofs)</c> and <c>void vh.set(byte[] arr, int ofs, short val)</c>
    /// </summary>
    public static readonly VarHandle<short> VH_LE_SHORT = MethodHandles.ByteArrayViewVarHandle<short>(ByteOrder.LittleEndian);
    /// <summary>
    /// A <see cref="VarHandle{T}"/> to read/write little endian <c>int</c> from a byte array. Shape: <c>int vh.get(byte[] arr, int ofs)</c> and <c>void vh.set(byte[] arr, int ofs, int val)</c>
    /// </summary>
    public static readonly VarHandle<int> VH_LE_INT = MethodHandles.ByteArrayViewVarHandle<int>(ByteOrder.LittleEndian);
    /// <summary>
    /// A <see cref="VarHandle{T}"/> to read/write little endian <c>long</c> from a byte array. Shape: <c>long vh.get(byte[] arr, int ofs)</c> and <c>void vh.set(byte[] arr, int ofs, long val)</c>
    /// </summary>
    public static readonly VarHandle<long> VH_LE_LONG = MethodHandles.ByteArrayViewVarHandle<long>(ByteOrder.LittleEndian);
    /// <summary>
    /// A <see cref="VarHandle{T}"/> to read/write little endian <c>float</c> from a byte array. Shape: <c>float vh.get(byte[] arr, int ofs)</c> and <c>void vh.set(byte[] arr, int ofs, float val)</c>
    /// </summary>
    public static readonly VarHandle<float> VH_LE_FLOAT = MethodHandles.ByteArrayViewVarHandle<float>(ByteOrder.LittleEndian);
    /// <summary>
    /// A <see cref="VarHandle{T}"/> to read/write little endian <c>double</c> from a byte array. Shape: <c>double vh.get(byte[] arr, int ofs)</c> and <c>void vh.set(byte[] arr, int ofs, double val)</c>
    /// </summary>
    public static readonly VarHandle<double> VH_LE_DOUBLE = MethodHandles.ByteArrayViewVarHandle<double>(ByteOrder.LittleEndian);
    /// <summary>
    /// <para>
    /// A <see cref="VarHandle{T}"/> to read/write native endian <c>short</c> from/to a byte array. Shape:
    /// <c>short vh.get(byte[] arr, int ofs)</c> and <c>void vh.set(byte[] arr, int ofs, short val)</c>
    /// </para>
    /// <para>
    /// Warning: This handle uses default order only in production environments, during testing we
    /// randomize it. If you need to communicate with native APIs (e.g., Java's Panama API), use <c>ByteOrder.NativeOrder()</c>.
    /// </para>
    /// </summary>
    public static readonly VarHandle<short> VH_NATIVE_SHORT = MethodHandles.ByteArrayViewVarHandle<short>(NATIVE_BYTE_ORDER);
    /// <summary>
    /// <para>
    /// A <see cref="VarHandle{T}"/> to read/write native endian <c>int</c> from a byte array. Shape: <c>int vh.get(byte[] arr, int ofs)</c> and <c>void vh.set(byte[] arr, int ofs, int val)</c>
    /// </para>
    /// <para>
    /// Warning: This handle uses default order only in production environments, during testing we
    /// randomize it. If you need to communicate with native APIs (e.g., Java's Panama API), use <c>ByteOrder.NativeOrder()</c>.
    /// </para>
    /// </summary>
    public static readonly VarHandle<int> VH_NATIVE_INT = MethodHandles.ByteArrayViewVarHandle<int>(NATIVE_BYTE_ORDER);
    /// <summary>
    /// <para>
    /// A <see cref="VarHandle{T}"/> to read/write native endian <c>long</c> from a byte array. Shape: <c>long vh.get(byte[] arr, int ofs)</c> and <c>void vh.set(byte[] arr, int ofs, long val)</c>
    /// </para>
    /// <para>
    /// Warning: This handle uses default order only in production environments, during testing we
    /// randomize it. If you need to communicate with native APIs (e.g., Java's Panama API), use <c>ByteOrder.NativeOrder()</c>.
    /// </para>
    /// </summary>
    public static readonly VarHandle<long> VH_NATIVE_LONG = MethodHandles.ByteArrayViewVarHandle<long>(NATIVE_BYTE_ORDER);
    /// <summary>
    /// <para>
    /// A <see cref="VarHandle{T}"/> to read/write native endian <c>float</c> from a byte array. Shape: <c>float vh.get(byte[] arr, int ofs)</c> and <c>void vh.set(byte[] arr, int ofs, float val)</c>
    /// </para>
    /// <para>
    /// Warning: This handle uses default order only in production environments, during testing we
    /// randomize it. If you need to communicate with native APIs (e.g., Java's Panama API), use <c>ByteOrder.NativeOrder()</c>.
    /// </para>
    /// </summary>
    public static readonly VarHandle<float> VH_NATIVE_FLOAT = MethodHandles.ByteArrayViewVarHandle<float>(NATIVE_BYTE_ORDER);
    /// <summary>
    /// <para>
    /// A <see cref="VarHandle{T}"/> to read/write native endian <c>double</c> from a byte array. Shape: <c>double vh.get(byte[] arr, int ofs)</c> and <c>void vh.set(byte[] arr, int ofs, double val)</c>
    /// </para>
    /// <para>
    /// Warning: This handle uses default order only in production environments, during testing we
    /// randomize it. If you need to communicate with native APIs (e.g., Java's Panama API), use <c>ByteOrder.NativeOrder()</c>.
    /// </para>
    /// </summary>
    public static readonly VarHandle<double> VH_NATIVE_DOUBLE = MethodHandles.ByteArrayViewVarHandle<double>(NATIVE_BYTE_ORDER);
    /// <summary>
    /// A <see cref="VarHandle{T}"/> to read/write big endian <c>short</c> from a byte array. Shape: <c>short vh.get(byte[] arr, int ofs)</c> and <c>void vh.set(byte[] arr, int ofs, short val)</c>
    /// </summary>
    /// <remarks>Deprecated: Better use little endian unless it is needed for backwards compatibility.</remarks>
    public static readonly VarHandle<short> VH_BE_SHORT = MethodHandles.ByteArrayViewVarHandle<short>(ByteOrder.BigEndian);
    /// <summary>
    /// A <see cref="VarHandle{T}"/> to read/write big endian <c>int</c> from a byte array. Shape: <c>int vh.get(byte[] arr, int ofs)</c> and <c>void vh.set(byte[] arr, int ofs, int val)</c>
    /// </summary>
    /// <remarks>Deprecated: Better use little endian unless it is needed for backwards compatibility.</remarks>
    public static readonly VarHandle<int> VH_BE_INT = MethodHandles.ByteArrayViewVarHandle<int>(ByteOrder.BigEndian);
    /// <summary>
    /// A <see cref="VarHandle{T}"/> to read/write big endian <c>long</c> from a byte array. Shape: <c>long vh.get(byte[] arr, int ofs)</c> and <c>void vh.set(byte[] arr, int ofs, long val)</c>
    /// </summary>
    /// <remarks>Deprecated: Better use little endian unless it is needed for backwards compatibility.</remarks>
    public static readonly VarHandle<long> VH_BE_LONG = MethodHandles.ByteArrayViewVarHandle<long>(ByteOrder.BigEndian);
    /// <summary>
    /// A <see cref="VarHandle{T}"/> to read/write big endian <c>float</c> from a byte array. Shape: <c>float vh.get(byte[] arr, int ofs)</c> and <c>void vh.set(byte[] arr, int ofs, float val)</c>
    /// </summary>
    /// <remarks>Deprecated: Better use little endian unless it is needed for backwards compatibility.</remarks>
    public static readonly VarHandle<float> VH_BE_FLOAT = MethodHandles.ByteArrayViewVarHandle<float>(ByteOrder.BigEndian);
    /// <summary>
    /// A <see cref="VarHandle{T}"/> to read/write big endian <c>double</c> from a byte array. Shape: <c>double vh.get(byte[] arr, int ofs)</c> and <c>void vh.set(byte[] arr, int ofs, double val)</c>
    /// </summary>
    /// <remarks>Deprecated: Better use little endian unless it is needed for backwards compatibility.</remarks>
    public static readonly VarHandle<double> VH_BE_DOUBLE = MethodHandles.ByteArrayViewVarHandle<double>(ByteOrder.BigEndian);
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
    private static readonly long MAGIC6 = unchecked((long)0xAAAAAAAAAAAAAAAAL);
    // shift values for bit interleaving
    private static readonly int SHIFT0 = 1;
    private static readonly int SHIFT1 = 2;
    private static readonly int SHIFT2 = 4;
    private static readonly int SHIFT3 = 8;
    private static readonly int SHIFT4 = 16;
    /// <summary>
    /// <para>
    /// Interleaves the first 32 bits of each long value
    /// </para>
    /// <para>
    /// Adapted from: http://graphics.stanford.edu/~seander/bithacks.html#InterleaveBMN
    /// </para>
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
    /// Same as <see cref="ZigZagEncode(long)"/> but on integers.
    /// </summary>
    public static int ZigZagEncode(int i)
    {
        return (i >> 31) ^ (i << 1);
    }

    /// <summary>
    /// <see href="https://developers.google.com/protocol-buffers/docs/encoding#types">Zig-zag</see> encode
    /// the provided long. Assuming the input is a signed long whose absolute value can be stored on
    /// <c>n</c> bits, the returned value will be an unsigned long that can be stored on <c>n+1</c> bits.
    /// </summary>
    public static long ZigZagEncode(long l)
    {
        return (l >> 63) ^ (l << 1);
    }

    /// <summary>
    /// Decode an int previously encoded with <see cref="ZigZagEncode(int)"/>.
    /// </summary>
    public static int ZigZagDecode(int i)
    {
        return ((i >>> 1) ^ -(i & 1));
    }

    /// <summary>
    /// Decode a long previously encoded with <see cref="ZigZagEncode(long)"/>.
    /// </summary>
    public static long ZigZagDecode(long l)
    {
        return ((l >>> 1) ^ -(l & 1L));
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
