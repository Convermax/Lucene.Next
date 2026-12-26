using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;
using Lucene.Codecs.Lucene90;
using Lucene.Store;

namespace Lucene.Index;

/// <summary>
/// The norms of some documents that follow each other, one byte each, in memory. Java has no such class: HotSpot makes a few instructions of the
/// whole way from a document to its norm in the file, .NET two virtual calls and a protected read for each.
/// </summary>
internal abstract class NormsAhead
{
    private protected byte[] norms = [];
    private protected int start;
    private protected int length;

    /// <summary>
    /// The norm of a document, or 1 if it has none. The documents have to come in order, as for <see cref="DocValuesIterator.AdvanceExact"/>.
    /// </summary>
    internal byte Get(int doc)
    {
        return TryGet(doc, out byte norm) ? norm : Fetch(doc);
    }

    /// <summary>
    /// The same, if it is in memory.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool TryGet(int doc, out byte norm)
    {
        uint i = (uint)(doc - start);
        if (i < (uint)length)
        {
            norm = Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(norms), i);
            return true;
        }

        norm = 0;
        return false;
    }

    private protected abstract byte Fetch(int doc);

    /// <summary>
    /// Norms that lie in the file one after the other. One that lies alone is read alone. Where the next is near, it reads some that follow too, and
    /// more at once as long as they are used up.
    /// </summary>
    internal sealed class Dense(IRandomAccessInput slice, int count) : NormsAhead
    {
        private const int Near = 64;
        private const int Few = 128;
        private const int Many = 512;
        private const int Padding = 8;

        private int last = -Near; // the last one that was asked for, or the last one in memory

        private protected override byte Fetch(int doc)
        {
            if (doc - last >= Near)
            {
                last = doc;
                length = 0;
                return slice.ReadByte(doc);
            }

            Read(doc, length > 0 ? Many : Few);
            return norms[0];
        }

        private void Read(int first, int size)
        {
            length = 0; // nothing, if the read fails
            if (norms.Length < size + Padding)
            {
                norms = new byte[Math.Max(size, Few) + Padding];
            }

            size = Math.Min(size, count - first);
            slice.ReadBytes(first, norms, 0, size);
            start = first;
            length = size;
            last = first + size - 1;
        }

        /// <summary>
        /// The norms of many documents: with all that is between them if they lie close together, else each alone. That is decided for 64 at once,
        /// because what the processor cannot foresee costs more than some bytes too many.
        /// </summary>
        internal void Get(int size, int[] docs, long[] values)
        {
            const int together = 64;
            for (int from = 0; from < size; from += together)
            {
                int to = Math.Min(from + together, size), first = docs[from], span = docs[to - 1] - first + 1;
                if (span <= 32 * (to - from))
                {
                    Read(first, span);
                    byte[] norms = this.norms;
                    for (int i = from; i < to; i++)
                    {
                        values[i] = norms[docs[i] - first];
                    }
                }
                else
                {
                    for (int i = from; i < to; i++)
                    {
                        values[i] = slice.ReadByte(docs[i]);
                    }
                }
            }
        }

        /// <summary>
        /// For each document what <c>table</c> has for its norm.
        /// </summary>
        internal void Look(ReadOnlySpan<int> docs, float[] table, Span<float> factors)
        {
            ref float first = ref table.AsSpan(0, 1 << 8)[0]; // so that no byte leads out of it
            if (slice is MemorySegmentIndexInput.SingleSegmentImpl { curSegment: { } segment })
            {
                using MemorySegment.Access memory = segment.Open();
                ref byte norms = ref Unsafe.AsRef(in memory.Start);
                uint known = (uint)Math.Min(memory.Size, count);
                factors = factors.Slice(0, docs.Length);
                for (int i = 0; i < factors.Length; i++)
                {
                    uint doc = (uint)docs[i];
                    if (doc >= known)
                    {
                        throw new IndexOutOfRangeException();
                    }

                    factors[i] = Unsafe.Add(ref first, (nuint)Unsafe.Add(ref norms, doc));
                }

                return;
            }

            const int together = 64;
            for (; docs.Length > 0; docs = docs.Slice(Math.Min(together, docs.Length)), factors = factors.Slice(Math.Min(together, factors.Length)))
            {
                int size = Math.Min(together, docs.Length), from = docs[0], span = docs[size - 1] - from + 1;
                bool close = span <= 32 * size;
                if (close)
                {
                    Read(from, span);
                }

                for (int i = 0; i < size; i++)
                {
                    factors[i] = Unsafe.Add(ref first, (nuint)(close ? norms[docs[i] - from] : slice.ReadByte(docs[i])));
                }
            }
        }

        /// <summary>
        /// Some that follow each other, at most <see cref="Few"/>. The <see cref="Padding"/> bytes behind them can be read too, but mean nothing.
        /// </summary>
        internal ref byte Get(int first, int size)
        {
            if (first < start || first + size > start + length)
            {
                Read(first, length > 0 && first - last < Near ? Many : Few);
            }

            return ref norms[first - start];
        }

        /// <summary>
        /// One alone.
        /// </summary>
        internal byte GetAlone(int i)
        {
            return slice.ReadByte(i);
        }
    }

    /// <summary>
    /// Norms of a field that only some documents have. Where the matches are near to each other, it holds the norms from the current one on as far as
    /// none is missing. Where they are close together, it holds those of all 64 documents that share a word of the bit set: to spread them to their
    /// places costs as much as three alone.
    /// </summary>
    internal sealed class Sparse : NormsAhead
    {
        private const int Size = 64;
        private const int Close = 4;
        private const ulong Ones = 0x0101010101010101;

        private readonly IndexedDISI disi;
        private readonly Dense values;
        private int last = -Size; // the last document that was asked for, or the last one in memory
        private int near; // how often in a row the next one was near

        internal Sparse(IndexedDISI disi, Dense values)
        {
            this.disi = disi;
            this.values = values;
        }

        private protected override byte Fetch(int doc)
        {
            int distance = doc - last;
            near = distance < Size ? near + 1 : 0;
            last = doc;
            length = 0;
            if (!disi.AdvanceExact(doc))
            {
                return 1;
            }

            if (near < 2)
            {
                return values.GetAlone(disi.Index);
            }

            int size = Math.Min(disi.DocIDRunEnd - doc, Size);
            if (size > 1)
            {
                MemoryMarshal.CreateReadOnlySpan(ref values.Get(disi.Index, size), size).CopyTo(Room());
                start = doc;
                length = size;
                last = doc + size - 1;
            }
            else if (distance < Close && disi.method == IndexedDISI.Method.Dense)
            {
                ulong word = (ulong)disi.word;
                int found = BitOperations.PopCount(word);
                Spread(ref values.Get(disi.numberOfOnes - found, found), word);
                start = doc & -Size;
                length = Size;
                last = start + Size - 1;
            }

            return values.Get(disi.Index);
        }

        private byte[] Room()
        {
            return norms.Length > 0 ? norms : norms = new byte[Size];
        }

        private void Spread(ref byte from, ulong word)
        {
            Span<byte> room = Room();
            ref byte to = ref MemoryMarshal.GetReference(room);
            if (Bmi2.X64.IsSupported)
            {
                for (int i = 0; i < Size; i += 8, word >>>= 8)
                {
                    ulong places = Bmi2.X64.ParallelBitDeposit(word, Ones) * 255;
                    ulong eight = Bmi2.X64.ParallelBitDeposit(Unsafe.ReadUnaligned<ulong>(ref from), places) | Ones & ~places;
                    Unsafe.WriteUnaligned(ref Unsafe.Add(ref to, i), eight);
                    from = ref Unsafe.Add(ref from, BitOperations.PopCount((byte)word));
                }
            }
            else
            {
                room.Fill(1);
                for (; word != 0; word &= word - 1, from = ref Unsafe.Add(ref from, 1))
                {
                    Unsafe.Add(ref to, BitOperations.TrailingZeroCount(word)) = from;
                }
            }
        }
    }
}
