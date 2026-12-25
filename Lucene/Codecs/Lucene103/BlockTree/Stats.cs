using System.Text;
using Lucene.Util;

namespace Lucene.Codecs.Lucene103.BlockTree;

/// <summary>
/// BlockTree statistics for a single field returned by <see cref="FieldReader.GetStats()"/>.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class Stats
{
    /// <summary>
    /// Byte size of the index.
    /// </summary>
    public long IndexNumBytes;
    /// <summary>
    /// Total number of terms in the field.
    /// </summary>
    public long TotalTermCount;
    /// <summary>
    /// Total number of bytes (sum of term lengths) across all terms in the field.
    /// </summary>
    public long TotalTermBytes;
    /// <summary>
    /// The number of normal (non-floor) blocks in the terms file.
    /// </summary>
    public int NonFloorBlockCount;
    /// <summary>
    /// The number of floor blocks (meta-blocks larger than the allowed <c>maxItemsPerBlock</c>) in
    /// the terms file.
    /// </summary>
    public int FloorBlockCount;
    /// <summary>
    /// The number of sub-blocks within the floor blocks.
    /// </summary>
    public int FloorSubBlockCount;
    /// <summary>
    /// The number of "internal" blocks (that have both terms and sub-blocks).
    /// </summary>
    public int MixedBlockCount;
    /// <summary>
    /// The number of "leaf" blocks (blocks that have only terms).
    /// </summary>
    public int TermsOnlyBlockCount;
    /// <summary>
    /// The number of "internal" blocks that do not contain terms (have only sub-blocks).
    /// </summary>
    public int SubBlocksOnlyBlockCount;
    /// <summary>
    /// Total number of blocks.
    /// </summary>
    public int TotalBlockCount;
    /// <summary>
    /// Number of blocks at each prefix depth.
    /// </summary>
    public int[] BlockCountByPrefixLen = new int[10];
    private int startBlockCount;
    private int endBlockCount;
    /// <summary>
    /// Total number of bytes used to store term suffixes.
    /// </summary>
    public long TotalBlockSuffixBytes;
    /// <summary>
    /// Number of times each compression method has been used. 0 = uncompressed 1 = lowercase_ascii 2 =
    /// LZ4
    /// </summary>
    public readonly long[] CompressionAlgorithms = new long[3];
    /// <summary>
    /// Total number of suffix bytes before compression.
    /// </summary>
    public long TotalUncompressedBlockSuffixBytes;
    /// <summary>
    /// Total number of bytes used to store term stats (not including what the <see cref="Lucene.Codecs.PostingsReaderBase"/> stores).
    /// </summary>
    public long TotalBlockStatsBytes;
    /// <summary>
    /// Total bytes stored by the <see cref="Lucene.Codecs.PostingsReaderBase"/>, plus the other few vInts stored in the
    /// frame.
    /// </summary>
    public long TotalBlockOtherBytes;
    /// <summary>
    /// Segment name.
    /// </summary>
    public readonly string Segment;
    /// <summary>
    /// Field name.
    /// </summary>
    public readonly string Field;
    internal Stats(string segment, string field)
    {
        this.Segment = segment;
        this.Field = field;
    }

    internal virtual void StartBlock(SegmentTermsEnumFrame frame, bool isFloor)
    {
        TotalBlockCount++;
        if (isFloor)
        {
            if (frame.fp == frame.fpOrig)
            {
                FloorBlockCount++;
            }

            FloorSubBlockCount++;
        }
        else
        {
            NonFloorBlockCount++;
        }

        if (BlockCountByPrefixLen.Length <= frame.prefixLength)
        {
            BlockCountByPrefixLen = ArrayUtil.Grow(BlockCountByPrefixLen, 1 + frame.prefixLength);
        }

        BlockCountByPrefixLen[frame.prefixLength]++;
        startBlockCount++;
        TotalBlockSuffixBytes += frame.totalSuffixBytes;
        TotalUncompressedBlockSuffixBytes += frame.suffixesReader.Length;
        if (frame.suffixesReader != frame.suffixLengthsReader)
        {
            TotalUncompressedBlockSuffixBytes += frame.suffixLengthsReader.Length;
        }

        TotalBlockStatsBytes += frame.statsReader.Length;
        CompressionAlgorithms[(int)frame.compressionAlg]++;
    }

    internal virtual void EndBlock(SegmentTermsEnumFrame frame)
    {
        int termCount = frame.isLeafBlock ? frame.entCount : frame.state.TermBlockOrd;
        int subBlockCount = frame.entCount - termCount;
        TotalTermCount += termCount;
        if (termCount != 0 && subBlockCount != 0)
        {
            MixedBlockCount++;
        }
        else if (termCount != 0)
        {
            TermsOnlyBlockCount++;
        }
        else if (subBlockCount != 0)
        {
            SubBlocksOnlyBlockCount++;
        }
        else
        {
            throw new InvalidOperationException();
        }

        endBlockCount++;
        long otherBytes = frame.fpEnd - frame.fp - frame.totalSuffixBytes - frame.statsReader.Length;
        if (Asserts.Enabled && !(otherBytes > 0))
            throw new InvalidOperationException("otherBytes=" + otherBytes + " frame.fp=" + frame.fp + " frame.fpEnd=" + frame.fpEnd);
        TotalBlockOtherBytes += otherBytes;
    }

    internal virtual void Term(BytesRef term)
    {
        TotalTermBytes += term.Length;
    }

    internal virtual void Finish()
    {
        if (Asserts.Enabled && !(startBlockCount == endBlockCount))
            throw new InvalidOperationException("startBlockCount=" + startBlockCount + " endBlockCount=" + endBlockCount);
        if (Asserts.Enabled && !(TotalBlockCount == FloorSubBlockCount + NonFloorBlockCount))
            throw new InvalidOperationException("floorSubBlockCount=" + FloorSubBlockCount + " nonFloorBlockCount=" + NonFloorBlockCount + " totalBlockCount=" + TotalBlockCount);
        if (Asserts.Enabled && !(TotalBlockCount == MixedBlockCount + TermsOnlyBlockCount + SubBlocksOnlyBlockCount))
            throw new InvalidOperationException("totalBlockCount=" + TotalBlockCount + " mixedBlockCount=" + MixedBlockCount + " subBlocksOnlyBlockCount=" + SubBlocksOnlyBlockCount + " termsOnlyBlockCount=" + TermsOnlyBlockCount);
    }

    public override string ToString()
    {
        MemoryStream bos = new MemoryStream(1024);
        StreamWriter @out = new StreamWriter(bos, Encoding.UTF8);
        @out.AutoFlush = false;
        @out.Println("  index trie:");
        @out.Println("    " + IndexNumBytes + " bytes");
        @out.Println("  terms:");
        @out.Println("    " + TotalTermCount + " terms");
        @out.Println("    " + TotalTermBytes + " bytes" + (TotalTermCount != 0 ? " (" + String.Format(Locale.Root, "{0:F1}", ((double)TotalTermBytes) / TotalTermCount) + " bytes/term)" : ""));
        @out.Println("  blocks:");
        @out.Println("    " + TotalBlockCount + " blocks");
        @out.Println("    " + TermsOnlyBlockCount + " terms-only blocks");
        @out.Println("    " + SubBlocksOnlyBlockCount + " sub-block-only blocks");
        @out.Println("    " + MixedBlockCount + " mixed blocks");
        @out.Println("    " + FloorBlockCount + " floor blocks");
        @out.Println("    " + (TotalBlockCount - FloorSubBlockCount) + " non-floor blocks");
        @out.Println("    " + FloorSubBlockCount + " floor sub-blocks");
        @out.Println("    " + TotalUncompressedBlockSuffixBytes + " term suffix bytes before compression" + (TotalBlockCount != 0 ? " (" + String.Format(Locale.Root, "{0:F1}", ((double)TotalBlockSuffixBytes) / TotalBlockCount) + " suffix-bytes/block)" : ""));
        StringBuilder compressionCounts = new StringBuilder();
        for (int code = 0; code < CompressionAlgorithms.Length; ++code)
        {
            if (CompressionAlgorithms[code] == 0)
            {
                continue;
            }

            if (compressionCounts.Length > 0)
            {
                compressionCounts.Append(", ");
            }

            compressionCounts.Append(CompressionAlgorithmExtensions.ByCode(code).Name());
            compressionCounts.Append(": ");
            compressionCounts.Append(CompressionAlgorithms[code]);
        }

        @out.Println("    " + TotalBlockSuffixBytes + " compressed term suffix bytes" + (TotalBlockCount != 0 ? " (" + String.Format(Locale.Root, "{0:F2}", ((double)TotalBlockSuffixBytes) / TotalUncompressedBlockSuffixBytes) + " compression ratio - compression count by algorithm: " + compressionCounts : "") + ")");
        @out.Println("    " + TotalBlockStatsBytes + " term stats bytes " + (TotalBlockCount != 0 ? " (" + String.Format(Locale.Root, "{0:F1}", ((double)TotalBlockStatsBytes) / TotalBlockCount) + " stats-bytes/block)" : ""));
        @out.Println("    " + TotalBlockOtherBytes + " other bytes" + (TotalBlockCount != 0 ? " (" + String.Format(Locale.Root, "{0:F1}", ((double)TotalBlockOtherBytes) / TotalBlockCount) + " other-bytes/block)" : ""));
        if (TotalBlockCount != 0)
        {
            @out.Println("    by prefix length:");
            int total = 0;
            for (int prefix = 0; prefix < BlockCountByPrefixLen.Length; prefix++)
            {
                int blockCount = BlockCountByPrefixLen[prefix];
                total += blockCount;
                if (blockCount != 0)
                {
                    @out.Println("      " + String.Format(Locale.Root, "{0,2}", prefix) + ": " + blockCount);
                }
            }

            if (Asserts.Enabled && !(TotalBlockCount == total))
                throw new InvalidOperationException("totalBlockCount==total");
        }

        return Encoding.UTF8.GetString(bos.ToArray());
    }
}
