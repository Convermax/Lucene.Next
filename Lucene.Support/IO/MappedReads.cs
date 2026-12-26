using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Lucene.Support;

/// <summary>
/// Which arena every thread is reading at this moment. In Java a read of an arena that was closed throws. Here it would
/// end the process, so an arena that closes waits for the reads under way before its files are unmapped.
/// <para/>
/// A reader first says what it reads and then looks whether that is closed. An arena is first closed and then looks who
/// reads it. The reader does this without a locked instruction, because it does it for every value;
/// <see cref="Interlocked.MemoryBarrierProcessWide"/> on the other side makes up for that.
/// </summary>
internal static unsafe class MappedReads
{
    // So large that two threads never write to the same cache line.
    /// <summary>
    /// Where a thread says what it reads. Each belongs to a page of a stack, and so to the one thread that runs on it: that
    /// is how a segment knows without asking for the current thread, which takes longer on Linux than the read itself,
    /// whether the reader it was last read with is the right one. A new thread that gets the stack of one that has ended
    /// gets its readers too.
    /// </summary>
    [StructLayout(LayoutKind.Explicit, Size = 256)]
    internal sealed class Reader
    {
        [FieldOffset(0)]
        internal readonly nuint Page;
        [FieldOffset(8)]
        internal readonly int Thread;
        // The readers of this thread for the pages before and behind: one search reads from methods on both sides of a border
        [FieldOffset(16)]
        internal Reader? Before;
        [FieldOffset(24)]
        internal Reader? Behind;
        [FieldOffset(128)]
        internal long Arena;

        internal Reader(nuint page)
        {
            Page = page;
            Thread = Environment.CurrentManagedThreadId;
        }
    }

    [ThreadStatic]
    private static List<Reader>? own;

    // Those of threads that have ended are collected.
    private static class Readers
    {
        internal static readonly List<WeakReference<Reader>> All = new();
    }

    /// <param name="last">Where the segment keeps the reader it was last read with.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    internal static Reader Enter(Arena arena, ref Reader? last)
    {
        byte here;
        nuint page = (nuint)(&here) >> 12;
        Reader? reader = last;
        if (reader is null || reader.Page != page)
            reader = Find(page, ref last);
        Volatile.Write(ref reader.Arena, arena.Id);
        if (arena.IsDisposed)
            Refuse(reader);
        return reader;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Leave(Reader reader)
    {
        Volatile.Write(ref reader.Arena, 0);
    }

    /// <summary>
    /// Returns when nobody reads the arena, which must have been closed before: no read of it can start any more.
    /// </summary>
    internal static void Await(Arena arena)
    {
        Interlocked.MemoryBarrierProcessWide();
        List<Reader> readers = new();
        lock (Readers.All)
        {
            foreach (WeakReference<Reader> reference in Readers.All)
            {
                if (reference.TryGetTarget(out Reader? reader))
                    readers.Add(reader);
            }
        }

        foreach (Reader reader in readers)
        {
            // Not SpinWait, which sleeps, and so ends early when the thread is interrupted.
            while (Volatile.Read(ref reader.Arena) == arena.Id)
                Thread.Yield();
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Reader Find(nuint page, ref Reader? last)
    {
        Reader? reader = last is null ? null : last.Page == page + 1 ? last.Before : last.Page == page - 1 ? last.Behind : null;
        if (reader is not null)
            return reader;
        List<Reader> own = MappedReads.own ??= new();
        foreach (Reader known in own)
        {
            if (known.Page == page)
                reader = known;
        }

        if (reader is null)
        {
            reader = new Reader(page);
            foreach (Reader known in own)
            {
                if (known.Page == page - 1)
                    (known.Behind, reader.Before) = (reader, known);
                else if (known.Page == page + 1)
                    (known.Before, reader.Behind) = (reader, known);
            }

            own.Add(reader);
            lock (Readers.All)
            {
                Readers.All.RemoveAll(reference => !reference.TryGetTarget(out _));
                Readers.All.Add(new WeakReference<Reader>(reader));
            }
        }

        // Where several threads read one segment, it stays with the first: they would take it from each other all the time.
        if (last is null || last.Thread == reader.Thread)
            last = reader;
        return reader;
    }

    [DoesNotReturn]
    private static void Refuse(Reader reader)
    {
        Leave(reader);
        throw new ObjectDisposedException(null, "Already closed");
    }
}
