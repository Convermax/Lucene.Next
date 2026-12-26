using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using Lucene.Internal.Vectorization;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Codecs.Lucene104;

/// <summary>
/// Where the postings come from, for whoever reads many small numbers of them in a row. Java has only its input there: HotSpot makes an instruction or
/// two of each read, .NET a call and a protection of the mapped memory. So the methods that read are compiled twice, for an input and for memory that
/// is protected once for all of them.
/// </summary>
internal interface IPostingsBytes
{
    long Position { get; set; }

    byte ReadByte();

    short ReadShort();

    int ReadVInt();

    long ReadVLong();

    void ReadBytes(byte[] bytes, int count);

    void ReadInts(int[] ints, int count);

    void ReadLongs(long[] longs, int count);

    void ReadGroupVInts(int[] ints, int count);

    /// <inheritdoc cref="PostingDecodingUtil.SplitInts"/>
    void SplitInts(int count, int[] b, int bShift, int dec, int bMask, int[] c, int cIndex, int cMask);
}

internal readonly struct StreamedPostings(PostingDecodingUtil util) : IPostingsBytes
{
    private readonly IndexInput @in = util.In;

    public long Position
    {
        get => @in.FilePointer;
        set => @in.Seek(value);
    }

    public byte ReadByte() => @in.ReadByte();

    public short ReadShort() => @in.ReadShort();

    public int ReadVInt() => @in.ReadVInt();

    public long ReadVLong() => @in.ReadVLong();

    public void ReadBytes(byte[] bytes, int count) => @in.ReadBytes(bytes, 0, count);

    public void ReadInts(int[] ints, int count) => @in.ReadInts(ints, 0, count);

    public void ReadLongs(long[] longs, int count) => @in.ReadLongs(longs, 0, count);

    public void ReadGroupVInts(int[] ints, int count) => GroupVIntUtil.ReadGroupVInts(@in, ints, count);

    public void SplitInts(int count, int[] b, int bShift, int dec, int bMask, int[] c, int cIndex, int cMask)
    {
        util.SplitInts(count, b, bShift, dec, bMask, c, cIndex, cMask);
    }
}

/// <summary>
/// The memory of a mapped file. Whoever makes one has opened it, and closes it when all is read.
/// </summary>
internal ref struct MappedPostings : IPostingsBytes
{
    private readonly ref readonly byte start;
    private readonly long length;

    internal MappedPostings(MemorySegment.Access memory, long position)
    {
        start = ref memory.Start;
        length = memory.Size;
        Position = position;
    }

    public long Position { get; set; }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ref readonly byte Take(int count)
    {
        long at = Position;
        if (at < 0 || at > length - count)
        {
            ThrowEndOfFile(at);
        }

        Position = at + count;
        return ref Unsafe.AddByteOffset(ref Unsafe.AsRef(in start), (nint)at);
    }

    [DoesNotReturn]
    private readonly void ThrowEndOfFile(long at)
    {
        throw new EndOfStreamException("read past EOF (pos=" + at + ", length=" + length + ")");
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public byte ReadByte() => Take(1);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public short ReadShort() => LittleEndian(Unsafe.ReadUnaligned<short>(in Take(sizeof(short))));

    private static short LittleEndian(short value) => BitConverter.IsLittleEndian ? value : System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int ReadVInt() => (int)ReadVLong();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public long ReadVLong()
    {
        byte first = ReadByte();
        return first < 0x80 ? first : ReadVLong(first);
    }

    private long ReadVLong(long value)
    {
        value &= 0x7F;
        for (int shift = 7; shift < 64; shift += 7)
        {
            byte b = ReadByte();
            value |= (b & 0x7FL) << shift;
            if (b < 0x80)
            {
                break;
            }
        }

        return value;
    }

    public void ReadBytes(byte[] bytes, int count) => ReadInto(bytes.AsSpan(0, count));

    public void ReadInts(int[] ints, int count) => ReadInto(ints.AsSpan(0, count));

    public void ReadLongs(long[] longs, int count) => ReadInto(longs.AsSpan(0, count));

    private void ReadInto<T>(Span<T> values)
        where T : unmanaged
    {
        Span<byte> bytes = MemoryMarshal.AsBytes(values);
        MemoryMarshal.CreateReadOnlySpan(in Take(bytes.Length), bytes.Length).CopyTo(bytes);
    }

    public void ReadGroupVInts(int[] ints, int count)
    {
        long at = Position, longest = (count + 3L) / 4 * GroupVIntUtil.MaxLengthPerGroup + sizeof(int);
        if (at >= 0 && at <= length - longest)
        {
            Position = at + GroupVIntUtil.Decode(MemoryMarshal.CreateReadOnlySpan(in Take((int)longest), (int)longest), ints, count);
            return;
        }

        // Close to the end of the file, byte by byte
        int i = 0;
        for (; i <= count - 4; i += 4)
        {
            int lengths = ReadByte();
            for (int k = 0; k < 4; k++, lengths <<= 2)
            {
                int value = 0;
                for (int b = 0; b <= (lengths >> 6 & 3); b++)
                {
                    value |= ReadByte() << (8 * b);
                }

                ints[i + k] = value;
            }
        }

        for (; i < count; i++)
        {
            ints[i] = ReadVInt();
        }
    }

    public void SplitInts(int count, int[] b, int bShift, int dec, int bMask, int[] c, int cIndex, int cMask)
    {
        if (!Vector256.IsHardwareAccelerated || !BitConverter.IsLittleEndian)
        {
            ReadInts(c.AsSpan(cIndex, count));
            SplitOneByOne(count, b, bShift, dec, bMask, c.AsSpan(cIndex, count), cMask);
            return;
        }

        // The counts are multiples of eight: 256 numbers of any width end with a whole group of integers
        ref byte from = ref Unsafe.AsRef(in Take(count * sizeof(int)));
        Vector256<int> bMasks = Vector256.Create(bMask), cMasks = Vector256.Create(cMask);
        for (int i = 0; i < count; i += Vector256<int>.Count)
        {
            Vector256<int> ints = Vector256.LoadUnsafe(ref from, (nuint)(i * sizeof(int))).AsInt32();
            int to = i;
            for (int shift = bShift; shift > 0; shift -= dec, to += count)
            {
                (ints >>> shift & bMasks).CopyTo(b, to);
            }

            (ints & cMasks).CopyTo(c, cIndex + i);
        }
    }

    private void ReadInts(Span<int> ints)
    {
        ReadInto(ints);
        if (!BitConverter.IsLittleEndian)
        {
            System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(ints, ints);
        }
    }

    private static void SplitOneByOne(int count, int[] b, int bShift, int dec, int bMask, Span<int> c, int cMask)
    {
        for (int i = 0; i < count; i++)
        {
            for (int shift = bShift, to = i; shift > 0; shift -= dec, to += count)
            {
                b[to] = c[i] >>> shift & bMask;
            }

            c[i] &= cMask;
        }
    }
}
