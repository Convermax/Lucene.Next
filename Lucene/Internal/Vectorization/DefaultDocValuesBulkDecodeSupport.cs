using Lucene.Util;

namespace Lucene.Internal.Vectorization;

/// <summary>
/// Scalar (non-SIMD) implementation of <see cref="IDocValuesBulkDecodeSupport"/>.
/// </summary>
internal sealed class DefaultDocValuesBulkDecodeSupport : IDocValuesBulkDecodeSupport
{
    internal static readonly DefaultDocValuesBulkDecodeSupport INSTANCE = new DefaultDocValuesBulkDecodeSupport();
    private static readonly int BYTES_PER_24_BIT_VALUE = 24 / (sizeof(byte) * 8);
    private static readonly int BYTES_PER_40_BIT_VALUE = 40 / (sizeof(byte) * 8);
    private static readonly int BYTES_PER_48_BIT_VALUE = 48 / (sizeof(byte) * 8);
    private static readonly int BYTES_PER_56_BIT_VALUE = 56 / (sizeof(byte) * 8);
    private DefaultDocValuesBulkDecodeSupport()
    {
    }

    public void DecodeByteAligned(byte[] bytes, int bytesOffset, int bitsPerValue, long[] values, int valuesOffset, int count)
    {
        switch (bitsPerValue)
        {
            case sizeof(byte) * 8:
                Decode8(bytes, bytesOffset, values, valuesOffset, count);
                break;
            case sizeof(short) * 8:
                Decode16(bytes, bytesOffset, values, valuesOffset, count);
                break;
            case 24:
                Decode24(bytes, bytesOffset, values, valuesOffset, count);
                break;
            case sizeof(int) * 8:
                Decode32(bytes, bytesOffset, values, valuesOffset, count);
                break;
            case 40:
                Decode40(bytes, bytesOffset, values, valuesOffset, count);
                break;
            case 48:
                Decode48(bytes, bytesOffset, values, valuesOffset, count);
                break;
            case 56:
                Decode56(bytes, bytesOffset, values, valuesOffset, count);
                break;
            case sizeof(long) * 8:
                Decode64(bytes, bytesOffset, values, valuesOffset, count);
                break;
            default:
                throw new ArgumentException("unsupported bitsPerValue: " + bitsPerValue);
        }
    }

    private static void Decode8(byte[] bytes, int bytesOffset, long[] values, int valuesOffset, int count)
    {
        for (int vi = valuesOffset, bi = bytesOffset, end = valuesOffset + count; vi < end; vi++, bi++)
        {
            values[vi] = (long)(ulong)bytes[bi];
        }
    }

    private static void Decode16(byte[] bytes, int bytesOffset, long[] values, int valuesOffset, int count)
    {
        for (int vi = valuesOffset, bi = bytesOffset, end = valuesOffset + count; vi < end; vi++, bi += sizeof(short))
        {
            values[vi] = unchecked((long)ShortUtils.ToUnsignedLong((short)BitUtil.VH_LE_SHORT.Get(bytes, bi)));
        }
    }

    private static void Decode24(byte[] bytes, int bytesOffset, long[] values, int valuesOffset, int count)
    {
        for (int vi = valuesOffset, bi = bytesOffset, end = valuesOffset + count; vi < end; vi++, bi += BYTES_PER_24_BIT_VALUE)
        {
            values[vi] = ((int)BitUtil.VH_LE_INT.Get(bytes, bi)) & 0xFFFFFFL;
        }
    }

    private static void Decode32(byte[] bytes, int bytesOffset, long[] values, int valuesOffset, int count)
    {
        for (int vi = valuesOffset, bi = bytesOffset, end = valuesOffset + count; vi < end; vi++, bi += sizeof(int))
        {
            values[vi] = (uint)(int)BitUtil.VH_LE_INT.Get(bytes, bi);
        }
    }

    private static void Decode40(byte[] bytes, int bytesOffset, long[] values, int valuesOffset, int count)
    {
        for (int vi = valuesOffset, bi = bytesOffset, end = valuesOffset + count; vi < end; vi++, bi += BYTES_PER_40_BIT_VALUE)
        {
            values[vi] = ((long)BitUtil.VH_LE_LONG.Get(bytes, bi)) & 0xFFFFFFFFFFL;
        }
    }

    private static void Decode48(byte[] bytes, int bytesOffset, long[] values, int valuesOffset, int count)
    {
        for (int vi = valuesOffset, bi = bytesOffset, end = valuesOffset + count; vi < end; vi++, bi += BYTES_PER_48_BIT_VALUE)
        {
            values[vi] = ((long)BitUtil.VH_LE_LONG.Get(bytes, bi)) & 0xFFFFFFFFFFFFL;
        }
    }

    private static void Decode56(byte[] bytes, int bytesOffset, long[] values, int valuesOffset, int count)
    {
        for (int vi = valuesOffset, bi = bytesOffset, end = valuesOffset + count; vi < end; vi++, bi += BYTES_PER_56_BIT_VALUE)
        {
            values[vi] = ((long)BitUtil.VH_LE_LONG.Get(bytes, bi)) & 0xFFFFFFFFFFFFFFL;
        }
    }

    private static void Decode64(byte[] bytes, int bytesOffset, long[] values, int valuesOffset, int count)
    {
        for (int vi = valuesOffset, bi = bytesOffset, end = valuesOffset + count; vi < end; vi++, bi += sizeof(long))
        {
            values[vi] = (long)BitUtil.VH_LE_LONG.Get(bytes, bi);
        }
    }
}
