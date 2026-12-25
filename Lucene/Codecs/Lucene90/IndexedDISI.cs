using System.Globalization;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Codecs.Lucene90;

/// <summary>
/// <para>
/// Disk-based implementation of a <see cref="DocIdSetIterator"/> which can return the index of the current
/// document, i.e. the ordinal of the current document among the list of documents that this iterator
/// can return. This is useful to implement sparse doc values by only having to encode values for
/// documents that actually have a value.
/// </para>
/// <para>
/// Implementation-wise, this <see cref="DocIdSetIterator"/> is inspired of <see cref="RoaringDocIdSet">roaring bitmaps</see> and encodes ranges of <c>65536</c> documents independently and picks between 3
/// encodings depending on the density of the range:
/// </para>
/// <list type="bullet">
/// <item><description><c>ALL</c> if the range contains 65536 documents exactly,</description></item>
/// <item><description><c>DENSE</c> if the range contains 4096 documents or more; in that case documents are
///       stored in a bit set,</description></item>
/// <item><description><c>SPARSE</c> otherwise, and the lower 16 bits of the doc IDs are stored in a short.</description></item>
/// </list>
/// <para>
/// Only ranges that contain at least one value are encoded.
/// </para>
/// <para>
/// This implementation uses 6 bytes per document in the worst-case, which happens in the case
/// that all ranges contain exactly one document.
/// </para>
/// <para>
/// To avoid O(n) lookup time complexity, with n being the number of documents, two lookup tables
/// are used: A lookup table for block offset and index, and a rank structure for DENSE block index
/// lookups.
/// </para>
/// <para>
/// The lookup table is an array of <c>int</c>-pairs, with a pair for each block. It allows for
/// direct jumping to the block, as opposed to iteration from the current position and forward one
/// block at a time.
/// </para>
/// <para>
/// Each int-pair entry consists of 2 logical parts:
/// </para>
/// <para>
/// The first 32 bit int holds the index (number of set bits in the blocks) up to just before the
/// wanted block. The maximum number of set bits is the maximum number of documents, which is less
/// than 2^31.
/// </para>
/// <para>
/// The next int holds the offset in bytes into the underlying slice. As there is a maximum of
/// 2^16 blocks, it follows that the maximum size of any block must not exceed 2^15 bytes to avoid
/// overflow (2^16 bytes if the int is treated as unsigned). This is currently the case, with the
/// largest block being DENSE and using 2^13 + 36 bytes.
/// </para>
/// <para>
/// The cache overhead is numDocs/1024 bytes.
/// </para>
/// <para>
/// Note: There are 4 types of blocks: ALL, DENSE, SPARSE and non-existing (0 set bits). In the
/// case of non-existing blocks, the entry in the lookup table has index equal to the previous entry
/// and offset equal to the next non-empty block.
/// </para>
/// <para>
/// The block lookup table is stored at the end of the total block structure.
/// </para>
/// <para>
/// The rank structure for DENSE blocks is an array of byte-pairs with an entry for each sub-block
/// (default 512 bits) out of the 65536 bits in the outer DENSE block.
/// </para>
/// <para>
/// Each rank-entry states the number of set bits within the block up to the bit before the bit
/// positioned at the start of the sub-block. Note that that the rank entry of the first sub-block is
/// always 0 and that the last entry can at most be 65536-2 = 65634 and thus will always fit into an
/// byte-pair of 16 bits.
/// </para>
/// <para>
/// The rank structure for a given DENSE block is stored at the beginning of the DENSE block. This
/// ensures locality and keeps logistics simple.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class IndexedDISI : AbstractDocIdSetIterator
{
    internal static readonly int BLOCK_SIZE = 65536; // The number of docIDs that a single block represents
    // 1024
    private static readonly int DENSE_BLOCK_LONGS = BLOCK_SIZE / (sizeof(long) * 8);
    // Every 512 docIDs / 8 longs
    public static readonly byte DEFAULT_DENSE_RANK_POWER = 9;
    internal static readonly int MAX_ARRAY_LENGTH = (1 << 12) - 1;
    private static void Flush(int block, FixedBitSet buffer, int cardinality, byte denseRankPower, IndexOutput @out)
    {
        if (Asserts.Enabled && !(block >= 0 && block < BLOCK_SIZE))
            throw new InvalidOperationException("block>=0&&block<BLOCK_SIZE");
        @out.WriteShort((short)block);
        if (Asserts.Enabled && !(cardinality > 0 && cardinality <= BLOCK_SIZE))
            throw new InvalidOperationException("cardinality>0&&cardinality<=BLOCK_SIZE");
        @out.WriteShort((short)(cardinality - 1));
        if (cardinality > MAX_ARRAY_LENGTH)
        {
            if (cardinality != BLOCK_SIZE)
            {
                // all docs are set
                if (denseRankPower != 255)
                {
                    byte[] rank = CreateRank(buffer, denseRankPower);
                    @out.WriteBytes(rank, rank.Length);
                }

                foreach (long word in buffer.GetBits())
                {
                    @out.WriteLong(word);
                }
            }
        }
        else
        {
            BitSetIterator it = new BitSetIterator(buffer, cardinality);
            for (int doc = it.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = it.NextDoc())
            {
                @out.WriteShort((short)doc);
            }
        }
    }

    // Creates a DENSE rank-entry (the number of set bits up to a given point) for the buffer.
    // One rank-entry for every {@code 2^denseRankPower} bits, with each rank-entry using 2 bytes.
    // Represented as a byte[] for fast flushing and mirroring of the retrieval representation.
    private static byte[] CreateRank(FixedBitSet buffer, byte denseRankPower)
    {
        int longsPerRank = 1 << (denseRankPower - 6);
        int rankMark = longsPerRank - 1;
        // 6 for the long (2^6) + 1 for 2 bytes/entry
        int rankIndexShift = denseRankPower - 7;
        byte[] rank = new byte[DENSE_BLOCK_LONGS >> rankIndexShift];
        long[] bits = buffer.GetBits();
        int bitCount = 0;
        for (int word = 0; word < DENSE_BLOCK_LONGS; word++)
        {
            if ((word & rankMark) == 0)
            {
                // Every longsPerRank longs
                rank[word >> rankIndexShift] = (byte)(bitCount >> 8);
                rank[(word >> rankIndexShift) + 1] = (byte)(bitCount & 0xFF);
            }

            bitCount += LongUtils.BitCount(bits[word]);
        }

        return rank;
    }

    /// <summary>
    /// Writes the docIDs from it to out, in logical blocks, one for each 65536 docIDs in monotonically
    /// increasing gap-less order. DENSE blocks uses <see cref="DEFAULT_DENSE_RANK_POWER"/> of 9 (every 512
    /// docIDs / 8 longs). The caller must keep track of the number of jump-table entries (returned by
    /// this method) as well as the denseRankPower (9 for this method) and provide them when
    /// constructing an IndexedDISI for reading.
    /// </summary>
    /// <param name="it">the document IDs.</param>
    /// <param name="out">destination for the blocks.</param>
    /// <returns>the number of jump-table entries following the blocks, -1 for no entries. This should
    ///     be stored in meta and used when creating an instance of IndexedDISI.</returns>
    /// <exception cref="IOException">if there was an error writing to out.</exception>
    internal static short WriteBitSet(DocIdSetIterator it, IndexOutput @out)
    {
        return WriteBitSet(it, @out, DEFAULT_DENSE_RANK_POWER);
    }

    /// <summary>
    /// Writes the docIDs from it to out, in logical blocks, one for each 65536 docIDs in monotonically
    /// increasing gap-less order. The caller must keep track of the number of jump-table entries
    /// (returned by this method) as well as the denseRankPower and provide them when constructing an
    /// IndexedDISI for reading.
    /// </summary>
    /// <param name="it">the document IDs.</param>
    /// <param name="out">destination for the blocks.</param>
    /// <param name="denseRankPower">for <see cref="Method.DENSE"/> blocks, a rank will be written every <c>2^denseRankPower</c> docIDs. Values &lt; 7 (every 128 docIDs) or &gt; 15 (every 32768 docIDs)
    ///     disables DENSE rank. Recommended values are 8-12: Every 256-4096 docIDs or 4-64 longs.
    ///     <see cref="DEFAULT_DENSE_RANK_POWER"/> is 9: Every 512 docIDs. This should be stored in meta and
    ///     used when creating an instance of IndexedDISI.</param>
    /// <returns>the number of jump-table entries following the blocks, -1 for no entries. This should
    ///     be stored in meta and used when creating an instance of IndexedDISI.</returns>
    /// <exception cref="IOException">if there was an error writing to out.</exception>
    public static short WriteBitSet(DocIdSetIterator it, IndexOutput @out, byte denseRankPower)
    {
        // All jumps are relative to the origo
        long origo = @out.GetFilePointer();
        if ((denseRankPower < 7 || denseRankPower > 15) && denseRankPower != 255)
        {
            throw new ArgumentException("Acceptable values for denseRankPower are 7-15 (every 128-32768 docIDs). " + "The provided power was " + denseRankPower + " (every " + (int)Math.Pow(2, denseRankPower) + " docIDs)");
        }

        int totalCardinality = 0;
        int blockCardinality = 0;
        FixedBitSet buffer = new FixedBitSet(1 << 16);
        int[] jumps = new int[ArrayUtil.Oversize(1, sizeof(int) * 2)];
        int lastBlock = 0;
        for (int doc = it.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = it.DocID())
        {
            int block = doc >>> 16;
            int upTo = (int)Math.Min(int.MaxValue, (doc | 0xFFFF) + 1L);
            it.IntoBitSet(upTo, buffer, unchecked((int)(doc & 0xFFFF0000)));
            blockCardinality = buffer.Cardinality();
            jumps = AddJumps(jumps, @out.GetFilePointer() - origo, totalCardinality, lastBlock, block + 1);
            lastBlock = block + 1;
            // Flush block
            Flush(block, buffer, blockCardinality, denseRankPower, @out);
            // Reset for next block
            buffer.Clear();
            totalCardinality += blockCardinality;
        }

        // There will always be at least 1 block (NO_MORE_DOCS)
        // Last entry is a SPARSE with blockIndex == 32767 and the single entry 65535, which becomes the
        // docID NO_MORE_DOCS
        // To avoid creating 65K jump-table entries, only a single entry is created pointing to the
        // offset of the NO_MORE_DOCS block, with the jumpBlockIndex set to the logical EMPTY block
        // after all real blocks.
        jumps = AddJumps(jumps, @out.GetFilePointer() - origo, totalCardinality, lastBlock, lastBlock + 1);
        buffer.Set(DocIdSetIterator.NO_MORE_DOCS & 0xFFFF);
        Flush(DocIdSetIterator.NO_MORE_DOCS >>> 16, buffer, 1, denseRankPower, @out);
        // offset+index jump-table stored at the end
        return FlushBlockJumps(jumps, lastBlock + 1, @out);
    }

    // Adds entries to the offset & index jump-table for blocks
    private static int[] AddJumps(int[] jumps, long offset, int index, int startBlock, int endBlock)
    {
        if (Asserts.Enabled && !(offset < int.MaxValue))
            throw new InvalidOperationException("Logically the offset should not exceed 2^30 but was >= int.MaxValue");
        jumps = ArrayUtil.Grow(jumps, (endBlock + 1) * 2);
        for (int b = startBlock; b < endBlock; b++)
        {
            jumps[b * 2] = index;
            jumps[b * 2 + 1] = (int)offset;
        }

        return jumps;
    }

    // Flushes the offset & index jump-table for blocks. This should be the last data written to out
    // This method returns the blockCount for the blocks reachable for the jump_table or -1 for no
    // jump-table
    private static short FlushBlockJumps(int[] jumps, int blockCount, IndexOutput @out)
    {
        if (blockCount == 2)
        {
            // Jumps with a single real entry + NO_MORE_DOCS is just wasted space so we ignore
            // that
            blockCount = 0;
        }

        for (int i = 0; i < blockCount; i++)
        {
            // index
            @out.WriteInt(jumps[i * 2]);
            // offset
            @out.WriteInt(jumps[i * 2 + 1]);
        }

        // As there are at most 32k blocks, the count is a short
        // The jumpTableOffset will be at lastPos - (blockCount * sizeof(long) )
        return (short)blockCount;
    }

    // Members are pkg-private to avoid synthetic accessors when accessed from the `Method` enum
    /// <summary>
    /// The slice that stores the <see cref="DocIdSetIterator"/>.
    /// </summary>
    internal readonly IndexInput slice;
    internal readonly int jumpTableEntryCount;
    internal readonly byte denseRankPower;
    // Skip blocks of 64K bits
    internal readonly IRandomAccessInput jumpTable;
    internal readonly byte[] denseRankTable;
    internal readonly long cost;
    /// <summary>
    /// This constructor always creates a new blockSlice and a new jumpTable from in, to ensure that
    /// operations are independent from the caller. See <see cref="IndexedDISI"/> for re-use of blockSlice and jumpTable.
    /// </summary>
    /// <param name="in">backing data.</param>
    /// <param name="offset">starting offset for blocks in the backing data.</param>
    /// <param name="length">the number of bytes holding blocks and jump-table in the backing data.</param>
    /// <param name="jumpTableEntryCount">the number of blocks covered by the jump-table. This must match the
    ///     number returned by <see cref="WriteBitSet(DocIdSetIterator, IndexOutput, byte)"/>.</param>
    /// <param name="denseRankPower">the number of docIDs covered by each rank entry in DENSE blocks,
    ///     expressed as <c>2^denseRankPower</c>. This must match the power given in <see cref="WriteBitSet(DocIdSetIterator, IndexOutput, byte)"/></param>
    /// <param name="cost">normally the number of logical docIDs.</param>
    public IndexedDISI(IndexInput @in, long offset, long length, int jumpTableEntryCount, byte denseRankPower, long cost) : this(CreateBlockSlice(@in, "docs", offset, length, jumpTableEntryCount), CreateJumpTable(@in, offset, length, jumpTableEntryCount), jumpTableEntryCount, denseRankPower, cost)
    {
    }

    /// <summary>
    /// This constructor allows to pass the slice and jumpTable directly in case it helps reuse. see
    /// eg. Lucene80 norms producer's merge instance.
    /// </summary>
    /// <param name="blockSlice">data blocks, normally created by <see cref="CreateBlockSlice"/>.</param>
    /// <param name="jumpTable">table holding jump-data for block-skips, normally created by <see cref="CreateJumpTable"/>.</param>
    /// <param name="jumpTableEntryCount">the number of blocks covered by the jump-table. This must match the
    ///     number returned by <see cref="WriteBitSet(DocIdSetIterator, IndexOutput, byte)"/>.</param>
    /// <param name="denseRankPower">the number of docIDs covered by each rank entry in DENSE blocks,
    ///     expressed as <c>2^denseRankPower</c>. This must match the power given in <see cref="WriteBitSet(DocIdSetIterator, IndexOutput, byte)"/></param>
    /// <param name="cost">normally the number of logical docIDs.</param>
    internal IndexedDISI(IndexInput blockSlice, IRandomAccessInput jumpTable, int jumpTableEntryCount, byte denseRankPower, long cost)
    {
        if ((denseRankPower < 7 || denseRankPower > 15) && denseRankPower != 255)
        {
            throw new ArgumentException("Acceptable values for denseRankPower are 7-15 (every 128-32768 docIDs). " + "The provided power was " + denseRankPower + " (every " + (int)Math.Pow(2, denseRankPower) + " docIDs). ");
        }

        this.slice = blockSlice;
        this.jumpTable = jumpTable;
        // Prefetch the first pages of data. Following pages are expected to get prefetched through
        // read-ahead.
        if (slice.Length() > 0)
        {
            slice.Prefetch(0, 1);
        }

        if (jumpTable != null && jumpTable.Length() > 0)
        {
            jumpTable.Prefetch(0, 1);
        }

        this.jumpTableEntryCount = jumpTableEntryCount;
        this.denseRankPower = denseRankPower;
        int rankIndexShift = denseRankPower - 7;
        this.denseRankTable = denseRankPower == 255 ? null : new byte[DENSE_BLOCK_LONGS >> rankIndexShift];
        this.cost = cost;
    }

    /// <summary>
    /// Helper method for using <see cref="IndexedDISI"/>.
    /// Creates a disiSlice for the IndexedDISI data blocks, without the jump-table.
    /// </summary>
    /// <param name="slice">backing data, holding both blocks and jump-table.</param>
    /// <param name="sliceDescription">human readable slice designation.</param>
    /// <param name="offset">relative to the backing data.</param>
    /// <param name="length">full length of the IndexedDISI, including blocks and jump-table data.</param>
    /// <param name="jumpTableEntryCount">the number of blocks covered by the jump-table.</param>
    /// <returns>a jumpTable containing the block jump-data or null if no such table exists.</returns>
    /// <exception cref="IOException">if a RandomAccessInput could not be created from slice.</exception>
    public static IndexInput CreateBlockSlice(IndexInput slice, string sliceDescription, long offset, long length, int jumpTableEntryCount)
    {
        long jumpTableBytes = jumpTableEntryCount < 0 ? 0 : jumpTableEntryCount * sizeof(int) * 2;
        return slice.Slice(sliceDescription, offset, length - jumpTableBytes);
    }

    /// <summary>
    /// Helper method for using <see cref="IndexedDISI"/>.
    /// Creates a RandomAccessInput covering only the jump-table data or null.
    /// </summary>
    /// <param name="slice">backing data, holding both blocks and jump-table.</param>
    /// <param name="offset">relative to the backing data.</param>
    /// <param name="length">full length of the IndexedDISI, including blocks and jump-table data.</param>
    /// <param name="jumpTableEntryCount">the number of blocks covered by the jump-table.</param>
    /// <returns>a jumpTable containing the block jump-data or null if no such table exists.</returns>
    /// <exception cref="IOException">if a RandomAccessInput could not be created from slice.</exception>
    public static IRandomAccessInput CreateJumpTable(IndexInput slice, long offset, long length, int jumpTableEntryCount)
    {
        if (jumpTableEntryCount <= 0)
        {
            return null;
        }
        else
        {
            int jumpTableBytes = jumpTableEntryCount * sizeof(int) * 2;
            return slice.RandomAccessSlice(offset + length - jumpTableBytes, jumpTableBytes);
        }
    }

    internal int block = -1;
    internal long blockEnd;
    // Only used for DENSE blocks
    internal long denseBitmapOffset = -1;
    internal int nextBlockIndex = -1;
    internal Method method;
    internal int index = -1;
    // SPARSE variables
    internal bool exists;
    internal int nextExistDocInBlock = -1;
    // DENSE variables
    internal long word;
    internal int wordIndex = -1;
    // number of one bits encountered so far, including those of `word`
    internal int numberOfOnes;
    // Used with rank for jumps inside of DENSE as they are absolute instead of relative
    internal int denseOrigoIndex;
    internal FixedBitSet bitSet;
    // ALL variables
    internal int gap;
    /// <summary>
    /// Returns an iterator that delegates to the IndexedDISI. Advancing this iterator will advance the
    /// underlying IndexedDISI, and vice-versa.
    /// </summary>
    public static KnnVectorValues.DocIndexIterator AsDocIndexIterator(IndexedDISI disi)
    {
        // can we replace with fromDISI?
        return new AnonymousDocIndexIterator(disi);
    }

    private sealed class AnonymousDocIndexIterator : KnnVectorValues.DocIndexIterator
    {
        public override int DocID()
        {
            return disi.DocID();
        }

        public override int Index()
        {
            return disi.Index();
        }

        public override int NextDoc()
        {
            return disi.NextDoc();
        }

        public override int Advance(int target)
        {
            return disi.Advance(target);
        }

        public override long Cost()
        {
            return disi.Cost();
        }

        private readonly IndexedDISI disi;
        public AnonymousDocIndexIterator(IndexedDISI disi)
        {
            this.disi = disi;
        }
    }

    public override int Advance(int target)
    {
        int targetBlock = (int)(target & 0xFFFF0000);
        if (block < targetBlock)
        {
            AdvanceBlock(targetBlock);
        }

        if (block == targetBlock)
        {
            if (method.AdvanceWithinBlock(this, target))
            {
                return doc;
            }

            ReadBlockHeader();
        }

        bool found = method.AdvanceWithinBlock(this, block);
        if (Asserts.Enabled && !found)
            throw new InvalidOperationException("found");
        return doc;
    }

    public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
    {
        if (Asserts.Enabled && !(doc >= offset))
            throw new InvalidOperationException("offset=" + offset + " doc=" + doc);
        while (doc < upTo && method.IntoBitSetWithinBlock(this, upTo, bitSet, offset) == false)
        {
            ReadBlockHeader();
            bool found = method.AdvanceWithinBlock(this, block);
            if (Asserts.Enabled && !found)
                throw new InvalidOperationException("found");
        }
    }

    public bool AdvanceExact(int target)
    {
        int targetBlock = (int)(target & 0xFFFF0000);
        if (block < targetBlock)
        {
            AdvanceBlock(targetBlock);
        }

        bool found = block == targetBlock && method.AdvanceExactWithinBlock(this, target);
        this.doc = target;
        return found;
    }

    private void AdvanceBlock(int targetBlock)
    {
        int blockIndex = targetBlock >> 16;
        // If the destination block is 2 blocks or more ahead, we use the jump-table.
        if (jumpTable != null && blockIndex >= (block >> 16) + 2)
        {
            // If the jumpTableEntryCount is exceeded, there are no further bits. Last entry is always
            // NO_MORE_DOCS
            int inRangeBlockIndex = blockIndex < jumpTableEntryCount ? blockIndex : jumpTableEntryCount - 1;
            int index = jumpTable.ReadInt(inRangeBlockIndex * (long)sizeof(int) * 2);
            int offset = jumpTable.ReadInt(inRangeBlockIndex * (long)sizeof(int) * 2 + sizeof(int));
            // -1 to compensate for the always-added 1 in readBlockHeader
            this.nextBlockIndex = index - 1;
            slice.Seek(offset);
            ReadBlockHeader();
            return;
        }

        // Fallback to iteration of blocks
        do
        {
            slice.Seek(blockEnd);
            ReadBlockHeader();
        }
        while (block < targetBlock);
    }

    private void ReadBlockHeader()
    {
        block = ShortUtils.ToUnsignedInt(slice.ReadShort()) << 16;
        if (Asserts.Enabled && !(block >= 0))
            throw new InvalidOperationException("block>=0");
        int numValues = 1 + ShortUtils.ToUnsignedInt(slice.ReadShort());
        index = nextBlockIndex;
        nextBlockIndex = index + numValues;
        if (numValues <= MAX_ARRAY_LENGTH)
        {
            method = Method.SPARSE;
            blockEnd = slice.GetFilePointer() + (numValues << 1);
            nextExistDocInBlock = -1;
        }
        else if (numValues == BLOCK_SIZE)
        {
            method = Method.ALL;
            blockEnd = slice.GetFilePointer();
            gap = block - index - 1;
        }
        else
        {
            method = Method.DENSE;
            denseBitmapOffset = slice.GetFilePointer() + (denseRankTable == null ? 0 : denseRankTable.Length);
            blockEnd = denseBitmapOffset + (1 << 13);
            // Performance consideration: All rank (default 128 * 16 bits) are loaded up front. This
            // should be fast with the
            // reusable byte[] buffer, but it is still wasted if the DENSE block is iterated in small
            // steps.
            // If this results in too great a performance regression, a heuristic strategy might work
            // where the rank data
            // are loaded on first in-block advance, if said advance is > X docIDs. The hope being that a
            // small first
            // advance means that subsequent advances will be small too.
            // Another alternative is to maintain an extra slice for DENSE rank, but IndexedDISI is
            // already slice-heavy.
            if (denseRankPower != 255)
            {
                slice.ReadBytes(denseRankTable, 0, denseRankTable.Length);
            }

            wordIndex = -1;
            numberOfOnes = index + 1;
            denseOrigoIndex = numberOfOnes;
        }
    }

    public override int NextDoc()
    {
        return Advance(doc + 1);
    }

    public int Index()
    {
        return index;
    }

    public override long Cost()
    {
        return cost;
    }

    public override int DocIDRunEnd()
    {
        return method.DocIDRunEnd(this);
    }

    internal enum Method
    {
        // SPARSE {
        //
        //     @Override
        //     boolean advanceWithinBlock(IndexedDISI disi, int target) throws IOException {
        //         final int targetInBlock = target & 0xFFFF;
        //         // TODO: binary search
        //         for (; disi.index < disi.nextBlockIndex; ) {
        //             int doc = Short.toUnsignedInt(disi.slice.readShort());
        //             disi.index++;
        //             if (doc >= targetInBlock) {
        //                 disi.doc = disi.block | doc;
        //                 disi.exists = true;
        //                 disi.nextExistDocInBlock = doc;
        //                 return true;
        //             }
        //         }
        //         return false;
        //     }
        //
        //     @Override
        //     boolean advanceExactWithinBlock(IndexedDISI disi, int target) throws IOException {
        //         final int targetInBlock = target & 0xFFFF;
        //         // TODO: binary search
        //         if (disi.nextExistDocInBlock > targetInBlock) {
        //             assert !disi.exists;
        //             return false;
        //         }
        //         if (target == disi.doc) {
        //             return disi.exists;
        //         }
        //         for (; disi.index < disi.nextBlockIndex; ) {
        //             int doc = Short.toUnsignedInt(disi.slice.readShort());
        //             disi.index++;
        //             if (doc >= targetInBlock) {
        //                 disi.nextExistDocInBlock = doc;
        //                 if (doc != targetInBlock) {
        //                     disi.index--;
        //                     disi.slice.seek(disi.slice.getFilePointer() - sizeof(short));
        //                     break;
        //                 }
        //                 disi.exists = true;
        //                 return true;
        //             }
        //         }
        //         disi.exists = false;
        //         return false;
        //     }
        //
        // }
        //
        SPARSE,
        // DENSE {
        //
        //     @Override
        //     boolean advanceWithinBlock(IndexedDISI disi, int target) throws IOException {
        //         final int targetInBlock = target & 0xFFFF;
        //         final int targetWordIndex = targetInBlock >>> 6;
        //         // If possible, skip ahead using the rank cache
        //         // If the distance between the current position and the target is < rank-longs
        //         // there is no sense in using rank
        //         if (disi.denseRankPower != -1 && targetWordIndex - disi.wordIndex >= (1 << (disi.denseRankPower - 6))) {
        //             rankSkip(disi, targetInBlock);
        //         }
        //         for (int i = disi.wordIndex + 1; i <= targetWordIndex; ++i) {
        //             disi.word = disi.slice.readLong();
        //             disi.numberOfOnes += Long.bitCount(disi.word);
        //         }
        //         disi.wordIndex = targetWordIndex;
        //         long leftBits = disi.word >>> target;
        //         if (leftBits != 0L) {
        //             disi.doc = target + Long.numberOfTrailingZeros(leftBits);
        //             disi.index = disi.numberOfOnes - Long.bitCount(leftBits);
        //             return true;
        //         }
        //         // There were no set bits at the wanted position. Move forward until one is reached
        //         while (++disi.wordIndex < 1024) {
        //             // This could use the rank cache to skip empty spaces >= 512 bits, but it seems
        //             // unrealistic
        //             // that such blocks would be DENSE
        //             disi.word = disi.slice.readLong();
        //             if (disi.word != 0) {
        //                 disi.index = disi.numberOfOnes;
        //                 disi.numberOfOnes += Long.bitCount(disi.word);
        //                 disi.doc = disi.block | (disi.wordIndex << 6) | Long.numberOfTrailingZeros(disi.word);
        //                 return true;
        //             }
        //         }
        //         // No set bits in the block at or after the wanted position.
        //         return false;
        //     }
        //
        //     @Override
        //     boolean advanceExactWithinBlock(IndexedDISI disi, int target) throws IOException {
        //         final int targetInBlock = target & 0xFFFF;
        //         final int targetWordIndex = targetInBlock >>> 6;
        //         // If possible, skip ahead using the rank cache
        //         // If the distance between the current position and the target is < rank-longs
        //         // there is no sense in using rank
        //         if (disi.denseRankPower != -1 && targetWordIndex - disi.wordIndex >= (1 << (disi.denseRankPower - 6))) {
        //             rankSkip(disi, targetInBlock);
        //         }
        //         for (int i = disi.wordIndex + 1; i <= targetWordIndex; ++i) {
        //             disi.word = disi.slice.readLong();
        //             disi.numberOfOnes += Long.bitCount(disi.word);
        //         }
        //         disi.wordIndex = targetWordIndex;
        //         long leftBits = disi.word >>> target;
        //         disi.index = disi.numberOfOnes - Long.bitCount(leftBits);
        //         return (leftBits & 1L) != 0;
        //     }
        //
        // }
        //
        DENSE,
        // ALL {
        //
        //     @Override
        //     boolean advanceWithinBlock(IndexedDISI disi, int target) {
        //         disi.doc = target;
        //         disi.index = target - disi.gap;
        //         return true;
        //     }
        //
        //     @Override
        //     boolean advanceExactWithinBlock(IndexedDISI disi, int target) {
        //         disi.index = target - disi.gap;
        //         return true;
        //     }
        //
        //
        // }
        //
        ALL
        // --------------------
        // TODO enum body members
        // --------------------
    }

    /// <summary>
    /// If the distance between the current position and the target is > 8 words, the rank cache will
    /// be used to guarantee a worst-case of 1 rank-lookup and 7 word-read-and-count-bits operations.
    /// Note: This does not guarantee a skip up to target, only up to nearest rank boundary. It is the
    /// responsibility of the caller to iterate further to reach target.
    /// </summary>
    /// <param name = "disi">standard DISI.</param>
    /// <param name = "targetInBlock">lower 16 bits of the target</param>
    /// <exception cref = "IOException">if a DISI seek failed.</exception>
    internal static void RankSkip(IndexedDISI disi, int targetInBlock)
    {
        if (Asserts.Enabled && !(disi.denseRankPower >= 0))
            throw new InvalidOperationException(Convert.ToString(disi.denseRankPower, CultureInfo.InvariantCulture));
        // Resolve the rank as close to targetInBlock as possible (maximum distance is 8 longs)
        // Note: rankOrigoOffset is tracked on block open, so it is absolute (e.g. don't add origo)
        int rankIndex = targetInBlock >> disi.denseRankPower; // Default is 9 (8 longs: 2^3 * 2^6 = 512 docIDs)
        int rank = (disi.denseRankTable[rankIndex << 1] & 0xFF) << 8 | (disi.denseRankTable[(rankIndex << 1) + 1] & 0xFF);
        // Position the counting logic just after the rank point
        int rankAlignedWordIndex = rankIndex << disi.denseRankPower >> 6;
        disi.slice.Seek(disi.denseBitmapOffset + rankAlignedWordIndex * (long)sizeof(long));
        long rankWord = disi.slice.ReadLong();
        int denseNOO = rank + LongUtils.BitCount(rankWord);
        disi.wordIndex = rankAlignedWordIndex;
        disi.word = rankWord;
        disi.numberOfOnes = disi.denseOrigoIndex + denseNOO;
    }
}

internal static class MethodUitls
{
    public static bool AdvanceWithinBlock(this IndexedDISI.Method method, IndexedDISI disi, int target)
    {
        switch (method)
        {
            case IndexedDISI.Method.SPARSE:
                {
                    int targetInBlock = target & 0xFFFF;
                    // TODO: binary search
                    for (; disi.index < disi.nextBlockIndex;)
                    {
                        int doc = ShortUtils.ToUnsignedInt(disi.slice.ReadShort());
                        disi.index++;
                        if (doc >= targetInBlock)
                        {
                            disi.doc = disi.block | doc;
                            disi.exists = true;
                            disi.nextExistDocInBlock = doc;
                            return true;
                        }
                    }
                    return false;
                }
            case IndexedDISI.Method.DENSE:
                {
                    int targetInBlock = target & 0xFFFF;
                    int targetWordIndex = targetInBlock >>> 6;
                    // If possible, skip ahead using the rank cache
                    // If the distance between the current position and the target is < rank-longs
                    // there is no sense in using rank
                    if (disi.denseRankPower != 255 && targetWordIndex - disi.wordIndex >= (1 << (disi.denseRankPower - 6)))
                    {
                        IndexedDISI.RankSkip(disi, targetInBlock);
                    }
                    for (int i = disi.wordIndex + 1; i <= targetWordIndex; ++i)
                    {
                        disi.word = disi.slice.ReadLong();
                        disi.numberOfOnes += LongUtils.BitCount(disi.word);
                    }
                    disi.wordIndex = targetWordIndex;
                    long leftBits = disi.word >>> target;
                    if (leftBits != 0L)
                    {
                        disi.doc = target + LongUtils.NumberOfTrailingZeros(leftBits);
                        disi.index = disi.numberOfOnes - LongUtils.BitCount(leftBits);
                        return true;
                    }
                    // There were no set bits at the wanted position. Move forward until one is reached
                    while (++disi.wordIndex < 1024)
                    {
                        // This could use the rank cache to skip empty spaces >= 512 bits, but it seems
                        // unrealistic
                        // that such blocks would be DENSE
                        disi.word = disi.slice.ReadLong();
                        if (disi.word != 0)
                        {
                            disi.index = disi.numberOfOnes;
                            disi.numberOfOnes += LongUtils.BitCount(disi.word);
                            disi.doc = disi.block | (disi.wordIndex << 6) | LongUtils.NumberOfTrailingZeros(disi.word);
                            return true;
                        }
                    }
                    // No set bits in the block at or after the wanted position.
                    return false;
                }
            case IndexedDISI.Method.ALL:
                {
                    disi.doc = target;
                    disi.index = target - disi.gap;
                    return true;
                }
            default:
                throw new NotImplementedException();
        }
    }

    public static bool AdvanceExactWithinBlock(this IndexedDISI.Method method, IndexedDISI disi, int target)
    {
        switch (method)
        {
            case IndexedDISI.Method.SPARSE:
                {
                    int targetInBlock = target & 0xFFFF;
                    // TODO: binary search
                    if (disi.nextExistDocInBlock > targetInBlock)
                    {
                        //assert!disi.exists;
                        return false;
                    }
                    if (target == disi.doc)
                    {
                        return disi.exists;
                    }
                    for (; disi.index < disi.nextBlockIndex;)
                    {
                        int doc = ShortUtils.ToUnsignedInt(disi.slice.ReadShort());
                        disi.index++;
                        if (doc >= targetInBlock)
                        {
                            disi.nextExistDocInBlock = doc;
                            if (doc != targetInBlock)
                            {
                                disi.index--;
                                disi.slice.Seek(disi.slice.GetFilePointer() - sizeof(short));
                                break;
                            }
                            disi.exists = true;
                            return true;
                        }
                    }
                    disi.exists = false;
                    return false;
                }
            case IndexedDISI.Method.DENSE:
                {
                    int targetInBlock = target & 0xFFFF;
                    int targetWordIndex = targetInBlock >>> 6;
                    // If possible, skip ahead using the rank cache
                    // If the distance between the current position and the target is < rank-longs
                    // there is no sense in using rank
                    if (disi.denseRankPower != 255 && targetWordIndex - disi.wordIndex >= (1 << (disi.denseRankPower - 6)))
                    {
                        IndexedDISI.RankSkip(disi, targetInBlock);
                    }
                    for (int i = disi.wordIndex + 1; i <= targetWordIndex; ++i)
                    {
                        disi.word = disi.slice.ReadLong();
                        disi.numberOfOnes += LongUtils.BitCount(disi.word);
                    }
                    disi.wordIndex = targetWordIndex;
                    long leftBits = disi.word >>> target;
                    disi.index = disi.numberOfOnes - LongUtils.BitCount(leftBits);
                    return (leftBits & 1L) != 0;
                }
            case IndexedDISI.Method.ALL:
                {
                    disi.index = target - disi.gap;
                    return true;
                }
            default:
                throw new NotImplementedException();
        }
    }

    public static bool IntoBitSetWithinBlock(this IndexedDISI.Method method, IndexedDISI disi, int upTo, FixedBitSet bitSet, int offset)
    {
        switch (method)
        {
            case IndexedDISI.Method.SPARSE:
                {
                    bitSet.Set(disi.doc - offset);
                    for (; disi.index < disi.nextBlockIndex;)
                    {
                        int docInBlock = disi.slice.ReadShort() & 0xFFFF;
                        int doc = disi.block | docInBlock;
                        disi.index++;
                        if (doc >= upTo)
                        {
                            disi.doc = doc;
                            disi.exists = true;
                            disi.nextExistDocInBlock = docInBlock;
                            return true;
                        }
                        bitSet.Set(doc - offset);
                    }
                    return false;
                }
            case IndexedDISI.Method.DENSE:
                {
                    if (disi.bitSet == null)
                    {
                        disi.bitSet = new FixedBitSet(IndexedDISI.BLOCK_SIZE);
                    }
                    int destFrom = disi.doc - offset;
                    int destTo = MathUtil.UnsignedMin(upTo, offset + bitSet.Length());
                    int sourceFrom = disi.doc & 0xFFFF;
                    int sourceTo = Math.Min(destTo - disi.block, IndexedDISI.BLOCK_SIZE);
                    long fp = disi.slice.GetFilePointer();
                    // seek back a long to include current word (disi.word).
                    disi.slice.Seek(fp - sizeof(long));
                    int numWords = FixedBitSet.Bits2words(sourceTo) - disi.wordIndex;
                    disi.slice.ReadLongs(disi.bitSet.GetBits(), disi.wordIndex, numWords);
                    FixedBitSet.OrRange(disi.bitSet, sourceFrom, bitSet, destFrom, sourceTo - sourceFrom);
                    int blockEnd = disi.block | 0xFFFF;
                    if (destTo > blockEnd)
                    {
                        disi.slice.Seek(disi.blockEnd);
                        disi.index += disi.bitSet.Cardinality(sourceFrom, sourceTo);
                        return false;
                    }
                    else
                    {
                        disi.slice.Seek(fp);
                        bool found = method.AdvanceWithinBlock(disi, destTo);
                        if (found && disi.doc < upTo)
                        {
                            throw new InvalidOperationException("There are bits set in the source bitset that are not accounted for." + " doc=" + disi.doc + " upTo=" + upTo + " disi.block=" + disi.block);
                        }
                        return found;
                    }
                }
            case IndexedDISI.Method.ALL:
                {
                    int blockEnd = disi.block | 0xFFFF;
                    if (upTo <= blockEnd)
                    {
                        bitSet.Set(disi.doc - offset, upTo - offset);
                        method.AdvanceWithinBlock(disi, upTo);
                        return true;
                    }
                    else
                    {
                        bitSet.Set(disi.doc - offset, blockEnd - offset + 1);
                        return false;
                    }
                }
            default:
                throw new NotImplementedException();
        }
    }

    public static int DocIDRunEnd(this IndexedDISI.Method method, IndexedDISI disi)
    {
        switch (method)
        {
            case IndexedDISI.Method.SPARSE:
                {
                    return disi.doc + 1;
                }
            case IndexedDISI.Method.DENSE:
                {
                    if (disi.word == -1L)
                    {
                        return (disi.doc | 0x3F) + 1;
                    }
                    return disi.doc + 1;
                }
            case IndexedDISI.Method.ALL:
                {
                    return (disi.doc | 0xFFFF) + 1;
                }
            default:
                throw new NotImplementedException();
        }
    }
}
