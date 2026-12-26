using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using Lucene.Store;

namespace Lucene.Util.Packed;

/// <summary>
/// 64 numbers at once out of what <see cref="DirectWriter"/> has written. Java has no such class: HotSpot makes a few instructions of the
/// whole way from a value to its bytes in the file, .NET two virtual calls and a protected read for each.
/// </summary>
internal static class DirectBlock
{
    internal const int Shift = 6;
    internal const int Size = 1 << Shift;
    /// <summary>
    /// How much longer than the block the buffer has to be: a vector is loaded from where its first value begins.
    /// </summary>
    internal const int Padding = 16;

    internal static void Decode(ReadOnlySpan<byte> bytes, int bitsPerValue, long[] values)
    {
        ulong mask = ulong.MaxValue >>> (64 - bitsPerValue);
        ref byte from = ref MemoryMarshal.GetReference(bytes);
        ref ulong to = ref Unsafe.As<long, ulong>(ref MemoryMarshal.GetArrayDataReference(values));
        if (Avx2.IsSupported && bitsPerValue >= 4)
        {
            // Each half of a vector holds two values. The second begins some bytes after the first, and in the middle of one if the width is
            // no whole number of bytes.
            byte second = (byte)(bitsPerValue >> 3);
            Vector128<byte> pair = Vector128.Create(0x0706050403020100UL, 0x0706050403020100UL + 0x0101010101010101UL * second).AsByte();
            Vector256<byte> order = Vector256.Create(pair, pair);
            ulong shift = (ulong)(bitsPerValue & 7);
            Vector256<ulong> shifts = Vector256.Create(0UL, shift, 0UL, shift);
            Vector256<ulong> masks = Vector256.Create(mask);
            nuint bytesOfPair = (nuint)bitsPerValue >> 2;
            nuint at = 0;
            for (nuint i = 0; i < Size; i += 4, at += 2 * bytesOfPair)
            {
                Vector256<byte> raw = Vector256.Create(Vector128.LoadUnsafe(ref from, at), Vector128.LoadUnsafe(ref from, at + bytesOfPair));
                (Avx2.ShiftRightLogicalVariable(Avx2.Shuffle(raw, order).AsUInt64(), shifts) & masks).StoreUnsafe(ref to, i);
            }
        }
        else if (Avx2.IsSupported)
        {
            // one or two bits: the same eight bytes in every part of the vector, each shifted by another number of bits
            ulong width = (ulong)bitsPerValue;
            Vector256<ulong> first = Vector256.Create(0UL, width, 2 * width, 3 * width);
            Vector256<ulong> step = Vector256.Create(4 * width);
            Vector256<ulong> masks = Vector256.Create(mask);
            nuint valuesPerWord = (nuint)(64 / bitsPerValue);
            for (nuint word = 0, i = 0; i < Size; word += 8)
            {
                Vector256<ulong> bits = Vector256.Create(Unsafe.ReadUnaligned<ulong>(ref Unsafe.Add(ref from, word)));
                Vector256<ulong> shifts = first;
                for (nuint end = i + valuesPerWord; i < end; i += 4, shifts += step)
                    (Avx2.ShiftRightLogicalVariable(bits, shifts) & masks).StoreUnsafe(ref to, i);
            }
        }
        else
        {
            for (int i = 0, bit = 0; i < Size; i++, bit += bitsPerValue)
            {
                ulong raw = Unsafe.ReadUnaligned<ulong>(ref Unsafe.Add(ref from, bit >> 3));
                Unsafe.Add(ref to, i) = (raw >>> (bit & 7)) & mask;
            }
        }
    }

    /// <summary>
    /// Values that are often read one after the other, or with small gaps. As soon as several were, it fetches the whole block, and those that
    /// follow as well, until a gap is large. A block costs as much as four single values from a mapped file, and as ten from a buffer.
    /// </summary>
    internal sealed class Reader : LongValues
    {
        private const int Near = 16;
        private const int Several = 4;
        private const int BlocksAtOnce = 64;

        private readonly IRandomAccessInput slice;
        private readonly MemorySegmentIndexInput.SingleSegmentImpl? mapped;
        private readonly int bitsPerValue;
        private readonly long offset;
        private readonly ulong mask;
        private long[] block = [];
        private long first;
        private long next = -Near; // behind the last single value, or behind the block
        private int run;
        private long[]? values;
        private byte[]? bytes;
        private byte[]? rangeBytes;

        internal Reader(IRandomAccessInput slice, int bitsPerValue, long offset)
        {
            this.slice = slice;
            mapped = slice as MemorySegmentIndexInput.SingleSegmentImpl;
            this.bitsPerValue = bitsPerValue;
            this.offset = offset;
            mask = ulong.MaxValue >>> (64 - bitsPerValue);
        }

        public override long Get(long index)
        {
            long[] block = this.block;
            ulong at = (ulong)(index - first);
            if (at < (ulong)block.Length)
                return Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(block), (nint)at);
            bool near = (ulong)(index - next) < Near;
            if (near && (block.Length > 0 || ++run >= Several) && Fill(index))
                return values![index - first];
            if (!near)
                run = 0;
            this.block = [];
            next = index + 1;
            return Single(index);
        }

        /// <summary>
        /// The value, if its block is decoded already. If not, <see cref="Get"/> finds it, and decides whether to decode a block.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal bool TryGet(long index, out long value)
        {
            long[] block = this.block;
            ulong at = (ulong)(index - first);
            bool found = at < (ulong)block.Length;
            value = found ? Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(block), (nint)at) : 0;
            return found;
        }

        /// <summary>
        /// Many values, of which each lies alone. For integers they have to have at most 32 bits.
        /// </summary>
        internal void Get<T>(ReadOnlySpan<int> indexes, Span<T> values) where T : unmanaged, IBinaryInteger<T>
        {
            values = values.Slice(0, indexes.Length);
            int i = 0;
            if (mapped?.curSegment is { } segment)
            {
                using MemorySegment.Access memory = segment.Open();
                ref byte start = ref Unsafe.AsRef(in memory.Start);
                // each is read as a part of eight bytes
                ulong end = (ulong)Math.Max(0, memory.Size - sizeof(ulong) - offset);
                long width = bitsPerValue;
                for (; i < values.Length; i++)
                {
                    long bit = indexes[i] * width;
                    ulong at = (ulong)(bit >> 3);
                    if (at >= end)
                        break;
                    values[i] = T.CreateTruncating(Unsafe.ReadUnaligned<ulong>(ref Unsafe.AddByteOffset(ref start, (nint)(offset + (long)at))) >>> (int)(bit & 7) & mask);
                }
            }

            for (; i < values.Length; i++)
                values[i] = T.CreateTruncating(Get(indexes[i]));
        }

        /// <summary>
        /// As the readers of <see cref="DirectReader"/> do it, but without another call for each value.
        /// </summary>
        private long Single(long index)
        {
            long bit = index * bitsPerValue;
            long position = offset + (bit >>> 3);
            ulong raw = bitsPerValue switch
            {
                <= 8 => slice.ReadByte(position),
                <= 16 => (ushort)slice.ReadShort(position),
                <= 32 => (uint)slice.ReadInt(position),
                _ => (ulong)slice.ReadLong(position),
            };
            return (long)((raw >>> (int)(bit & 7)) & mask);
        }

        /// <summary>
        /// The block that holds this value, empty if the file ends within it. Good until another value is read.
        /// </summary>
        internal ReadOnlySpan<long> Block(long index)
        {
            return (ulong)(index - first) < (ulong)block.Length || Fill(index) ? block : default;
        }

        private bool Fill(long index)
        {
            long start = index & -Size;
            long position = offset + (start >>> 3) * bitsPerValue;
            int length = Size / 8 * bitsPerValue;
            if (position + length > slice.Length)
                return false;
            values ??= new long[Size];
            block = []; // nothing, if the read fails
            if (mapped == null || !DecodeMapped(position, length))
            {
                bytes ??= new byte[length + Padding];
                slice.ReadBytes(position, bytes, 0, length);
                Decode(bytes, bitsPerValue, values);
            }

            first = start;
            next = start + Size;
            block = values;
            return true;
        }

        /// <summary>
        /// Sets the bits of the documents from <c>fromDoc</c> to before <c>toDoc</c> whose value is <c>min</c>, <c>max</c> or between them.
        /// </summary>
        internal void RangeIntoBitSet(int fromDoc, int toDoc, long min, long max, FixedBitSet bitSet, int bitOffset)
        {
            if (bitsPerValue < 64)
            {
                min = Math.Max(min, 0);
                max = Math.Min(max, (long)mask);
            }

            if (min > max || fromDoc >= toDoc)
                return;
            Span<ulong> matches = stackalloc ulong[BlocksAtOnce];
            for (int first = fromDoc & -Size; first < toDoc; first += matches.Length * Size)
            {
                matches = matches.Slice(0, Math.Min(matches.Length, (toDoc - first + Size - 1) >>> Shift));
                MatchBlocks(first, toDoc, min, max, matches);
                if (first < fromDoc)
                    matches[0] &= ulong.MaxValue << fromDoc;
                if (toDoc - first < matches.Length * Size)
                    matches[^1] &= ulong.MaxValue >>> -toDoc;
                bitSet.OrWords(first - bitOffset, matches);
            }
        }

        private void MatchBlocks(int first, int toDoc, long min, long max, Span<ulong> matches)
        {
            int blockLength = Size / 8 * bitsPerValue;
            long position = offset + (first >>> Shift) * (long)blockLength;
            int length = matches.Length * blockLength;
            if (mapped?.curSegment is { } segment && position + length + DirectRange.Padding <= segment.ByteSize)
            {
                using MemorySegment.Access memory = segment.Open();
                DirectRange.Match(memory.Get<byte>(position, length + DirectRange.Padding), bitsPerValue, min, max, matches);
                return;
            }

            if (rangeBytes == null || rangeBytes.Length < length + DirectRange.Padding)
                rangeBytes = GC.AllocateUninitializedArray<byte>(length + DirectRange.Padding);
            // the file may end within the last block. What is behind the last document is masked by the caller
            slice.ReadBytes(position, rangeBytes, 0, (int)Math.Min(length, ((long)(toDoc - first) * bitsPerValue + 7) >>> 3));
            DirectRange.Match(rangeBytes, bitsPerValue, min, max, matches);
        }

        /// <summary>
        /// Without the buffer: the processor waits before it loads across two pieces of what was just copied. A method of its own, because those who
        /// read from a buffer would pay for the protected memory too.
        /// </summary>
        /// <returns>false where the file ends too soon after the block</returns>
        private bool DecodeMapped(long position, int length)
        {
            if (mapped!.curSegment is not { } segment || position + length + Padding > segment.ByteSize)
                return false;
            using MemorySegment.Access memory = segment.Open();
            Decode(memory.Get<byte>(position, length + Padding), bitsPerValue, values!);
            return true;
        }
    }
}
