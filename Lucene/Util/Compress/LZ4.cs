using System.Buffers.Binary;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using Lucene.Store;

namespace Lucene.Util.Compress;

/// <summary>
/// <para>
/// LZ4 compression and decompression routines.
/// </para>
/// <para>
/// https://github.com/lz4/lz4/tree/dev/lib http://fastcompression.blogspot.fr/p/lz4.html
/// </para>
/// <para>
/// The high-compression option is a simpler version of the one of the original algorithm, and
/// only retains a better hash table that remembers about more occurrences of a previous 4-bytes
/// sequence, and removes all the logic about handling of the case when overlapping matches are
/// found.
/// </para>
/// </summary>
public sealed class LZ4
{
    private LZ4()
    {
    }

    // maximum distance of a reference
    /// <summary>
    /// Window size: this is the maximum supported distance between two strings so that LZ4 can replace
    /// the second one by a reference to the first one.
    /// </summary>
    public static readonly int MaxDistance = 1 << 16;
    internal static readonly int MemoryUsage = 14;
    // minimum length of a match
    internal static readonly int MinMatch = 4;
    // the last 5 bytes must be encoded as literals
    internal static readonly int LastLiterals = 5;
    // log size of the dictionary for compressHC
    internal static readonly int HashLogHc = 15;
    internal static readonly int HashTableSizeHc = 1 << HashLogHc;

    /// <summary>
    /// Minimum length of an overlapping match to expand with bulk copies instead of byte by byte. See
    /// https://github.com/apache/lucene/pull/16746.
    /// </summary>
    internal static readonly int MinBulkOverlapLen = 274;

    private static int Hash(int i, int hashBits)
    {
        return (i * -1640531535) >>> (32 - hashBits);
    }

    private static int HashHC(int i)
    {
        return Hash(i, HashLogHc);
    }

    private static int ReadInt(byte[] buf, int i)
    {
        // According to LZ4's algorithm the endianness does not matter at all:
        return (int)BitUtil.VhNativeInt.Get(buf, i);
    }

    private static int CommonBytes(byte[] b, int o1, int o2, int limit)
    {
        if (Asserts.Enabled && !(o1 < o2))
            throw new InvalidOperationException("o1<o2");
        // never -1 because lengths always differ
        return Arrays.Mismatch(b, o1, limit, b, o2, limit);
    }

    /// <summary>
    /// Decompress at least <c>decompressedLen</c> bytes into <c>dest[dOff:]</c>. Please note that
    /// <c>dest</c> must be large enough to be able to hold <b>all</b> decompressed data (meaning that
    /// you need to know the total decompressed length). If the given bytes were compressed using a
    /// preset dictionary then the same dictionary must be provided in <c>dest[dOff-dictLen:dOff]</c>.
    /// </summary>
    public static int Decompress(DataInput compressed, int decompressedLen, byte[] dest, int dOff)
    {
        int destEnd = dOff + decompressedLen;
        do
        {
            // literals
            int token = compressed.ReadByte() & 0xFF;
            int literalLen = token >>> 4;
            if (literalLen != 0)
            {
                if (literalLen == 0x0F)
                {
                    byte len;
                    while ((len = compressed.ReadByte()) == (byte)0xFF)
                    {
                        literalLen += 0xFF;
                    }

                    literalLen += len & 0xFF;
                }

                compressed.ReadBytes(dest, dOff, literalLen);
                dOff += literalLen;
            }

            if (dOff >= destEnd)
            {
                break;
            }

            // matches
            int matchDec = compressed.ReadShort() & 0xFFFF;
            if (matchDec == 0)
            {
                throw new IOException("offset 0 is invalid");
            }

            if (matchDec > dOff)
            {
                // The match would reference bytes before dest[0], which this call never wrote.
                throw new IOException("match offset " + matchDec + " is invalid, only " + dOff + " bytes are available");
            }

            int matchLen = token & 0x0F;
            if (matchLen == 0x0F)
            {
                int len;
                while ((len = compressed.ReadByte()) == (byte)0xFF)
                {
                    matchLen += 0xFF;
                }

                matchLen += len & 0xFF;
            }

            matchLen += MinMatch;
            // copying a multiple of 8 bytes can make decompression from 5% to 10% faster
            int fastLen = (matchLen + 7) & unchecked((int)0xFFFFFFF8);
            if (matchDec < matchLen || dOff + fastLen > destEnd)
            {
                if (matchLen >= MinBulkOverlapLen && matchDec < matchLen)
                {
                    dOff = CopyLongOverlap(matchLen, matchDec, dest, dOff);
                    continue;
                }
                // overlap -> naive incremental copy
                for (int @ref = dOff - matchDec, end = dOff + matchLen; dOff < end; ++@ref, ++dOff)
                {
                    dest[dOff] = dest[@ref];
                }
            }
            else
            {
                // no overlap -> arraycopy
                Array.Copy(dest, dOff - matchDec, dest, dOff, fastLen);
                dOff += matchLen;
            }
        }
        while (dOff < destEnd);
        return dOff;
    }

    /// <summary>
    /// The same from memory, for a caller that knows the compressed length. HotSpot inlines the reads of single bytes from a
    /// file, .NET does not.
    /// </summary>
    internal static int Decompress(ReadOnlySpan<byte> compressed, int decompressedLen, byte[] dest, int dOff)
    {
        int destEnd = dOff + decompressedLen;
        int i = 0;
        do
        {
            // literals
            int token = compressed[i++];
            int literalLen = token >>> 4;
            if (literalLen != 0)
            {
                if (literalLen == 0x0F)
                {
                    literalLen += ReadLength(compressed, ref i);
                }

                if (literalLen <= 16 && i + 16 <= compressed.Length && dOff + 16 <= destEnd)
                {
                    Vector128.Create(compressed.Slice(i, 16)).CopyTo(dest, dOff);
                }
                else
                {
                    compressed.Slice(i, literalLen).CopyTo(dest.AsSpan(dOff));
                }

                i += literalLen;
                dOff += literalLen;
            }

            if (dOff >= destEnd)
            {
                break;
            }

            // matches
            int matchDec = BinaryPrimitives.ReadUInt16LittleEndian(compressed.Slice(i));
            i += sizeof(short);
            if (matchDec == 0)
            {
                throw new IOException("offset 0 is invalid");
            }

            if (matchDec > dOff)
            {
                // The match would reference bytes before dest[0], which this call never wrote.
                throw new IOException("match offset " + matchDec + " is invalid, only " + dOff + " bytes are available");
            }

            int matchLen = token & 0x0F;
            if (matchLen == 0x0F)
            {
                matchLen += ReadLength(compressed, ref i);
            }

            matchLen += MinMatch;
            if (matchLen <= 16 && matchDec >= 16 && dOff + 16 <= destEnd)
            {
                Vector128.Create(dest, dOff - matchDec).CopyTo(dest, dOff);
                dOff += matchLen;
            }
            else if (matchDec >= matchLen)
            {
                // no overlap
                dest.AsSpan(dOff - matchDec, matchLen).CopyTo(dest.AsSpan(dOff));
                dOff += matchLen;
            }
            else if (matchLen >= MinBulkOverlapLen)
            {
                dOff = CopyLongOverlap(matchLen, matchDec, dest, dOff);
            }
            else
            {
                // overlap -> naive incremental copy
                for (int @ref = dOff - matchDec, end = dOff + matchLen; dOff < end; ++@ref, ++dOff)
                {
                    dest[dOff] = dest[@ref];
                }
            }
        }
        while (dOff < destEnd);
        return dOff;
    }

    private static int ReadLength(ReadOnlySpan<byte> compressed, ref int i)
    {
        int len = 0;
        byte b;
        do
        {
            b = compressed[i++];
            len += b;
        }
        while (b == 0xFF);
        return len;
    }

    private static int CopyLongOverlap(int matchLen, int matchDec, byte[] dest, int dOff)
    {
        if (matchDec == 1)
        {
            Arrays.Fill(dest, dOff, dOff + matchLen, dest[dOff - 1]);
        }
        else
        {
            Array.Copy(dest, dOff - matchDec, dest, dOff, matchDec);
            int copied = matchDec;
            while (copied < matchLen)
            {
                int next = Math.Min(copied, matchLen - copied);
                Array.Copy(dest, dOff, dest, dOff + copied, next);
                copied += next;
            }
        }

        return dOff + matchLen;
    }

    private static void EncodeLen(int l, DataOutput @out)
    {
        while (l >= 0xFF)
        {
            @out.WriteByte((byte)0xFF);
            l -= 0xFF;
        }

        @out.WriteByte((byte)l);
    }

    private static void EncodeLiterals(byte[] bytes, int token, int anchor, int literalLen, DataOutput @out)
    {
        @out.WriteByte((byte)token);
        // encode literal length
        if (literalLen >= 0x0F)
        {
            EncodeLen(literalLen - 0x0F, @out);
        }

        // encode literals
        @out.WriteBytes(bytes, anchor, literalLen);
    }

    private static void EncodeLastLiterals(byte[] bytes, int anchor, int literalLen, DataOutput @out)
    {
        int token = Math.Min(literalLen, 0x0F) << 4;
        EncodeLiterals(bytes, token, anchor, literalLen, @out);
    }

    private static void EncodeSequence(byte[] bytes, int anchor, int matchRef, int matchOff, int matchLen, DataOutput @out)
    {
        int literalLen = matchOff - anchor;
        if (Asserts.Enabled && !(matchLen >= 4))
            throw new InvalidOperationException("matchLen>=4");
        // encode token
        int token = (Math.Min(literalLen, 0x0F) << 4) | Math.Min(matchLen - 4, 0x0F);
        EncodeLiterals(bytes, token, anchor, literalLen, @out);
        // encode match dec
        int matchDec = matchOff - matchRef;
        if (Asserts.Enabled && !(matchDec > 0 && matchDec < 1 << 16))
            throw new InvalidOperationException("matchDec>0&&matchDec<1<<16");
        @out.WriteShort((short)matchDec);
        // encode match len
        if (matchLen >= MinMatch + 0x0F)
        {
            EncodeLen(matchLen - 0x0F - MinMatch, @out);
        }
    }

    /// <summary>
    /// A record of previous occurrences of sequences of 4 bytes.
    /// </summary>
    public abstract class HashTable
    {
        /// <summary>
        /// Reset this hash table in order to compress the given content.
        /// </summary>
        internal abstract void Reset(byte[] b, int off, int len);
        /// <summary>
        /// Init <c>dictLen</c> bytes to be used as a dictionary.
        /// </summary>
        internal abstract void InitDictionary(int dictLen);
        /// <summary>
        /// Advance the cursor to <c>off</c> and return an index that stored the same 4 bytes as <c>b[o:o+4)</c>. This may only be called on strictly increasing sequences of offsets. A return
        /// value of <c>-1</c> indicates that no other index could be found.
        /// </summary>
        internal abstract int Get(int off);
        /// <summary>
        /// Return an index that less than <c>off</c> and stores the same 4 bytes. Unlike <see cref="Get"/>,
        /// it doesn't need to be called on increasing offsets. A return value of <c>-1</c> indicates
        /// that no other index could be found.
        /// </summary>
        internal abstract int Previous(int off);
        // For testing
        internal abstract bool AssertReset();
        public int this[int off]
        {
            get
            {
                return Get(off);
            }
        }
    }

    private abstract class Table
    {
        internal abstract void Set(int offset, int value);
        internal abstract int GetAndSet(int offset, int value);
        internal abstract int BitsPerValue { get; }
        internal abstract int Count { get; }
        internal int this[int index]
        {
            set { Set(index, value); }
        }
    }

    /// <summary>
    /// 16 bits per offset. This is by far the most commonly used table since it gets used whenever
    /// compressing inputs whose size is &lt;= 64kB.
    /// </summary>
    private sealed class Table16 : Table
    {
        internal readonly ushort[] table;
        internal Table16(int size)
        {
            this.table = new ushort[size];
        }

        internal override void Set(int index, int value)
        {
            if (Asserts.Enabled && !(value >= 0 && value < 1 << 16))
                throw new InvalidOperationException("value>=0&&value<1<<16");
            table[index] = (ushort)value;
        }

        internal override int GetAndSet(int index, int value)
        {
            int prev = table[index];
            Set(index, value);
            return prev;
        }

        internal override int BitsPerValue => (sizeof(short) * 8);

        internal override int Count => table.Length;
    }

    /// <summary>
    /// 32 bits per value, only used when inputs exceed 64kB, e.g. very large stored fields.
    /// </summary>
    private sealed class Table32 : Table
    {
        internal readonly int[] table;
        internal Table32(int size)
        {
            this.table = new int[size];
        }

        internal override void Set(int index, int value)
        {
            table[index] = value;
        }

        internal override int GetAndSet(int index, int value)
        {
            int prev = table[index];
            Set(index, value);
            return prev;
        }

        internal override int BitsPerValue => (sizeof(int) * 8);

        internal override int Count => table.Length;
    }

    /// <summary>
    /// Simple lossy <see cref="HashTable"/> that only stores the last occurrence for each hash on <c>2^14</c> bytes of memory.
    /// </summary>
    public sealed class FastCompressionHashTable : LZ4.HashTable
    {
        private byte[] bytes;
        private int @base;
        private int lastOff;
        private int end;
        private int hashLog;
        private Table hashTable;
        private byte[] compressed = [];
        /// <summary>
        /// Sole constructor
        /// </summary>
        public FastCompressionHashTable()
        {
        }

        /// <summary>
        /// What <see cref="CompressWithDictionary"/> does with this table, in a single loop: it finds the same matches and writes the same bytes. HotSpot
        /// dissolves the calls that Java makes for every byte, .NET does not.
        /// </summary>
        internal void Compress(byte[] bytes, int dictOff, int dictLen, int len, DataOutput @out)
        {
            // what finds no match takes a byte more for every 255, and copies of 16 bytes run over the end
            int most = len + len / 255 + 32;
            if (compressed.Length < most)
            {
                compressed = GC.AllocateUninitializedArray<byte>(ArrayUtil.Oversize(most, 1));
            }

            ReadOnlySpan<byte> input = bytes.AsSpan(dictOff, dictLen + len);
            int written;
            if (len <= LastLiterals + MinMatch)
            {
                written = WriteLastLiterals(ref MemoryMarshal.GetReference(input), dictLen, len, ref MemoryMarshal.GetArrayDataReference(compressed), 0);
            }
            else
            {
                Reset(bytes, dictOff, dictLen + len);
                written = hashTable is Table16 small ? Compress(input, dictLen, small.table, 32 - hashLog, compressed) : Compress(input, dictLen, ((Table32)hashTable).table, 32 - hashLog, compressed);
            }

            @out.WriteBytes(compressed, 0, written);
        }

        private static int Compress<T>(ReadOnlySpan<byte> input, int dictLen, T[] table, int hashShift, byte[] compressed)
            where T : unmanaged, IBinaryInteger<T>
        {
            ref byte src = ref MemoryMarshal.GetReference(input);
            ref byte dest = ref MemoryMarshal.GetArrayDataReference(compressed);
            ref T entries = ref MemoryMarshal.GetArrayDataReference(table);
            for (int i = 0; i < dictLen; i++)
            {
                Unsafe.Add(ref entries, (uint)(Read32(ref src, i) * -1640531535) >> hashShift) = T.CreateTruncating(i);
            }

            int limit = input.Length - LastLiterals, matchLimit = limit - MinMatch;
            int off = dictLen, anchor = dictLen, o = 0;
            while (true)
            {
                // find a match
                int @ref;
                while (true)
                {
                    if (off >= matchLimit)
                    {
                        return WriteLastLiterals(ref src, anchor, input.Length - anchor, ref dest, o);
                    }

                    int v = Read32(ref src, off);
                    ref T entry = ref Unsafe.Add(ref entries, (uint)(v * -1640531535) >> hashShift);
                    @ref = int.CreateTruncating(entry);
                    entry = T.CreateTruncating(off);
                    // an earlier input may have left what is not before this place
                    if ((uint)(off - @ref - 1) < MaxDistance - 1 && Read32(ref src, @ref) == v)
                    {
                        break;
                    }

                    off++;
                }

                int end = EndOfMatch(ref src, @ref + MinMatch, off + MinMatch, limit);
                int literalLen = off - anchor, matchLen = end - off - MinMatch;
                Unsafe.Add(ref dest, o++) = (byte)(Math.Min(literalLen, 0x0F) << 4 | Math.Min(matchLen, 0x0F));
                o = WriteLiterals(ref src, anchor, literalLen, literalLen <= 16 && anchor + 16 <= input.Length, ref dest, o);
                int matchDec = off - @ref;
                Unsafe.Add(ref dest, o) = (byte)matchDec;
                Unsafe.Add(ref dest, o + 1) = (byte)(matchDec >> 8);
                o += sizeof(short);
                if (matchLen >= 0x0F)
                {
                    o = WriteLength(matchLen - 0x0F, ref dest, o);
                }

                off = anchor = end;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int Read32(ref byte src, int i) => Unsafe.ReadUnaligned<int>(ref Unsafe.Add(ref src, i));

        /// <summary>
        /// Where the bytes from <c>off</c> on, up to <c>limit</c>, no longer are those from <c>ref</c> on.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int EndOfMatch(ref byte src, int @ref, int off, int limit)
        {
            for (; off <= limit - sizeof(ulong); @ref += sizeof(ulong), off += sizeof(ulong))
            {
                ulong differ = Unsafe.ReadUnaligned<ulong>(ref Unsafe.Add(ref src, @ref)) ^ Unsafe.ReadUnaligned<ulong>(ref Unsafe.Add(ref src, off));
                if (differ != 0)
                {
                    return off + ((BitConverter.IsLittleEndian ? BitOperations.TrailingZeroCount(differ) : BitOperations.LeadingZeroCount(differ)) >> 3);
                }
            }

            while (off < limit && Unsafe.Add(ref src, @ref) == Unsafe.Add(ref src, off))
            {
                @ref++;
                off++;
            }

            return off;
        }

        private static int WriteLastLiterals(ref byte src, int anchor, int literalLen, ref byte dest, int o)
        {
            Unsafe.Add(ref dest, o++) = (byte)(Math.Min(literalLen, 0x0F) << 4);
            return WriteLiterals(ref src, anchor, literalLen, false, ref dest, o);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int WriteLiterals(ref byte src, int anchor, int literalLen, bool readsUpTo16, ref byte dest, int o)
        {
            if (literalLen >= 0x0F)
            {
                o = WriteLength(literalLen - 0x0F, ref dest, o);
            }

            if (readsUpTo16)
            {
                Vector128.LoadUnsafe(ref src, (uint)anchor).StoreUnsafe(ref dest, (uint)o);
            }
            else
            {
                Unsafe.CopyBlockUnaligned(ref Unsafe.Add(ref dest, o), ref Unsafe.Add(ref src, anchor), (uint)literalLen);
            }

            return o + literalLen;
        }

        private static int WriteLength(int l, ref byte dest, int o)
        {
            for (; l >= 0xFF; l -= 0xFF)
            {
                Unsafe.Add(ref dest, o++) = 0xFF;
            }

            Unsafe.Add(ref dest, o++) = (byte)l;
            return o;
        }

        internal override void Reset(byte[] bytes, int off, int len)
        {
            Objects.CheckFromIndexSize(off, len, bytes.Length);
            this.bytes = bytes;
            this.@base = off;
            this.end = off + len;
            int bitsPerOffset;
            if (len - LastLiterals < 1 << (sizeof(short) * 8))
            {
                bitsPerOffset = sizeof(short) * 8;
            }
            else
            {
                bitsPerOffset = sizeof(int) * 8;
            }

            int bitsPerOffsetLog = 32 - Integer.NumberOfLeadingZeros(bitsPerOffset - 1);
            hashLog = MemoryUsage + 3 - bitsPerOffsetLog;
            if (hashTable == null || hashTable.Count < 1 << hashLog || hashTable.BitsPerValue < bitsPerOffset)
            {
                if (bitsPerOffset > (sizeof(short) * 8))
                {
                    if (Asserts.Enabled && !(bitsPerOffset == (sizeof(int) * 8)))
                        throw new InvalidOperationException("bitsPerOffset==(sizeof(int) * 8)");
                    hashTable = new Table32(1 << hashLog);
                }
                else
                {
                    if (Asserts.Enabled && !(bitsPerOffset == (sizeof(short) * 8)))
                        throw new InvalidOperationException("bitsPerOffset==(sizeof(short) * 8)");
                    hashTable = new Table16(1 << hashLog);
                }
            }
            else
            {
            }

            this.lastOff = off - 1;
        }

        internal override void InitDictionary(int dictLen)
        {
            for (int i = 0; i < dictLen; ++i)
            {
                int v = ReadInt(bytes, @base + i);
                int h = Hash(v, hashLog);
                hashTable[h] = i;
            }

            lastOff += dictLen;
        }

        internal override int Get(int off)
        {
            if (Asserts.Enabled && !(off > lastOff))
                throw new InvalidOperationException("off>lastOff");
            if (Asserts.Enabled && !(off < end))
                throw new InvalidOperationException("off<end");
            int v = ReadInt(bytes, off);
            int h = Hash(v, hashLog);
            int @ref = @base + hashTable.GetAndSet(h, off - @base);
            lastOff = off;
            if (@ref < off && off - @ref < MaxDistance && ReadInt(bytes, @ref) == v)
            {
                return @ref;
            }
            else
            {
                return -1;
            }
        }

        internal override int Previous(int off)
        {
            return -1;
        }

        internal override bool AssertReset()
        {
            return true;
        }
    }

    /// <summary>
    /// A higher-precision <see cref="HashTable"/>. It stores up to 256 occurrences of 4-bytes sequences in
    /// the last <c>2^16</c> bytes, which makes it much more likely to find matches than <see cref="FastCompressionHashTable"/>.
    /// </summary>
    public sealed class HighCompressionHashTable : LZ4.HashTable
    {
        private static readonly int MaxAttempts = 256;
        private static readonly int Mask = MaxDistance - 1;
        private byte[] bytes;
        private int @base;
        private int next;
        private int end;
        private readonly int[] hashTable;
        private readonly short[] chainTable;
        private int attempts = 0;
        /// <summary>
        /// Sole constructor
        /// </summary>
        public HighCompressionHashTable()
        {
            hashTable = new int[HashTableSizeHc];
            Arrays.Fill(hashTable, -1);
            chainTable = new short[MaxDistance];
            Arrays.Fill(chainTable, unchecked((short)0xFFFF));
        }

        internal override void Reset(byte[] bytes, int off, int len)
        {
            Objects.CheckFromIndexSize(off, len, bytes.Length);
            if (end - @base < chainTable.Length)
            {
                // The last call to compress was done on less than 64kB, let's not reset
                // the hashTable and only reset the relevant parts of the chainTable.
                // This helps avoid slowing down calling compress() many times on short
                // inputs.
                int startOffset = @base & Mask;
                int endOffset = end == 0 ? 0 : ((end - 1) & Mask) + 1;
                if (startOffset < endOffset)
                {
                    Arrays.Fill(chainTable, startOffset, endOffset, unchecked((short)0xFFFF));
                }
                else
                {
                    Arrays.Fill(chainTable, 0, endOffset, unchecked((short)0xFFFF));
                    Arrays.Fill(chainTable, startOffset, chainTable.Length, unchecked((short)0xFFFF));
                }
            }
            else
            {
                // The last call to compress was done on a large enough amount of data
                // that it's fine to reset both tables
                Arrays.Fill(hashTable, -1);
                Arrays.Fill(chainTable, unchecked((short)0xFFFF));
            }

            this.bytes = bytes;
            this.@base = off;
            this.next = off;
            this.end = off + len;
        }

        internal override void InitDictionary(int dictLen)
        {
            if (Asserts.Enabled && !(next == @base))
                throw new InvalidOperationException("next==@base");
            for (int i = 0; i < dictLen; ++i)
            {
                AddHash(@base + i);
            }

            next += dictLen;
        }

        internal override int Get(int off)
        {
            if (Asserts.Enabled && !(off >= next))
                throw new InvalidOperationException("off>=next");
            if (Asserts.Enabled && !(off < end))
                throw new InvalidOperationException("off<end");
            for (; next < off; next++)
            {
                AddHash(next);
            }

            int v = ReadInt(bytes, off);
            int h = HashHC(v);
            attempts = 0;
            int @ref = hashTable[h];
            if (@ref >= off)
            {
                // remainder from a previous call to compress()
                return -1;
            }

            for (int min = Math.Max(@base, off - MaxDistance + 1); @ref >= min && attempts < MaxAttempts; @ref -= chainTable[@ref & Mask] & 0xFFFF, attempts++)
            {
                if (ReadInt(bytes, @ref) == v)
                {
                    return @ref;
                }
            }

            return -1;
        }

        private void AddHash(int off)
        {
            int v = ReadInt(bytes, off);
            int h = HashHC(v);
            int delta = off - hashTable[h];
            if (delta <= 0 || delta >= MaxDistance)
            {
                delta = MaxDistance - 1;
            }

            chainTable[off & Mask] = (short)delta;
            hashTable[h] = off;
        }

        internal override int Previous(int off)
        {
            int v = ReadInt(bytes, off);
            for (int @ref = off - (chainTable[off & Mask] & 0xFFFF); @ref >= @base && attempts < MaxAttempts; @ref -= chainTable[@ref & Mask] & 0xFFFF, attempts++)
            {
                if (ReadInt(bytes, @ref) == v)
                {
                    return @ref;
                }
            }

            return -1;
        }

        internal override bool AssertReset()
        {
            for (int i = 0; i < chainTable.Length; ++i)
            {
                if (Asserts.Enabled && !(chainTable[i] == unchecked((short)0xFFFF)))
                    throw new InvalidOperationException(Convert.ToString(i, CultureInfo.InvariantCulture));
            }

            return true;
        }
    }

    /// <summary>
    /// Compress <c>bytes[off:off+len]</c> into <c>out</c> using at most 16kB of memory. <c>ht</c>
    /// shouldn't be shared across threads but can safely be reused.
    /// </summary>
    internal static void Compress(byte[] bytes, int off, int len, DataOutput @out, LZ4.HashTable ht)
    {
        CompressWithDictionary(bytes, off, 0, len, @out, ht);
    }

    /// <summary>
    /// <para>
    /// Compress <c>bytes[dictOff+dictLen:dictOff+dictLen+len]</c> into <c>out</c> using at most 16kB
    /// of memory. <c>bytes[dictOff:dictOff+dictLen]</c> will be used as a dictionary. <c>dictLen</c>
    /// must not be greater than <see cref="LZ4.MaxDistance">64kB</see>, the maximum window size.
    /// </para>
    /// <para>
    /// <c>ht</c> shouldn't be shared across threads but can safely be reused.
    /// </para>
    /// </summary>
    internal static void CompressWithDictionary(byte[] bytes, int dictOff, int dictLen, int len, DataOutput @out, LZ4.HashTable ht)
    {
        Objects.CheckFromIndexSize(dictOff, dictLen, bytes.Length);
        Objects.CheckFromIndexSize(dictOff + dictLen, len, bytes.Length);
        if (dictLen > MaxDistance)
        {
            throw new ArgumentException("dictLen must not be greater than 64kB, but got " + dictLen);
        }

        if (ht is FastCompressionHashTable fast)
        {
            fast.Compress(bytes, dictOff, dictLen, len, @out);
            return;
        }

        int end = dictOff + dictLen + len;
        int off = dictOff + dictLen;
        int anchor = off;
        if (len > LastLiterals + MinMatch)
        {
            int limit = end - LastLiterals;
            int matchLimit = limit - MinMatch;
            ht.Reset(bytes, dictOff, dictLen + len);
            ht.InitDictionary(dictLen);
            while (off <= limit)
            {
                // find a match
                int @ref;
                while (true)
                {
                    if (off >= matchLimit)
                    {
                        goto main;
                    }

                    @ref = ht[off];
                    if (@ref != -1)
                    {
                        if (Asserts.Enabled && !(@ref >= dictOff && @ref < off))
                            throw new InvalidOperationException("@ref>=dictOff&&@ref<off");
                        if (Asserts.Enabled && !(ReadInt(bytes, @ref) == ReadInt(bytes, off)))
                            throw new InvalidOperationException("ReadInt(bytes,@ref)==ReadInt(bytes,off)");
                        break;
                    }

                    ++off;
                }

                // compute match length
                int matchLen = MinMatch + CommonBytes(bytes, @ref + MinMatch, off + MinMatch, limit);
                // try to find a better match
                for (int r = ht.Previous(@ref), min = Math.Max(off - MaxDistance + 1, dictOff); r >= min; r = ht.Previous(r))
                {
                    if (Asserts.Enabled && !(ReadInt(bytes, r) == ReadInt(bytes, off)))
                        throw new InvalidOperationException("ReadInt(bytes,r)==ReadInt(bytes,off)");
                    int rMatchLen = MinMatch + CommonBytes(bytes, r + MinMatch, off + MinMatch, limit);
                    if (rMatchLen > matchLen)
                    {
                        @ref = r;
                        matchLen = rMatchLen;
                    }
                }

                EncodeSequence(bytes, anchor, @ref, off, matchLen, @out);
                off += matchLen;
                anchor = off;
            }
        main:;
        }

        // last literals
        int literalLen = end - anchor;
        if (Asserts.Enabled && !(literalLen >= LastLiterals || literalLen == len))
            throw new InvalidOperationException("literalLen>=LAST_LITERALS||literalLen==len");
        EncodeLastLiterals(bytes, anchor, end - anchor, @out);
    }
}
