using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Lucene.Support;

/// <summary>
/// A piece of a mapped file. A read outside of it throws <see cref="IndexOutOfRangeException"/>, one after its arena was
/// closed <see cref="ObjectDisposedException"/>; see <see cref="MappedReads"/>.
/// </summary>
public sealed unsafe class MemorySegment
{
    private readonly byte* address;
    private readonly long size;
    private readonly Arena arena;
    private readonly bool[] loadedState;
    private MappedReads.Reader? lastReader;

    internal MemorySegment(byte* address, long size, Arena arena) : this(address, size, arena, new bool[1])
    {
    }

    private MemorySegment(byte* address, long size, Arena arena, bool[] loadedState)
    {
        this.address = address;
        this.size = size;
        this.arena = arena;
        this.loadedState = loadedState;
    }

    public class Scope
    {
    }

    public class SegmentScope : Scope
    {
        private readonly Arena arena;

        public SegmentScope(Arena arena)
        {
            this.arena = arena;
        }

        public bool IsAlive => !arena.IsDisposed;
    }

    public long Address => (long)address;

    public MemorySegment AsSlice(long offset, long length)
    {
        if (offset < 0 || length < 0 || offset > size - length)
            throw new IndexOutOfRangeException();
        return new MemorySegment(address + offset, length, arena, loadedState);
    }

    public long ByteSize => size;

    public byte Get(ValueLayout.OfByte layout, long i)
    {
        return Read<byte>(i);
    }

    public short Get(ValueLayout.OfShort layout, long i)
    {
        return Read<short>(i);
    }

    public int Get(ValueLayout.OfInt layout, long i)
    {
        return Read<int>(i);
    }

    public long Get(ValueLayout.OfLong layout, long i)
    {
        return Read<long>(i);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private T Read<T>(long i) where T : unmanaged
    {
        if (i < 0 || size - i < sizeof(T))
            ThrowOutOfRange();
        MappedReads.Reader reader = MappedReads.Enter(arena, ref lastReader);
        T value = Unsafe.ReadUnaligned<T>(address + i);
        MappedReads.Leave(reader);
        return value;
    }

    public static void Copy(MemorySegment source, ValueLayout.OfByte layout, long position, byte[] target, int offset, int count)
    {
        source.CopyTo(position, target, offset, count);
    }

    public static void Copy(MemorySegment source, ValueLayout.OfShort layout, long position, short[] target, int offset, int count)
    {
        source.CopyTo(position, target, offset, count);
    }

    public static void Copy(MemorySegment source, ValueLayout.OfInt layout, long position, int[] target, int offset, int count)
    {
        source.CopyTo(position, target, offset, count);
    }

    public static void Copy(MemorySegment source, ValueLayout.OfFloat layout, long position, float[] target, int offset, int count)
    {
        source.CopyTo(position, target, offset, count);
    }

    public static void Copy(MemorySegment source, ValueLayout.OfLong layout, long position, long[] target, int offset, int count)
    {
        source.CopyTo(position, target, offset, count);
    }

    private void CopyTo<T>(long position, T[] target, int offset, int count) where T : unmanaged
    {
        if (target is null)
            throw new NullReferenceException();
        if (position < 0 || size - position < (long)count * sizeof(T) || (offset | count) < 0 || offset > target.Length - count)
            ThrowOutOfRange();
        MappedReads.Reader reader = MappedReads.Enter(arena, ref lastReader);
        new ReadOnlySpan<T>(address + position, count).CopyTo(target.AsSpan(offset, count));
        MappedReads.Leave(reader);
    }

    /// <summary>
    /// Decodes many small values under one protection: <paramref name="decoder"/> gets the memory from the position to the
    /// end, must not keep it, and says how much of it it has used.
    /// </summary>
    public int Decode(long position, Decoder decoder, int[] target, int count)
    {
        if (position < 0 || position > size)
            ThrowOutOfRange();
        MappedReads.Reader reader = MappedReads.Enter(arena, ref lastReader);
        try
        {
            return decoder(new ReadOnlySpan<byte>(address + position, (int)Math.Min(size - position, int.MaxValue)), target, count);
        }
        finally
        {
            MappedReads.Leave(reader);
        }
    }

    public delegate int Decoder(ReadOnlySpan<byte> memory, int[] target, int count);

    /// <summary>
    /// The memory itself, for code that computes with much of it. Its arena is not closed until it is given back. That has to happen soon, and before
    /// this thread reads anything else that is mapped: a thread can only say of one arena that it reads it.
    /// </summary>
    public Access Open()
    {
        return new Access(this);
    }

    public readonly ref struct Access
    {
        private readonly byte* address;
        private readonly long size;
        private readonly MappedReads.Reader reader;

        internal Access(MemorySegment segment)
        {
            address = segment.address;
            size = segment.size;
            reader = MappedReads.Enter(segment.arena, ref segment.lastReader);
        }

        /// <summary>
        /// The first byte, for whoever checks each read against the size.
        /// </summary>
        public ref readonly byte Start => ref *address;

        public long Size => size;

        /// <summary>
        /// Must not be kept longer than this access.
        /// </summary>
        public ReadOnlySpan<T> Get<T>(long offset, int count) where T : unmanaged
        {
            if ((offset | (long)count) < 0 || offset > size - (long)count * sizeof(T))
                ThrowOutOfRange();
            return new ReadOnlySpan<T>(address + offset, count);
        }

        public void Dispose()
        {
            MappedReads.Leave(reader);
        }
    }

    public bool IsAccessibleBy(Thread currentThread)
    {
        return arena.IsAccessibleBy(currentThread);
    }

    public bool IsLoaded
    {
        get
        {
            if (size == 0)
                return true;
            return OperatingSystem.IsWindows() ? Volatile.Read(ref loadedState[0]) : IsResident();
        }
    }

    [DllImport("libc")]
    private static extern int mincore(nint address, nint length, byte* pages);

    // Whether the system has every page of the segment in memory.
    private bool IsResident()
    {
        const int pagesAtOnce = 1024;
        long pageSize = Environment.SystemPageSize;
        long start = (long)address & -pageSize;
        long end = (long)address + size;
        byte* pages = stackalloc byte[pagesAtOnce];
        for (; start < end; start += pagesAtOnce * pageSize)
        {
            long length = Math.Min(end - start, pagesAtOnce * pageSize);
            if (mincore((nint)start, (nint)length, pages) != 0)
                return false;
            for (int i = 0; i < (length + pageSize - 1) / pageSize; i++)
            {
                if ((pages[i] & 1) == 0)
                    return false;
            }
        }

        return true;
    }

    public void Load()
    {
        for (long pos = 0; pos < size; pos += 4096)
            _ = Read<byte>(pos);
        if (size > 0)
            _ = Read<byte>(size - 1);
        Volatile.Write(ref loadedState[0], true);
    }

    public SegmentScope GetScope()
    {
        return arena.Scope;
    }

    [DoesNotReturn]
    private static void ThrowOutOfRange()
    {
        throw new IndexOutOfRangeException();
    }
}
