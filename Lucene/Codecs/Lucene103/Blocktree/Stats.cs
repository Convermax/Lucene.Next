using Lucene.Codecs;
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

namespace Lucene.Codecs.Lucene103.Blocktree;
public class Stats
{
    /// <summary>
    /// Byte size of the index.
    /// </summary>
    public long indexNumBytes;
    /// <summary>
    /// Total number of terms in the field.
    /// </summary>
    public long totalTermCount;
    /// <summary>
    /// Total number of bytes (sum of term lengths) across all terms in the field.
    /// </summary>
    public long totalTermBytes;
    /// <summary>
    /// The number of normal (non-floor) blocks in the terms file.
    /// </summary>
    public int nonFloorBlockCount;
    /// <summary>
    /// The number of floor blocks (meta-blocks larger than the allowed {@code maxItemsPerBlock}) in
    /// the terms file.
    /// </summary>
    public int floorBlockCount;
    /// <summary>
    /// The number of sub-blocks within the floor blocks.
    /// </summary>
    public int floorSubBlockCount;
    /// <summary>
    /// The number of "internal" blocks (that have both terms and sub-blocks).
    /// </summary>
    public int mixedBlockCount;
    /// <summary>
    /// The number of "leaf" blocks (blocks that have only terms).
    /// </summary>
    public int termsOnlyBlockCount;
    /// <summary>
    /// The number of "internal" blocks that do not contain terms (have only sub-blocks).
    /// </summary>
    public int subBlocksOnlyBlockCount;
    /// <summary>
    /// Total number of blocks.
    /// </summary>
    public int totalBlockCount;
    /// <summary>
    /// Number of blocks at each prefix depth.
    /// </summary>
    public int[] blockCountByPrefixLen = new int[10];
    private int startBlockCount;
    private int endBlockCount;
    /// <summary>
    /// Total number of bytes used to store term suffixes.
    /// </summary>
    public long totalBlockSuffixBytes;
    /// <summary>
    /// Number of times each compression method has been used. 0 = uncompressed 1 = lowercase_ascii 2 =
    /// LZ4
    /// </summary>
    public readonly long[] compressionAlgorithms = new long[3];
    /// <summary>
    /// Total number of suffix bytes before compression.
    /// </summary>
    public long totalUncompressedBlockSuffixBytes;
    /// <summary>
    /// Total number of bytes used to store term stats (not including what the {@link
    /// PostingsReaderBase} stores).
    /// </summary>
    public long totalBlockStatsBytes;
    /// <summary>
    /// Total bytes stored by the {@link PostingsReaderBase}, plus the other few vInts stored in the
    /// frame.
    /// </summary>
    public long totalBlockOtherBytes;
    /// <summary>
    /// Segment name.
    /// </summary>
    public readonly string segment;
    /// <summary>
    /// Field name.
    /// </summary>
    public readonly string field;
    internal Stats(string segment, string field)
    {
        this.segment = segment;
        this.field = field;
    }

    internal virtual void StartBlock(SegmentTermsEnumFrame frame, bool isFloor)
    {
        totalBlockCount++;
        if (isFloor)
        {
            if (frame.fp == frame.fpOrig)
            {
                floorBlockCount++;
            }

            floorSubBlockCount++;
        }
        else
        {
            nonFloorBlockCount++;
        }

        if (blockCountByPrefixLen.Length <= frame.prefixLength)
        {
            blockCountByPrefixLen = ArrayUtil.Grow(blockCountByPrefixLen, 1 + frame.prefixLength);
        }

        blockCountByPrefixLen[frame.prefixLength]++;
        startBlockCount++;
        totalBlockSuffixBytes += frame.totalSuffixBytes;
        totalUncompressedBlockSuffixBytes += frame.suffixesReader.Length();
        if (frame.suffixesReader != frame.suffixLengthsReader)
        {
            totalUncompressedBlockSuffixBytes += frame.suffixLengthsReader.Length();
        }

        totalBlockStatsBytes += frame.statsReader.Length();
        compressionAlgorithms[(int)frame.compressionAlg]++;
    }

    internal virtual void EndBlock(SegmentTermsEnumFrame frame)
    {
        int termCount = frame.isLeafBlock ? frame.entCount : frame.state.termBlockOrd;
        int subBlockCount = frame.entCount - termCount;
        totalTermCount += termCount;
        if (termCount != 0 && subBlockCount != 0)
        {
            mixedBlockCount++;
        }
        else if (termCount != 0)
        {
            termsOnlyBlockCount++;
        }
        else if (subBlockCount != 0)
        {
            subBlocksOnlyBlockCount++;
        }
        else
        {
            throw new InvalidOperationException();
        }

        endBlockCount++;
        long otherBytes = frame.fpEnd - frame.fp - frame.totalSuffixBytes - frame.statsReader.Length();
        if (Asserts.Enabled && !(otherBytes > 0))
            throw new InvalidOperationException("otherBytes=" + otherBytes + " frame.fp=" + frame.fp + " frame.fpEnd=" + frame.fpEnd);
        totalBlockOtherBytes += otherBytes;
    }

    internal virtual void Term(BytesRef term)
    {
        totalTermBytes += term.length;
    }

    internal virtual void Finish()
    {
        if (Asserts.Enabled && !(startBlockCount == endBlockCount))
            throw new InvalidOperationException("startBlockCount=" + startBlockCount + " endBlockCount=" + endBlockCount);
        if (Asserts.Enabled && !(totalBlockCount == floorSubBlockCount + nonFloorBlockCount))
            throw new InvalidOperationException("floorSubBlockCount=" + floorSubBlockCount + " nonFloorBlockCount=" + nonFloorBlockCount + " totalBlockCount=" + totalBlockCount);
        if (Asserts.Enabled && !(totalBlockCount == mixedBlockCount + termsOnlyBlockCount + subBlocksOnlyBlockCount))
            throw new InvalidOperationException("totalBlockCount=" + totalBlockCount + " mixedBlockCount=" + mixedBlockCount + " subBlocksOnlyBlockCount=" + subBlocksOnlyBlockCount + " termsOnlyBlockCount=" + termsOnlyBlockCount);
    }

    public override string ToString()
    {
        System.IO.MemoryStream bos = new System.IO.MemoryStream(1024);
        System.IO.StreamWriter @out = new System.IO.StreamWriter(bos, Encoding.UTF8);
        @out.AutoFlush = false;
        @out.Println("  index trie:");
        @out.Println("    " + indexNumBytes + " bytes");
        @out.Println("  terms:");
        @out.Println("    " + totalTermCount + " terms");
        @out.Println("    " + totalTermBytes + " bytes" + (totalTermCount != 0 ? " (" + String.Format(Locale.ROOT, "{0:F1}", ((double)(totalTermBytes)) / totalTermCount) + " bytes/term)" : ""));
        @out.Println("  blocks:");
        @out.Println("    " + totalBlockCount + " blocks");
        @out.Println("    " + termsOnlyBlockCount + " terms-only blocks");
        @out.Println("    " + subBlocksOnlyBlockCount + " sub-block-only blocks");
        @out.Println("    " + mixedBlockCount + " mixed blocks");
        @out.Println("    " + floorBlockCount + " floor blocks");
        @out.Println("    " + (totalBlockCount - floorSubBlockCount) + " non-floor blocks");
        @out.Println("    " + floorSubBlockCount + " floor sub-blocks");
        @out.Println("    " + totalUncompressedBlockSuffixBytes + " term suffix bytes before compression" + (totalBlockCount != 0 ? " (" + String.Format(Locale.ROOT, "{0:F1}", ((double)(totalBlockSuffixBytes)) / totalBlockCount) + " suffix-bytes/block)" : ""));
        StringBuilder compressionCounts = new StringBuilder();
        for (int code = 0; code < compressionAlgorithms.Length; ++code)
        {
            if (compressionAlgorithms[code] == 0)
            {
                continue;
            }

            if (compressionCounts.Length > 0)
            {
                compressionCounts.Append(", ");
            }

            compressionCounts.Append(CompressionAlgorithmStatics.ByCode(code));
            compressionCounts.Append(": ");
            compressionCounts.Append(compressionAlgorithms[code]);
        }

        @out.Println("    " + totalBlockSuffixBytes + " compressed term suffix bytes" + (totalBlockCount != 0 ? " (" + String.Format(Locale.ROOT, "{0:F2}", ((double)(totalBlockSuffixBytes)) / totalUncompressedBlockSuffixBytes) + " compression ratio - compression count by algorithm: " + compressionCounts : "") + ")");
        @out.Println("    " + totalBlockStatsBytes + " term stats bytes " + (totalBlockCount != 0 ? " (" + String.Format(Locale.ROOT, "{0:F1}", ((double)(totalBlockStatsBytes)) / totalBlockCount) + " stats-bytes/block)" : ""));
        @out.Println("    " + totalBlockOtherBytes + " other bytes" + (totalBlockCount != 0 ? " (" + String.Format(Locale.ROOT, "{0:F1}", ((double)(totalBlockOtherBytes)) / totalBlockCount) + " other-bytes/block)" : ""));
        if (totalBlockCount != 0)
        {
            @out.Println("    by prefix length:");
            int total = 0;
            for (int prefix = 0; prefix < blockCountByPrefixLen.Length; prefix++)
            {
                int blockCount = blockCountByPrefixLen[prefix];
                total += blockCount;
                if (blockCount != 0)
                {
                    @out.Println("      " + String.Format(Locale.ROOT, "{0,2}", prefix) + ": " + blockCount);
                }
            }

            if (Asserts.Enabled && !(totalBlockCount == total))
                throw new InvalidOperationException("totalBlockCount==total");
        }

        return Encoding.UTF8.GetString(bos.ToArray());
    }
}