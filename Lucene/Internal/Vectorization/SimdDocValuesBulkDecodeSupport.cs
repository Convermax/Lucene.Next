using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace Lucene.Internal.Vectorization;

internal sealed class SimdDocValuesBulkDecodeSupport : IDocValuesBulkDecodeSupport
{
    internal static readonly SimdDocValuesBulkDecodeSupport Instance = new SimdDocValuesBulkDecodeSupport();

    private SimdDocValuesBulkDecodeSupport()
    {
    }

    public void DecodeByteAligned(byte[] bytes, int bytesOffset, int bitsPerValue, long[] values, int valuesOffset, int count)
    {
        if (!BitConverter.IsLittleEndian)
        {
            DefaultDocValuesBulkDecodeSupport.Instance.DecodeByteAligned(bytes, bytesOffset, bitsPerValue, values, valuesOffset, count);
            return;
        }

        switch (bitsPerValue)
        {
            case 8:
                Decode8(bytes, bytesOffset, values, valuesOffset, count);
                break;
            case 16:
                Decode16(bytes, bytesOffset, values, valuesOffset, count);
                break;
            case 24:
                Decode24(bytes, bytesOffset, values, valuesOffset, count);
                break;
            case 32:
                Decode32(bytes, bytesOffset, values, valuesOffset, count);
                break;
            case 40:
                DecodeMasked64Simd(bytes, bytesOffset, values, valuesOffset, count, 5, 0xFFFFFFFFFFUL,
                    Vector128.Create((byte)0, 1, 2, 3, 4, 0x80, 0x80, 0x80, 5, 6, 7, 8, 9, 0x80, 0x80, 0x80));
                break;
            case 48:
                DecodeMasked64Simd(bytes, bytesOffset, values, valuesOffset, count, 6, 0xFFFFFFFFFFFFUL,
                    Vector128.Create((byte)0, 1, 2, 3, 4, 5, 0x80, 0x80, 6, 7, 8, 9, 10, 11, 0x80, 0x80));
                break;
            case 56:
                DecodeMasked64Simd(bytes, bytesOffset, values, valuesOffset, count, 7, 0xFFFFFFFFFFFFFFUL,
                    Vector128.Create((byte)0, 1, 2, 3, 4, 5, 6, 0x80, 7, 8, 9, 10, 11, 12, 13, 0x80));
                break;
            case 64:
                MemoryMarshal.Cast<byte, long>(bytes.AsSpan(bytesOffset, count * sizeof(long)))
                    .CopyTo(values.AsSpan(valuesOffset, count));
                break;
            default:
                throw new ArgumentException("unsupported bitsPerValue: " + bitsPerValue);
        }
    }

    private static void Decode8(byte[] bytes, int bytesOffset, long[] values, int valuesOffset, int count)
    {
        var src = bytes.AsSpan(bytesOffset);
        var dst = values.AsSpan(valuesOffset, count);
        int i = 0;
        if (Avx2.IsSupported && count >= 4)
        {
            var vDst = MemoryMarshal.Cast<long, Vector256<long>>(dst);
            for (int vIdx = 0; vIdx < vDst.Length; vIdx++)
            {
                var raw = Vector128.CreateScalarUnsafe(MemoryMarshal.Read<uint>(src.Slice(vIdx * 4))).AsByte();
                vDst[vIdx] = Avx2.ConvertToVector256Int64(raw);
            }

            i = vDst.Length * 4;
        }
        else if (Sse41.IsSupported && count >= 2)
        {
            var vDst = MemoryMarshal.Cast<long, Vector128<long>>(dst);
            for (int vIdx = 0; vIdx < vDst.Length; vIdx++)
            {
                var raw = Vector128.CreateScalarUnsafe(MemoryMarshal.Read<ushort>(src.Slice(vIdx * 2))).AsByte();
                vDst[vIdx] = Sse41.ConvertToVector128Int64(raw);
            }

            i = vDst.Length * 2;
        }

        for (; i < count; i++)
        {
            dst[i] = src[i];
        }
    }

    private static void Decode16(byte[] bytes, int bytesOffset, long[] values, int valuesOffset, int count)
    {
        var src = bytes.AsSpan(bytesOffset);
        var dst = values.AsSpan(valuesOffset, count);
        int i = 0;
        if (Avx2.IsSupported && count >= 4)
        {
            var vDst = MemoryMarshal.Cast<long, Vector256<long>>(dst);
            for (int vIdx = 0; vIdx < vDst.Length; vIdx++)
            {
                var raw = Vector128.CreateScalarUnsafe(MemoryMarshal.Read<ulong>(src.Slice(vIdx * 8))).AsUInt16();
                vDst[vIdx] = Avx2.ConvertToVector256Int64(raw);
            }

            i = vDst.Length * 4;
        }
        else if (Sse41.IsSupported && count >= 2)
        {
            var vDst = MemoryMarshal.Cast<long, Vector128<long>>(dst);
            for (int vIdx = 0; vIdx < vDst.Length; vIdx++)
            {
                var raw = Vector128.CreateScalarUnsafe(MemoryMarshal.Read<uint>(src.Slice(vIdx * 4))).AsUInt16();
                vDst[vIdx] = Sse41.ConvertToVector128Int64(raw);
            }

            i = vDst.Length * 2;
        }
        else if (Vector128.IsHardwareAccelerated && count >= 2)
        {
            var vDst = MemoryMarshal.Cast<long, Vector128<long>>(dst);
            for (int vIdx = 0; vIdx < vDst.Length; vIdx++)
            {
                var raw = Vector128.CreateScalarUnsafe(MemoryMarshal.Read<uint>(src.Slice(vIdx * 4))).AsUInt16();
                vDst[vIdx] = Vector128.WidenLower(Vector128.WidenLower(raw)).AsInt64();
            }

            i = vDst.Length * 2;
        }

        for (; i < count; i++)
        {
            dst[i] = BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(i * 2));
        }
    }

    private static void Decode24(byte[] bytes, int bytesOffset, long[] values, int valuesOffset, int count)
    {
        var src = bytes.AsSpan(bytesOffset);
        var dst = values.AsSpan(valuesOffset, count);
        int endByte = count * 3;
        int vi = 0;
        int bi = 0;
        if (Avx2.IsSupported && endByte >= 16)
        {
            var mask = Vector128.Create(
                (byte)0, 1, 2, 0x80,
                3, 4, 5, 0x80,
                6, 7, 8, 0x80,
                9, 10, 11, 0x80);
            for (; bi + 16 <= endByte; bi += 12, vi += 4)
            {
                var raw = Vector128.Create<byte>(src.Slice(bi));
                var unpacked = Ssse3.Shuffle(raw, mask).AsUInt32();
                Avx2.ConvertToVector256Int64(unpacked).CopyTo(dst.Slice(vi));
            }
        }

        for (; vi < count; vi++, bi += 3)
        {
            dst[vi] = BinaryPrimitives.ReadUInt32LittleEndian(src.Slice(bi)) & 0xFFFFFFL;
        }
    }

    private static void Decode32(byte[] bytes, int bytesOffset, long[] values, int valuesOffset, int count)
    {
        var src = bytes.AsSpan(bytesOffset);
        var dst = values.AsSpan(valuesOffset, count);
        int i = 0;
        if (Avx2.IsSupported && count >= 4)
        {
            var vSrc = MemoryMarshal.Cast<byte, Vector128<uint>>(src.Slice(0, count * 4));
            var vDst = MemoryMarshal.Cast<long, Vector256<long>>(dst);
            for (int vIdx = 0; vIdx < vDst.Length; vIdx++)
            {
                vDst[vIdx] = Avx2.ConvertToVector256Int64(vSrc[vIdx]);
            }

            i = vDst.Length * 4;
        }
        else if (Sse41.IsSupported && count >= 2)
        {
            var vDst = MemoryMarshal.Cast<long, Vector128<long>>(dst);
            for (int vIdx = 0; vIdx < vDst.Length; vIdx++)
            {
                var raw = Vector128.CreateScalarUnsafe(MemoryMarshal.Read<ulong>(src.Slice(vIdx * 8))).AsUInt32();
                vDst[vIdx] = Sse41.ConvertToVector128Int64(raw);
            }

            i = vDst.Length * 2;
        }
        else if (Vector128.IsHardwareAccelerated && count >= 2)
        {
            var vDst = MemoryMarshal.Cast<long, Vector128<long>>(dst);
            for (int vIdx = 0; vIdx < vDst.Length; vIdx++)
            {
                var raw = Vector128.CreateScalarUnsafe(MemoryMarshal.Read<ulong>(src.Slice(vIdx * 8))).AsUInt32();
                vDst[vIdx] = Vector128.WidenLower(raw).AsInt64();
            }

            i = vDst.Length * 2;
        }

        for (; i < count; i++)
        {
            dst[i] = BinaryPrimitives.ReadUInt32LittleEndian(src.Slice(i * 4));
        }
    }

    private static void DecodeMasked64Simd(byte[] bytes, int bytesOffset, long[] values, int valuesOffset, int count, int bytesPerValue, ulong mask, Vector128<byte> shuffleMask)
    {
        var src = bytes.AsSpan(bytesOffset);
        var dst = values.AsSpan(valuesOffset, count);
        int endByte = count * bytesPerValue;
        int vi = 0;
        int bi = 0;
        if (Ssse3.IsSupported && endByte >= 16)
        {
            int step = bytesPerValue * 2;
            for (; bi + 16 <= endByte; bi += step, vi += 2)
            {
                var raw = Vector128.Create<byte>(src.Slice(bi));
                Ssse3.Shuffle(raw, shuffleMask).AsInt64().CopyTo(dst.Slice(vi));
            }
        }

        for (; vi < count; vi++, bi += bytesPerValue)
        {
            dst[vi] = (long)(BinaryPrimitives.ReadUInt64LittleEndian(src.Slice(bi)) & mask);
        }
    }
}
