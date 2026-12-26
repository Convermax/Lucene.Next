using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace Lucene.Util.Packed;

/// <summary>
/// Which numbers of those that <see cref="DirectWriter"/> has written lie in a range. They are compared as they lie in the file: each is only brought
/// into a lane of its own, and there the bounds are moved by as many bits as the number is. Java unpacks every number first.
/// </summary>
internal static class DirectRange
{
    /// <summary>
    /// How much longer than the numbers the memory has to be: a vector is loaded from where its first number begins.
    /// </summary>
    internal const int Padding = 64;

    /// <summary>
    /// Compares blocks of 64 numbers, and gives 64 bits for each block.
    /// </summary>
    /// <param name="bytes">where the first block begins, with <see cref="Padding"/> bytes behind the last one</param>
    /// <param name="min">the smallest number that matches</param>
    /// <param name="max">the largest one. Both have to be numbers of this width, <c>min &lt;= max</c></param>
    internal static void Match(ReadOnlySpan<byte> bytes, int bitsPerValue, long min, long max, Span<ulong> matches)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(bytes.Length, matches.Length * bitsPerValue * (DirectBlock.Size / 8) + Padding);
        ref byte from = ref MemoryMarshal.GetReference(bytes);
        if (!Vector128.IsHardwareAccelerated || !BitConverter.IsLittleEndian)
        {
            MatchOneByOne(ref from, bitsPerValue, min, max, matches);
        }
        else if (bitsPerValue <= 8)
        {
            Match<byte>(ref from, bitsPerValue, min, max, matches);
        }
        else if (bitsPerValue <= 16)
        {
            Match<ushort>(ref from, bitsPerValue, min, max, matches);
        }
        else if (bitsPerValue <= 32)
        {
            Match<uint>(ref from, bitsPerValue, min, max, matches);
        }
        else
        {
            Match<ulong>(ref from, bitsPerValue, min, max, matches);
        }
    }

    private static void Match<T>(ref byte from, int bitsPerValue, long min, long max, Span<ulong> matches)
        where T : unmanaged, IBinaryInteger<T>
    {
        // The numbers of 16 bytes: an even count of them always ends with a whole byte. Which bytes each one is in, and how many bits it is off there
        Span<byte> places = stackalloc byte[Vector512<byte>.Count];
        Span<T> masks = stackalloc T[Vector512<T>.Count], mins = stackalloc T[Vector512<T>.Count], ranges = stackalloc T[Vector512<T>.Count];
        int size = Unsafe.SizeOf<T>(), repeat = Vector512.IsHardwareAccelerated && Avx512Vbmi.IsSupported ? Vector512<T>.Count : Vector128<T>.Count;
        for (int i = 0; i < Vector512<T>.Count; i++)
        {
            int bit = i % repeat * bitsPerValue, off = bit & 7;
            for (int b = 0; b < size; b++)
            {
                // what lies beyond is masked, so any byte will do
                places[i * size + b] = (byte)Math.Min((bit >> 3) + b, repeat * size - 1);
            }

            masks[i] = T.CreateTruncating(ulong.MaxValue >>> (64 - bitsPerValue) << off);
            mins[i] = T.CreateTruncating(min << off);
            ranges[i] = T.CreateTruncating(max - min << off);
        }

        nuint step = (nuint)(repeat * bitsPerValue / 8), at = 0;
        if (Vector512.IsHardwareAccelerated && Avx512Vbmi.IsSupported)
        {
            Vector512<byte> place = Vector512.Create<byte>(places);
            Vector512<T> mask = Vector512.Create<T>(masks), first = Vector512.Create<T>(mins), range = Vector512.Create<T>(ranges);
            for (int block = 0; block < matches.Length; block++)
            {
                ulong found = 0;
                for (int i = 0; i < DirectBlock.Size; i += Vector512<T>.Count, at += step)
                {
                    Vector512<T> values = Avx512Vbmi.PermuteVar64x8(Vector512.LoadUnsafe(ref from, at), place).As<byte, T>() & mask;
                    found |= Vector512.LessThanOrEqual(values - first, range).ExtractMostSignificantBits() << i;
                }

                matches[block] = found;
            }
        }
        else if (Avx2.IsSupported)
        {
            Vector256<byte> place = Vector256.Create<byte>(places);
            Vector256<T> mask = Vector256.Create<T>(masks), first = Vector256.Create<T>(mins), range = Vector256.Create<T>(ranges);
            for (int block = 0; block < matches.Length; block++)
            {
                ulong found = 0;
                for (int i = 0; i < DirectBlock.Size; i += Vector256<T>.Count, at += 2 * step)
                {
                    Vector256<byte> raw = Vector256.Create(Vector128.LoadUnsafe(ref from, at), Vector128.LoadUnsafe(ref from, at + step));
                    Vector256<T> values = Avx2.Shuffle(raw, place).As<byte, T>() & mask;
                    found |= (ulong)Vector256.LessThanOrEqual(values - first, range).ExtractMostSignificantBits() << i;
                }

                matches[block] = found;
            }
        }
        else
        {
            Vector128<byte> place = Vector128.Create<byte>(places);
            Vector128<T> mask = Vector128.Create<T>(masks), first = Vector128.Create<T>(mins), range = Vector128.Create<T>(ranges);
            for (int block = 0; block < matches.Length; block++)
            {
                ulong found = 0;
                for (int i = 0; i < DirectBlock.Size; i += Vector128<T>.Count, at += step)
                {
                    Vector128<T> values = Vector128.ShuffleNative(Vector128.LoadUnsafe(ref from, at), place).As<byte, T>() & mask;
                    found |= (ulong)Vector128.LessThanOrEqual(values - first, range).ExtractMostSignificantBits() << i;
                }

                matches[block] = found;
            }
        }
    }

    private static void MatchOneByOne(ref byte from, int bitsPerValue, long min, long max, Span<ulong> matches)
    {
        long[] values = new long[DirectBlock.Size];
        for (int block = 0; block < matches.Length; block++)
        {
            int length = DirectBlock.Size / 8 * bitsPerValue;
            DirectBlock.Decode(MemoryMarshal.CreateReadOnlySpan(ref Unsafe.Add(ref from, block * length), length + DirectBlock.Padding), bitsPerValue, values);
            ulong found = 0;
            for (int i = 0; i < values.Length; i++)
            {
                if (values[i] >= min && values[i] <= max)
                {
                    found |= 1UL << i;
                }
            }

            matches[block] = found;
        }
    }
}
