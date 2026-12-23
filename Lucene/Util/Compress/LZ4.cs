using Lucene.Store;
using Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;
using System.Globalization;
using System.Buffers.Binary;
using System.Runtime.Intrinsics;

namespace Lucene.Util.Compress;
public sealed class LZ4
{
    private LZ4()
    {
    }

    /// <summary>
    /// Window size: this is the maximum supported distance between two strings so that LZ4 can replace
    /// the second one by a reference to the first one.
    /// </summary>
     // maximum distance of a reference
    public static readonly int MAX_DISTANCE = 1 << 16;
    internal static readonly int MEMORY_USAGE = 14;
    // minimum length of a match
    internal static readonly int MIN_MATCH = 4;
    // the last 5 bytes must be encoded as literals
    internal static readonly int LAST_LITERALS = 5;
    // log size of the dictionary for compressHC
    internal static readonly int HASH_LOG_HC = 15;
    internal static readonly int HASH_TABLE_SIZE_HC = 1 << HASH_LOG_HC;

    /// <summary>
    /// Minimum length of an overlapping match to expand with bulk copies instead of byte by byte. See
    /// https://github.com/apache/lucene/pull/16746.
    /// </summary>
    internal static readonly int MIN_BULK_OVERLAP_LEN = 274;

    private static int Hash(int i, int hashBits)
    {
        return (i * -1640531535) >>> (32 - hashBits);
    }

    private static int HashHC(int i)
    {
        return Hash(i, HASH_LOG_HC);
    }

    private static int ReadInt(byte[] buf, int i)
    {
        // According to LZ4's algorithm the endianness does not matter at all:
        return (int)(BitUtil.VH_NATIVE_INT.Get(buf, i));
    }

    private static int CommonBytes(byte[] b, int o1, int o2, int limit)
    {
        if (Asserts.Enabled && !(o1 < o2))
            throw new InvalidOperationException("o1<o2");
        // never -1 because lengths always differ
        return DummyArrays.Mismatch(b, o1, limit, b, o2, limit);
    }

    /// <summary>
    /// Decompress at least {@code decompressedLen} bytes into {@code dest[dOff:]}. Please note that
    /// {@code dest} must be large enough to be able to hold <b>all</b> decompressed data (meaning that
    /// you need to know the total decompressed length). If the given bytes were compressed using a
    /// preset dictionary then the same dictionary must be provided in {@code dest[dOff-dictLen:dOff]}.
    /// </summary>
    public static int Decompress(Lucene.Store.DataInput compressed, int decompressedLen, byte[] dest, int dOff)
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
                    while ((len = compressed.ReadByte()) == (byte)(0xFF))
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
                throw new System.IO.IOException("offset 0 is invalid");
            }

            if (matchDec > dOff)
            {
                // The match would reference bytes before dest[0], which this call never wrote.
                throw new System.IO.IOException("match offset " + matchDec + " is invalid, only " + dOff + " bytes are available");
            }

            int matchLen = token & 0x0F;
            if (matchLen == 0x0F)
            {
                int len;
                while ((len = compressed.ReadByte()) == (byte)(0xFF))
                {
                    matchLen += 0xFF;
                }

                matchLen += len & 0xFF;
            }

            matchLen += MIN_MATCH;
            // copying a multiple of 8 bytes can make decompression from 5% to 10% faster
            int fastLen = (matchLen + 7) & unchecked((int) 0xFFFFFFF8);
            if (matchDec < matchLen || dOff + fastLen > destEnd)
            {
                if (matchLen >= MIN_BULK_OVERLAP_LEN && matchDec < matchLen)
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
                throw new System.IO.IOException("offset 0 is invalid");
            }

            if (matchDec > dOff)
            {
                // The match would reference bytes before dest[0], which this call never wrote.
                throw new System.IO.IOException("match offset " + matchDec + " is invalid, only " + dOff + " bytes are available");
            }

            int matchLen = token & 0x0F;
            if (matchLen == 0x0F)
            {
                matchLen += ReadLength(compressed, ref i);
            }

            matchLen += MIN_MATCH;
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
            else if (matchLen >= MIN_BULK_OVERLAP_LEN)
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
            DummyArrays.Fill(dest, dOff, dOff + matchLen, dest[dOff - 1]);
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

    private static void EncodeLen(int l, Lucene.Store.DataOutput @out)
    {
        while (l >= 0xFF)
        {
            @out.WriteByte((byte)(0xFF));
            l -= 0xFF;
        }

        @out.WriteByte((byte)(l));
    }

    private static void EncodeLiterals(byte[] bytes, int token, int anchor, int literalLen, Lucene.Store.DataOutput @out)
    {
        @out.WriteByte((byte)(token));
        // encode literal length
        if (literalLen >= 0x0F)
        {
            EncodeLen(literalLen - 0x0F, @out);
        }

        // encode literals
        @out.WriteBytes(bytes, anchor, literalLen);
    }

    private static void EncodeLastLiterals(byte[] bytes, int anchor, int literalLen, Lucene.Store.DataOutput @out)
    {
        int token = Math.Min(literalLen, 0x0F) << 4;
        EncodeLiterals(bytes, token, anchor, literalLen, @out);
    }

    private static void EncodeSequence(byte[] bytes, int anchor, int matchRef, int matchOff, int matchLen, Lucene.Store.DataOutput @out)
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
        @out.WriteShort((short)(matchDec));
        // encode match len
        if (matchLen >= MIN_MATCH + 0x0F)
        {
            EncodeLen(matchLen - 0x0F - MIN_MATCH, @out);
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
        /// Init {@code dictLen} bytes to be used as a dictionary.
        /// </summary>
        internal abstract void InitDictionary(int dictLen);
        /// <summary>
        /// Advance the cursor to {@code off} and return an index that stored the same 4 bytes as {@code
        /// b[o:o+4)}. This may only be called on strictly increasing sequences of offsets. A return
        /// value of {@code -1} indicates that no other index could be found.
        /// </summary>
        internal abstract int Get(int off);
        /// <summary>
        /// Return an index that less than {@code off} and stores the same 4 bytes. Unlike {@link #get},
        /// it doesn't need to be called on increasing offsets. A return value of {@code -1} indicates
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
        internal abstract int GetBitsPerValue();
        internal abstract int Size();
        internal int this[int index]
        {
            set{ Set(index, value); }
        }
    }

    /// <summary>
    /// 16 bits per offset. This is by far the most commonly used table since it gets used whenever
    /// compressing inputs whose size is <  =  6 4 kB.  
    /// </summary>
    private class Table16 : Table
    {
        private readonly short[] table;
        internal Table16(int size)
        {
            this.table = new short[size];
        }

        internal override void Set(int index, int value)
        {
            if (Asserts.Enabled && !(value >= 0 && value < 1 << 16))
                throw new InvalidOperationException("value>=0&&value<1<<16");
            table[index] = (short)(value);
        }

        internal override int GetAndSet(int index, int value)
        {
            int prev = ShortUtils.ToUnsignedInt(table[index]);
            Set(index, value);
            return prev;
        }

        internal override int GetBitsPerValue()
        {
            return (sizeof(short) * 8);
        }

        internal override int Size()
        {
            return table.Length;
        }
    }

    /// <summary>
    /// 32 bits per value, only used when inputs exceed 64kB, e.g. very large stored fields.
    /// </summary>
    private class Table32 : Table
    {
        private readonly int[] table;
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

        internal override int GetBitsPerValue()
        {
            return (sizeof(int) * 8);
        }

        internal override int Size()
        {
            return table.Length;
        }
    }

    /// <summary>
    /// Simple lossy {@link HashTable} that only stores the last occurrence for each hash on {@code
    /// 2^14} bytes of memory.
    /// </summary>
    public sealed class FastCompressionHashTable : Lucene.Util.Compress.LZ4.HashTable
    {
        private byte[] bytes;
        private int @base;
        private int lastOff;
        private int end;
        private int hashLog;
        private Table hashTable;
        /// <summary>
        /// Sole constructor
        /// </summary>
        public FastCompressionHashTable()
        {
        }

        internal override void Reset(byte[] bytes, int off, int len)
        {
            Objects.CheckFromIndexSize(off, len, bytes.Length);
            this.bytes = bytes;
            this.@base = off;
            this.end = off + len;
            int bitsPerOffset;
            if (len - LAST_LITERALS < 1 << (sizeof(short) * 8))
            {
                bitsPerOffset = (sizeof(short) * 8);
            }
            else
            {
                bitsPerOffset = (sizeof(int) * 8);
            }

            int bitsPerOffsetLog = 32 - Integer.NumberOfLeadingZeros(bitsPerOffset - 1);
            hashLog = MEMORY_USAGE + 3 - bitsPerOffsetLog;
            if (hashTable == null || hashTable.Size() < 1 << hashLog || hashTable.GetBitsPerValue() < bitsPerOffset)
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
            if (@ref < off && off - @ref < MAX_DISTANCE && ReadInt(bytes, @ref) == v)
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
    /// A higher-precision {@link HashTable}. It stores up to 256 occurrences of 4-bytes sequences in
    /// the last {@code 2^16} bytes, which makes it much more likely to find matches than {@link
    /// FastCompressionHashTable}.
    /// </summary>
    public sealed class HighCompressionHashTable : Lucene.Util.Compress.LZ4.HashTable
    {
        private static readonly int MAX_ATTEMPTS = 256;
        private static readonly int MASK = MAX_DISTANCE - 1;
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
            hashTable = new int[HASH_TABLE_SIZE_HC];
            DummyArrays.Fill(hashTable, -1);
            chainTable = new short[MAX_DISTANCE];
            DummyArrays.Fill(chainTable,unchecked( (short)(0xFFFF)));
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
                int startOffset = @base & MASK;
                int endOffset = end == 0 ? 0 : ((end - 1) & MASK) + 1;
                if (startOffset < endOffset)
                {
                    DummyArrays.Fill(chainTable, startOffset, endOffset, unchecked((short)(0xFFFF)));
                }
                else
                {
                    DummyArrays.Fill(chainTable, 0, endOffset,unchecked( (short)(0xFFFF)));
                    DummyArrays.Fill(chainTable, startOffset, chainTable.Length,unchecked( (short)(0xFFFF)));
                }
            }
            else
            {
                // The last call to compress was done on a large enough amount of data
                // that it's fine to reset both tables
                DummyArrays.Fill(hashTable, -1);
                DummyArrays.Fill(chainTable,unchecked( (short)(0xFFFF)));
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

            for (int min = Math.Max(@base, off - MAX_DISTANCE + 1); @ref >= min && attempts < MAX_ATTEMPTS; @ref -= chainTable[@ref & MASK] & 0xFFFF, attempts++)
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
            if (delta <= 0 || delta >= MAX_DISTANCE)
            {
                delta = MAX_DISTANCE - 1;
            }

            chainTable[off & MASK] = (short)(delta);
            hashTable[h] = off;
        }

        internal override int Previous(int off)
        {
            int v = ReadInt(bytes, off);
            for (int @ref = off - (chainTable[off & MASK] & 0xFFFF); @ref >= @base && attempts < MAX_ATTEMPTS; @ref -= chainTable[@ref & MASK] & 0xFFFF, attempts++)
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
                if (Asserts.Enabled && !(chainTable[i] == unchecked((short)(0xFFFF))))
                    throw new InvalidOperationException(Convert.ToString(i, CultureInfo.InvariantCulture));
            }

            return true;
        }
    }

    /// <summary>
    /// Compress {@code bytes[off:off+len]} into {@code out} using at most 16kB of memory. {@code ht}
    /// shouldn't be shared across threads but can safely be reused.
    /// </summary>
    public static void Compress(byte[] bytes, int off, int len, Lucene.Store.DataOutput @out, Lucene.Util.Compress.LZ4.HashTable ht)
    {
        CompressWithDictionary(bytes, off, 0, len, @out, ht);
    }

    /// <summary>
    /// Compress {@code bytes[dictOff+dictLen:dictOff+dictLen+len]} into {@code out} using at most 16kB
    /// of memory. {@code bytes[dictOff:dictOff+dictLen]} will be used as a dictionary. {@code dictLen}
    /// must not be greater than {@link LZ4#MAX_DISTANCE 64kB}, the maximum window size.
    /// 
    /// <p>{@code ht} shouldn't be shared across threads but can safely be reused.
    /// </summary>
    public static void CompressWithDictionary(byte[] bytes, int dictOff, int dictLen, int len, Lucene.Store.DataOutput @out, Lucene.Util.Compress.LZ4.HashTable ht)
    {
        Objects.CheckFromIndexSize(dictOff, dictLen, bytes.Length);
        Objects.CheckFromIndexSize(dictOff + dictLen, len, bytes.Length);
        if (dictLen > MAX_DISTANCE)
        {
            throw new ArgumentException("dictLen must not be greater than 64kB, but got " + dictLen);
        }

        int end = dictOff + dictLen + len;
        int off = dictOff + dictLen;
        int anchor = off;
        if (len > LAST_LITERALS + MIN_MATCH)
        {
            int limit = end - LAST_LITERALS;
            int matchLimit = limit - MIN_MATCH;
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
                    int matchLen = MIN_MATCH + CommonBytes(bytes, @ref + MIN_MATCH, off + MIN_MATCH, limit);
                    // try to find a better match
                    for (int r = ht.Previous(@ref), min = Math.Max(off - MAX_DISTANCE + 1, dictOff); r >= min; r = ht.Previous(r))
                    {
                        if (Asserts.Enabled && !(ReadInt(bytes, r) == ReadInt(bytes, off)))
                            throw new InvalidOperationException("ReadInt(bytes,r)==ReadInt(bytes,off)");
                        int rMatchLen = MIN_MATCH + CommonBytes(bytes, r + MIN_MATCH, off + MIN_MATCH, limit);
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
        if (Asserts.Enabled && !(literalLen >= LAST_LITERALS || literalLen == len))
            throw new InvalidOperationException("literalLen>=LAST_LITERALS||literalLen==len");
        EncodeLastLiterals(bytes, anchor, end - anchor, @out);
    }
}