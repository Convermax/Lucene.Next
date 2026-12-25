using System.Numerics;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;

namespace Lucene.Util.Bkd;

internal sealed class DocIdsWriter
{
    private const byte ContinuousIds = unchecked((byte)-2);
    private const byte BitsetIds = unchecked((byte)-1);
    private const byte DeltaBpv16 = unchecked((byte)16);
    private const byte Bpv21 = unchecked((byte)21);
    private const byte Bpv24 = unchecked((byte)24);
    private const byte Bpv32 = unchecked((byte)32);
    // These signs are legacy, should no longer be used in the writing side.
    private const byte LegacyDeltaVint = (byte)0;
    private readonly int[] scratch;
    private readonly LongsRef scratchLongs = new LongsRef();
    /// <summary>
    /// <para>
    /// IntsRef to be used to iterate over the scratch buffer. A single instance is reused to avoid
    /// re-allocating the object. The ints and length fields need to be reset each use.
    /// </para>
    /// <para>
    /// The main reason for existing is to be able to call the <see cref="Lucene.Index.PointValues.IntersectVisitor.Visit(IntsRef)"/> method rather than the <see cref="Lucene.Index.PointValues.IntersectVisitor.Visit(int)"/>
    /// method. This seems to make a difference in performance, probably due to fewer virtual calls
    /// then happening (once per read call rather than once per doc).
    /// </para>
    /// </summary>
    private readonly IntsRef scratchIntsRef = new IntsRef();
    private readonly int version;
    DocIdsWriter()
    {
        // This is here to not rely on the default constructor of IntsRef to set offset to 0
        scratchIntsRef.Offset = 0;
    }

    internal DocIdsWriter(int maxPointsInLeaf, int version)
    {
        this.scratch = new int[maxPointsInLeaf];
        this.version = version;
    }

    internal void WriteDocIds(int[] docIds, int start, int count, DataOutput @out)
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
                @out.WriteByte(ContinuousIds);
                @out.WriteVInt(docIds[start]);
                return;
            }
            else if (min2max <= (count << 4))
            {
                if (Asserts.Enabled && !(min2max > count))
                    throw new InvalidOperationException("min2max: " + min2max + ", count: " + count);
                // Only trigger bitset optimization when max - min + 1 <= 16 * count in order to avoid
                // expanding too much storage.
                // A field with lower cardinality will have higher probability to trigger this optimization.
                @out.WriteByte(BitsetIds);
                WriteIdsAsBitSet(docIds, start, count, @out);
                return;
            }
        }

        if (min2max <= 0xFFFF)
        {
            @out.WriteByte(DeltaBpv16);
            for (int i = 0; i < count; i++)
            {
                scratch[i] = docIds[start + i] - min;
            }

            @out.WriteVInt(min);
            int halfLen = count >> 1;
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
                @out.WriteShort((short)scratch[count - 1]);
            }
        }
        else
        {
            if (max <= 0x1FFFFF && version >= BKDWriter.VersionVectorizeBpv24AndIntroduceBpv21)
            {
                @out.WriteByte(Bpv21);
                int oneThird = FloorToMultipleOf16(count / 3);
                int numInts = oneThird * 2;
                for (int iNum = 0; iNum < numInts; iNum++)
                {
                    scratch[iNum] = docIds[iNum + start] << 11;
                }

                for (int iThird = 0; iThird < oneThird; iThird++)
                {
                    int longIdx = iThird + numInts + start;
                    scratch[iThird] |= docIds[longIdx] & 0x7FF;
                    scratch[iThird + oneThird] |= (docIds[longIdx] >>> 11) & 0x7FF;
                }

                for (int iNumInts = 0; iNumInts < numInts; iNumInts++)
                {
                    @out.WriteInt(scratch[iNumInts]);
                }

                int i = oneThird * 3;
                for (; i < count - 2; i += 3)
                {
                    @out.WriteLong(((long)docIds[i]) | (((long)docIds[i + 1]) << 21) | (((long)docIds[i + 2]) << 42));
                }

                for (; i < count; ++i)
                {
                    @out.WriteShort((short)docIds[start + i]);
                    @out.WriteByte((byte)(docIds[start + i] >>> 16));
                }
            }
            else if (max <= 0xFFFFFF)
            {
                @out.WriteByte(Bpv24);
                if (version < BKDWriter.VersionVectorizeBpv24AndIntroduceBpv21)
                {
                    WriteScalarInts24(docIds, start, count, @out);
                }
                else
                {
                    // encode the docs in the format that can be vectorized decoded.
                    int quarter = count >> 2;
                    int numInts = quarter * 3;
                    for (int i = 0; i < numInts; i++)
                    {
                        scratch[i] = docIds[i + start] << 8;
                    }

                    for (int i = 0; i < quarter; i++)
                    {
                        int longIdx = i + numInts + start;
                        scratch[i] |= docIds[longIdx] & 0xFF;
                        scratch[i + quarter] |= (docIds[longIdx] >>> 8) & 0xFF;
                        scratch[i + quarter * 2] |= docIds[longIdx] >>> 16;
                    }

                    for (int i = 0; i < numInts; i++)
                    {
                        @out.WriteInt(scratch[i]);
                    }

                    for (int i = quarter << 2; i < count; ++i)
                    {
                        @out.WriteShort((short)docIds[start + i]);
                        @out.WriteByte((byte)(docIds[start + i] >>> 16));
                    }
                }
            }
            else
            {
                @out.WriteByte(Bpv32);
                for (int i = 0; i < count; i++)
                {
                    @out.WriteInt(docIds[start + i]);
                }
            }
        }
    }

    private static void WriteScalarInts24(int[] docIds, int start, int count, DataOutput @out)
    {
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
            @out.WriteShort((short)(docIds[start + i] >>> 8));
            @out.WriteByte((byte)docIds[start + i]);
        }
    }

    private static void WriteIdsAsBitSet(int[] docIds, int start, int count, DataOutput @out)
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
            if (Asserts.Enabled && !(currentWordIndex <= nextWordIndex))
                throw new InvalidOperationException("currentWordIndex<=nextWordIndex");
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
        if (Asserts.Enabled && !(currentWordIndex + 1 == totalWordCount))
            throw new InvalidOperationException("currentWordIndex+1==totalWordCount");
    }

    /// <summary>
    /// Read <c>count</c> integers into <c>docIDs</c>.
    /// </summary>
    internal void ReadInts(IndexInput @in, int count, int[] docIDs)
    {
        int bpv = @in.ReadByte();
        switch (bpv)
        {
            case ContinuousIds:
                ReadContinuousIds(@in, count, docIDs);
                break;
            case BitsetIds:
                ReadBitSet(@in, count, docIDs);
                break;
            case DeltaBpv16:
                ReadDelta16(@in, count, docIDs);
                break;
            case Bpv21:
                ReadInts21(@in, count, docIDs);
                break;
            case Bpv24:
                if (version < BKDWriter.VersionVectorizeBpv24AndIntroduceBpv21)
                {
                    ReadScalarInts24(@in, count, docIDs);
                }
                else
                {
                    ReadInts24(@in, count, docIDs);
                }

                break;
            case Bpv32:
                ReadInts32(@in, count, docIDs);
                break;
            case LegacyDeltaVint:
                ReadLegacyDeltaVInts(@in, count, docIDs);
                break;
            default:
                throw new IOException("Unsupported number of bits per value: " + bpv);
        }
    }

    private DocIdSetIterator ReadBitSetIterator(IndexInput @in, int count)
    {
        int offsetWords = @in.ReadVInt();
        int longLen = @in.ReadVInt();
        scratchLongs.Longs = ArrayUtil.GrowNoCopy(scratchLongs.Longs, longLen);
        @in.ReadLongs(scratchLongs.Longs, 0, longLen);
        // make ghost bits clear for FixedBitSet.
        if (longLen < scratchLongs.Length)
        {
            Arrays.Fill(scratchLongs.Longs, longLen, scratchLongs.Longs.Length, 0);
        }

        scratchLongs.Length = longLen;
        FixedBitSet bitSet = new FixedBitSet(scratchLongs.Longs, longLen << 6);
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

    private void ReadBitSet(IndexInput @in, int count, int[] docIDs)
    {
        DocIdSetIterator iterator = ReadBitSetIterator(@in, count);
        int docId, pos = 0;
        while ((docId = iterator.NextDoc()) != DocIdSetIterator.NoMoreDocs)
        {
            docIDs[pos++] = docId;
        }

        if (Asserts.Enabled && !(pos == count))
            throw new InvalidOperationException("pos: " + pos + ", count: " + count);
    }

    private static void ReadDelta16(IndexInput @in, int count, int[] docIds)
    {
        int min = @in.ReadVInt();
        int half = count >> 1;
        @in.ReadInts(docIds, 0, half);
        if (count == BKDConfig.DefaultMaxPointsInLeafNode)
        {
            // Same format, but enabling the JVM to specialize the decoding logic for the default number
            // of points per node proved to help on benchmarks
            Decode16(docIds, BKDConfig.DefaultMaxPointsInLeafNode / 2, min);
        }
        else
        {
            Decode16(docIds, half, min);
        }

        // read the remaining doc if count is odd.
        for (int i = half << 1; i < count; i++)
        {
            docIds[i] = ShortUtils.ToUnsignedInt(@in.ReadShort()) + min;
        }
    }

    private static void Decode16(int[] docIDs, int half, int min)
    {
        for (int i = 0; i < half; ++i)
        {
            int l = docIDs[i];
            docIDs[i] = (l >>> 16) + min;
            docIDs[i + half] = (l & 0xFFFF) + min;
        }
    }

    private static int FloorToMultipleOf16(int n)
    {
        if (Asserts.Enabled && !(n >= 0))
            throw new InvalidOperationException("n>=0");
        return unchecked((int)(n & 0xFFFFFFF0));
    }

    private void ReadInts21(IndexInput @in, int count, int[] docIDs)
    {
        int oneThird = FloorToMultipleOf16(count / 3);
        int numInts = oneThird << 1;
        @in.ReadInts(scratch, 0, numInts);
        if (count == BKDConfig.DefaultMaxPointsInLeafNode)
        {
            // Same format, but enabling the JVM to specialize the decoding logic for the default number
            // of points per node proved to help on benchmarks
            Decode21(docIDs, scratch, FloorToMultipleOf16(BKDConfig.DefaultMaxPointsInLeafNode / 3), FloorToMultipleOf16(BKDConfig.DefaultMaxPointsInLeafNode / 3) * 2);
        }
        else
        {
            Decode21(docIDs, scratch, oneThird, numInts);
        }

        int i = oneThird * 3;
        for (; i < count - 2; i += 3)
        {
            long l = @in.ReadLong();
            docIDs[i] = (int)(l & 0x1FFFFFL);
            docIDs[i + 1] = (int)((l >>> 21) & 0x1FFFFFL);
            docIDs[i + 2] = (int)(l >>> 42);
        }

        for (; i < count; ++i)
        {
            docIDs[i] = (@in.ReadShort() & 0xFFFF) | (@in.ReadByte() & 0xFF) << 16;
        }
    }

    private static void Decode21(int[] docIds, int[] scratch, int oneThird, int numInts)
    {
        // Java's compiler vectorizes these loops.
        int upTo = 0;
        for (; upTo <= numInts - Vector<int>.Count; upTo += Vector<int>.Count)
        {
            (new Vector<int>(scratch, upTo) >>> 11).CopyTo(docIds, upTo);
        }

        for (int i = upTo; i < numInts; ++i)
        {
            docIds[i] = scratch[i] >>> 11;
        }

        Vector<int> mask = new Vector<int>(0x7FF);
        for (upTo = 0; upTo <= oneThird - Vector<int>.Count; upTo += Vector<int>.Count)
        {
            (new Vector<int>(scratch, upTo) & mask | (new Vector<int>(scratch, upTo + oneThird) & mask) << 11).CopyTo(docIds, upTo + numInts);
        }

        for (int i = upTo; i < oneThird; i++)
        {
            docIds[i + numInts] = (scratch[i] & 0x7FF) | ((scratch[i + oneThird] & 0x7FF) << 11);
        }
    }

    private void ReadInts24(IndexInput @in, int count, int[] docIDs)
    {
        int quarter = count >> 2;
        int numInts = quarter * 3;
        @in.ReadInts(scratch, 0, numInts);
        if (count == BKDConfig.DefaultMaxPointsInLeafNode)
        {
            // Same format, but enabling the JVM to specialize the decoding logic for the default number
            // of points per node proved to help on benchmarks
            if (Asserts.Enabled && !(FloorToMultipleOf16(quarter) == quarter))
                throw new InvalidOperationException("We are relying on the fact that quarter of BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE" + " is a multiple of 16 to vectorize the decoding loop," + " please check performance issue if you want to break this assumption.");
            Decode24(docIDs, scratch, BKDConfig.DefaultMaxPointsInLeafNode / 4, BKDConfig.DefaultMaxPointsInLeafNode / 4 * 3);
        }
        else
        {
            Decode24(docIDs, scratch, quarter, numInts);
        }

        // Now read the remaining 0, 1, 2 or 3 values
        for (int i = quarter << 2; i < count; ++i)
        {
            docIDs[i] = (@in.ReadShort() & 0xFFFF) | (@in.ReadByte() & 0xFF) << 16;
        }
    }

    private static void Decode24(int[] docIDs, int[] scratch, int quarter, int numInts)
    {
        // Java's compiler vectorizes these loops.
        int upTo = 0;
        for (; upTo <= numInts - Vector<int>.Count; upTo += Vector<int>.Count)
        {
            (new Vector<int>(scratch, upTo) >>> 8).CopyTo(docIDs, upTo);
        }

        for (int i = upTo; i < numInts; ++i)
        {
            docIDs[i] = scratch[i] >>> 8;
        }

        Vector<int> mask = new Vector<int>(0xFF);
        for (upTo = 0; upTo <= quarter - Vector<int>.Count; upTo += Vector<int>.Count)
        {
            Vector<int> low = new Vector<int>(scratch, upTo) & mask, middle = new Vector<int>(scratch, upTo + quarter) & mask, high = new Vector<int>(scratch, upTo + quarter * 2) & mask;
            (low | middle << 8 | high << 16).CopyTo(docIDs, upTo + numInts);
        }

        for (int i = upTo; i < quarter; i++)
        {
            docIDs[i + numInts] = (scratch[i] & 0xFF) | ((scratch[i + quarter] & 0xFF) << 8) | ((scratch[i + quarter * 2] & 0xFF) << 16);
        }
    }

    private static void ReadScalarInts24(IndexInput @in, int count, int[] docIDs)
    {
        int i;
        for (i = 0; i < count - 7; i += 8)
        {
            long l1 = @in.ReadLong();
            long l2 = @in.ReadLong();
            long l3 = @in.ReadLong();
            docIDs[i] = (int)(l1 >>> 40);
            docIDs[i + 1] = (int)(l1 >>> 16) & 0xffffff;
            docIDs[i + 2] = (int)(((l1 & 0xffff) << 8) | (l2 >>> 56));
            docIDs[i + 3] = (int)(l2 >>> 32) & 0xffffff;
            docIDs[i + 4] = (int)(l2 >>> 8) & 0xffffff;
            docIDs[i + 5] = (int)(((l2 & 0xff) << 16) | (l3 >>> 48));
            docIDs[i + 6] = (int)(l3 >>> 24) & 0xffffff;
            docIDs[i + 7] = (int)l3 & 0xffffff;
        }

        for (; i < count; ++i)
        {
            docIDs[i] = (int)((ShortUtils.ToUnsignedInt(@in.ReadShort()) << 8) | (uint)@in.ReadByte());
        }
    }

    private static void ReadInts32(IndexInput @in, int count, int[] docIDs)
    {
        @in.ReadInts(docIDs, 0, count);
    }

    /// <summary>
    /// Read <c>count</c> integers and feed the result directly to <see cref="Lucene.Index.PointValues.IntersectVisitor.Visit(int)"/>.
    /// </summary>
    internal void ReadInts(IndexInput @in, int count, PointValues.IntersectVisitor visitor, int[] buffer)
    {
        int bpv = @in.ReadByte();
        switch (bpv)
        {
            case ContinuousIds:
                ReadContinuousIds(@in, count, visitor);
                break;
            case BitsetIds:
                ReadBitSet(@in, count, visitor);
                break;
            case DeltaBpv16:
                ReadDelta16(@in, count, visitor);
                break;
            case Bpv21:
                ReadInts21(@in, count, visitor, buffer);
                break;
            case Bpv24:
                if (version < BKDWriter.VersionVectorizeBpv24AndIntroduceBpv21)
                {
                    ReadScalarInts24(@in, count, visitor);
                }
                else
                {
                    ReadInts24(@in, count, visitor, buffer);
                }

                break;
            case Bpv32:
                ReadInts32(@in, count, visitor);
                break;
            case LegacyDeltaVint:
                ReadLegacyDeltaVInts(@in, count, visitor);
                break;
            default:
                throw new IOException("Unsupported number of bits per value: " + bpv);
        }
    }

    private void ReadBitSet(IndexInput @in, int count, PointValues.IntersectVisitor visitor)
    {
        DocIdSetIterator bitSetIterator = ReadBitSetIterator(@in, count);
        visitor.Visit(bitSetIterator);
    }

    private static void ReadContinuousIds(IndexInput @in, int count, PointValues.IntersectVisitor visitor)
    {
        int start = @in.ReadVInt();
        visitor.Visit(DocIdSetIterator.Range(start, start + count));
    }

    private static void ReadLegacyDeltaVInts(IndexInput @in, int count, PointValues.IntersectVisitor visitor)
    {
        int doc = 0;
        for (int i = 0; i < count; i++)
        {
            doc += @in.ReadVInt();
            visitor.Visit(doc);
        }
    }

    private void ReadDelta16(IndexInput @in, int count, PointValues.IntersectVisitor visitor)
    {
        ReadDelta16(@in, count, scratch);
        scratchIntsRef.Ints = scratch;
        scratchIntsRef.Length = count;
        visitor.Visit(scratchIntsRef);
    }

    private void ReadInts21(IndexInput @in, int count, PointValues.IntersectVisitor visitor, int[] buffer)
    {
        ReadInts21(@in, count, buffer);
        scratchIntsRef.Ints = buffer;
        scratchIntsRef.Length = count;
        visitor.Visit(scratchIntsRef);
    }

    private void ReadInts24(IndexInput @in, int count, PointValues.IntersectVisitor visitor, int[] buffer)
    {
        ReadInts24(@in, count, buffer);
        scratchIntsRef.Ints = buffer;
        scratchIntsRef.Length = count;
        visitor.Visit(scratchIntsRef);
    }

    private void ReadScalarInts24(IndexInput @in, int count, PointValues.IntersectVisitor visitor)
    {
        ReadScalarInts24(@in, count, scratch);
        scratchIntsRef.Ints = scratch;
        scratchIntsRef.Length = count;
        visitor.Visit(scratchIntsRef);
    }

    private void ReadInts32(IndexInput @in, int count, PointValues.IntersectVisitor visitor)
    {
        @in.ReadInts(scratch, 0, count);
        scratchIntsRef.Ints = scratch;
        scratchIntsRef.Length = count;
        visitor.Visit(scratchIntsRef);
    }
}
