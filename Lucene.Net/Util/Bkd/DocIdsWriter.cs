using static Org.Apache.Lucene.Index.PointValues;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Util.Bkd;
internal sealed class DocIdsWriter
{
    private static readonly byte CONTINUOUS_IDS = (byte)(-2);
    private static readonly byte BITSET_IDS = (byte)(-1);
    private static readonly byte DELTA_BPV_16 = (byte)(16);
    private static readonly byte BPV_24 = (byte)(24);
    private static readonly byte BPV_32 = (byte)(32);
    // These signs are legacy, should no longer be used in the writing side.
    private static readonly byte LEGACY_DELTA_VINT = (byte)(0);
    private readonly int[] scratch;
    /// <summary>
    /// IntsRef to be used to iterate over the scratch buffer. A single instance is reused to avoid
    /// re-allocating the object. The ints and length fields need to be reset each use.
    /// 
    /// <p>The main reason for existing is to be able to call the {@link
    /// IntersectVisitor#visit(IntsRef)} method rather than the {@link IntersectVisitor#visit(int)}
    /// method. This seems to make a difference in performance, probably due to fewer virtual calls
    /// then happening (once per read call rather than once per doc).
    /// </summary>
    private readonly IntsRef scratchIntsRef = new IntsRef();
    DocIdsWriter()
    {
        // This is here to not rely on the default constructor of IntsRef to set offset to 0
        scratchIntsRef.offset = 0;
    }

    internal DocIdsWriter(int maxPointsInLeaf)
    {
        scratch = new int[maxPointsInLeaf];
    }

    internal void WriteDocIds(int[] docIds, int start, int count, Org.Apache.Lucene.Store.DataOutput @out)
    {
        // docs can be sorted either when all docs in a block have the same value
        // or when a segment is sorted
        bool strictlySorted = true;
        int min = docIds[0];
        int max = docIds[0];
        for (int i = 1; i < count; ++i)
        {
            int last = docIds[start + i - 1];
            int current = docIds[start + i];
            if (last >= current)
            {
                strictlySorted = false;
            }

            min = Math.Min(min, current);
            max = Math.Max(max, current);
        }

        int min2max = max - min + 1;
        if (strictlySorted)
        {
            if (min2max == count)
            {
                // continuous ids, typically happens when segment is sorted
                @out.WriteByte(CONTINUOUS_IDS);
                @out.WriteVInt(docIds[start]);
                return;
            }
            else if (min2max <= (count << 4))
            {
                if (!(min2max > count))
                    Debug.Fail("min2max: " + min2max + ", count: " + count);
                // Only trigger bitset optimization when max - min + 1 <= 16 * count in order to avoid
                // expanding too much storage.
                // A field with lower cardinality will have higher probability to trigger this optimization.
                @out.WriteByte(BITSET_IDS);
                WriteIdsAsBitSet(docIds, start, count, @out);
                return;
            }
        }

        if (min2max <= 0xFFFF)
        {
            @out.WriteByte(DELTA_BPV_16);
            for (int i = 0; i < count; i++)
            {
                scratch[i] = docIds[start + i] - min;
            }

            @out.WriteVInt(min);
            int halfLen = count >>> 1;
            for (int i = 0; i < halfLen; ++i)
            {
                scratch[i] = scratch[halfLen + i] | (scratch[i] << 16);
            }

            for (int i = 0; i < halfLen; i++)
            {
                @out.WriteInt(scratch[i]);
            }

            if ((count & 1) == 1)
            {
                @out.WriteShort((short)(scratch[count - 1]));
            }
        }
        else
        {
            if (max <= 0xFFFFFF)
            {
                @out.WriteByte(BPV_24);
                // write them the same way we are reading them.
                int i;
                for (i = 0; i < count - 7; i += 8)
                {
                    int doc1 = docIds[start + i];
                    int doc2 = docIds[start + i + 1];
                    int doc3 = docIds[start + i + 2];
                    int doc4 = docIds[start + i + 3];
                    int doc5 = docIds[start + i + 4];
                    int doc6 = docIds[start + i + 5];
                    int doc7 = docIds[start + i + 6];
                    int doc8 = docIds[start + i + 7];
                    long l1 = (doc1 & 0xffffffL) << 40 | (doc2 & 0xffffffL) << 16 | ((doc3 >>> 8) & 0xffffL);
                    long l2 = (doc3 & 0xffL) << 56 | (doc4 & 0xffffffL) << 32 | (doc5 & 0xffffffL) << 8 | ((doc6 >> 16) & 0xffL);
                    long l3 = (doc6 & 0xffffL) << 48 | (doc7 & 0xffffffL) << 24 | (doc8 & 0xffffffL);
                    @out.WriteLong(l1);
                    @out.WriteLong(l2);
                    @out.WriteLong(l3);
                }

                for (; i < count; ++i)
                {
                    @out.WriteShort((short)((docIds[start + i] >>> 8)));
                    @out.WriteByte((byte)(docIds[start + i]));
                }
            }
            else
            {
                @out.WriteByte(BPV_32);
                for (int i = 0; i < count; i++)
                {
                    @out.WriteInt(docIds[start + i]);
                }
            }
        }
    }

    private static void WriteIdsAsBitSet(int[] docIds, int start, int count, Org.Apache.Lucene.Store.DataOutput @out)
    {
        int min = docIds[start];
        int max = docIds[start + count - 1];
        int offsetWords = min >> 6;
        int offsetBits = offsetWords << 6;
        int totalWordCount = FixedBitSet.Bits2words(max - offsetBits + 1);
        long currentWord = 0;
        int currentWordIndex = 0;
        @out.WriteVInt(offsetWords);
        @out.WriteVInt(totalWordCount);
        // build bit set streaming
        for (int i = 0; i < count; i++)
        {
            int index = docIds[start + i] - offsetBits;
            int nextWordIndex = index >> 6;
            if (!(currentWordIndex <= nextWordIndex))
                Debug.Fail("currentWordIndex<=nextWordIndex");
            if (currentWordIndex < nextWordIndex)
            {
                @out.WriteLong(currentWord);
                currentWord = 0L;
                currentWordIndex++;
                while (currentWordIndex < nextWordIndex)
                {
                    currentWordIndex++;
                    @out.WriteLong(0L);
                }
            }

            currentWord |= 1L << index;
        }

        @out.WriteLong(currentWord);
        if (!(currentWordIndex + 1 == totalWordCount))
            Debug.Fail("currentWordIndex+1==totalWordCount");
    }

    /// <summary>
    /// Read {@code count} integers into {@code docIDs}.
    /// </summary>
    internal void ReadInts(IndexInput @in, int count, int[] docIDs)
    {
        int bpv = @in.ReadByte();
        switch (bpv)
        {
            case CONTINUOUS_IDS:
                ReadContinuousIds(@in, count, docIDs);
                break;
            case BITSET_IDS:
                ReadBitSet(@in, count, docIDs);
                break;
            case DELTA_BPV_16:
                ReadDelta16(@in, count, docIDs);
                break;
            case BPV_24:
                ReadInts24(@in, count, docIDs);
                break;
            case BPV_32:
                ReadInts32(@in, count, docIDs);
                break;
            case LEGACY_DELTA_VINT:
                ReadLegacyDeltaVInts(@in, count, docIDs);
                break;
            default:
                throw new System.IO.IOException("Unsupported number of bits per value: " + bpv);
                break;
        }
    }

    private static DocIdSetIterator ReadBitSetIterator(IndexInput @in, int count)
    {
        int offsetWords = @in.ReadVInt();
        int longLen = @in.ReadVInt();
        long[] bits = new long[longLen];
        @in.ReadLongs(bits, 0, longLen);
        FixedBitSet bitSet = new FixedBitSet(bits, longLen << 6);
        return new DocBaseBitSetIterator(bitSet, count, offsetWords << 6);
    }

    private static void ReadContinuousIds(IndexInput @in, int count, int[] docIDs)
    {
        int start = @in.ReadVInt();
        for (int i = 0; i < count; i++)
        {
            docIDs[i] = start + i;
        }
    }

    private static void ReadLegacyDeltaVInts(IndexInput @in, int count, int[] docIDs)
    {
        int doc = 0;
        for (int i = 0; i < count; i++)
        {
            doc += @in.ReadVInt();
            docIDs[i] = doc;
        }
    }

    private static void ReadBitSet(IndexInput @in, int count, int[] docIDs)
    {
        DocIdSetIterator iterator = ReadBitSetIterator(@in, count);
        int docId, pos = 0;
        while ((docId = iterator.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
        {
            docIDs[pos++] = docId;
        }

        if (!(pos == count))
            Debug.Fail("pos: " + pos + ", count: " + count);
    }

    private static void ReadDelta16(IndexInput @in, int count, int[] docIDs)
    {
        int min = @in.ReadVInt();
        int halfLen = count >>> 1;
        @in.ReadInts(docIDs, 0, halfLen);
        for (int i = 0; i < halfLen; ++i)
        {
            int l = docIDs[i];
            docIDs[i] = (l >>> 16) + min;
            docIDs[halfLen + i] = (l & 0xFFFF) + min;
        }

        if ((count & 1) == 1)
        {
            docIDs[count - 1] = Short.ToUnsignedInt(@in.ReadShort()) + min;
        }
    }

    private static void ReadInts24(IndexInput @in, int count, int[] docIDs)
    {
        int i;
        for (i = 0; i < count - 7; i += 8)
        {
            long l1 = @in.ReadLong();
            long l2 = @in.ReadLong();
            long l3 = @in.ReadLong();
            docIDs[i] = (int)((l1 >>> 40));
            docIDs[i + 1] = (int)((l1 >>> 16)) & 0xffffff;
            docIDs[i + 2] = (int)((((l1 & 0xffff) << 8) | (l2 >>> 56)));
            docIDs[i + 3] = (int)((l2 >>> 32)) & 0xffffff;
            docIDs[i + 4] = (int)((l2 >>> 8)) & 0xffffff;
            docIDs[i + 5] = (int)((((l2 & 0xff) << 16) | (l3 >>> 48)));
            docIDs[i + 6] = (int)((l3 >>> 24)) & 0xffffff;
            docIDs[i + 7] = (int)(l3) & 0xffffff;
        }

        for (; i < count; ++i)
        {
            docIDs[i] = (Short.ToUnsignedInt(@in.ReadShort()) << 8) | (uint)(@in.ReadByte());
        }
    }

    private static void ReadInts32(IndexInput @in, int count, int[] docIDs)
    {
        @in.ReadInts(docIDs, 0, count);
    }

    /// <summary>
    /// Read {@code count} integers and feed the result directly to {@link
    /// IntersectVisitor#visit(int)}.
    /// </summary>
    internal void ReadInts(IndexInput @in, int count, Org.Apache.Lucene.Index.PointValues.IntersectVisitor visitor)
    {
        int bpv = @in.ReadByte();
        switch (bpv)
        {
            case CONTINUOUS_IDS:
                ReadContinuousIds(@in, count, visitor);
                break;
            case BITSET_IDS:
                ReadBitSet(@in, count, visitor);
                break;
            case DELTA_BPV_16:
                ReadDelta16(@in, count, visitor);
                break;
            case BPV_24:
                ReadInts24(@in, count, visitor);
                break;
            case BPV_32:
                ReadInts32(@in, count, visitor);
                break;
            case LEGACY_DELTA_VINT:
                ReadLegacyDeltaVInts(@in, count, visitor);
                break;
            default:
                throw new System.IO.IOException("Unsupported number of bits per value: " + bpv);
                break;
        }
    }

    private static void ReadBitSet(IndexInput @in, int count, Org.Apache.Lucene.Index.PointValues.IntersectVisitor visitor)
    {
        DocIdSetIterator bitSetIterator = ReadBitSetIterator(@in, count);
        visitor.Visit(bitSetIterator);
    }

    private static void ReadContinuousIds(IndexInput @in, int count, Org.Apache.Lucene.Index.PointValues.IntersectVisitor visitor)
    {
        int start = @in.ReadVInt();
        int extra = start & 63;
        int offset = start - extra;
        int numBits = count + extra;
        FixedBitSet bitSet = new FixedBitSet(numBits);
        bitSet[extra] = numBits;
        visitor.Visit(new DocBaseBitSetIterator(bitSet, count, offset));
    }

    private static void ReadLegacyDeltaVInts(IndexInput @in, int count, Org.Apache.Lucene.Index.PointValues.IntersectVisitor visitor)
    {
        int doc = 0;
        for (int i = 0; i < count; i++)
        {
            doc += @in.ReadVInt();
            visitor.Visit(doc);
        }
    }

    private void ReadDelta16(IndexInput @in, int count, Org.Apache.Lucene.Index.PointValues.IntersectVisitor visitor)
    {
        ReadDelta16(@in, count, scratch);
        scratchIntsRef.ints = scratch;
        scratchIntsRef.length = count;
        visitor.Visit(scratchIntsRef);
    }

    private static void ReadInts24(IndexInput @in, int count, Org.Apache.Lucene.Index.PointValues.IntersectVisitor visitor)
    {
        int i;
        for (i = 0; i < count - 7; i += 8)
        {
            long l1 = @in.ReadLong();
            long l2 = @in.ReadLong();
            long l3 = @in.ReadLong();
            visitor.Visit((int)((l1 >>> 40)));
            visitor.Visit((int)((l1 >>> 16)) & 0xffffff);
            visitor.Visit((int)((((l1 & 0xffff) << 8) | (l2 >>> 56))));
            visitor.Visit((int)((l2 >>> 32)) & 0xffffff);
            visitor.Visit((int)((l2 >>> 8)) & 0xffffff);
            visitor.Visit((int)((((l2 & 0xff) << 16) | (l3 >>> 48))));
            visitor.Visit((int)((l3 >>> 24)) & 0xffffff);
            visitor.Visit((int)(l3) & 0xffffff);
        }

        for (; i < count; ++i)
        {
            visitor.Visit((Short.ToUnsignedInt(@in.ReadShort()) << 8) | (uint)(@in.ReadByte()));
        }
    }

    private void ReadInts32(IndexInput @in, int count, Org.Apache.Lucene.Index.PointValues.IntersectVisitor visitor)
    {
        @in.ReadInts(scratch, 0, count);
        scratchIntsRef.ints = scratch;
        scratchIntsRef.length = count;
        visitor.Visit(scratchIntsRef);
    }
}