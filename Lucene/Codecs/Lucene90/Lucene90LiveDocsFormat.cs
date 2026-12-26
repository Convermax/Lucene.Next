using System.Runtime.CompilerServices;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Codecs.Lucene90;

/// <summary>
/// <para>
/// Lucene 9.0 live docs format
/// </para>
/// <para>
/// The .liv file is optional, and only exists when a segment contains deletions.
/// </para>
/// <para>
/// Although per-segment, this file is maintained exterior to compound segment files.
/// </para>
/// <para>
/// Deletions (.liv) --&gt; IndexHeader,Generation,Bits
/// </para>
/// <list type="bullet">
/// <item><description>SegmentHeader --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteIndexHeader">IndexHeader</see></description></item>
/// <item><description>Bits --&gt; &lt;Int64&gt; ^LongCount</description></item>
/// </list>
/// </summary>
public sealed class Lucene90LiveDocsFormat : LiveDocsFormat
{
    /// <summary>
    /// extension of live docs
    /// </summary>
    private static readonly string Extension = "liv";
    /// <summary>
    /// codec of live docs
    /// </summary>
    private static readonly string CodecName = "Lucene90LiveDocs";
    /// <summary>
    /// supported version range
    /// </summary>
    private static readonly int VersionStart = 0;
    private static readonly int VersionCurrent = VersionStart;
    // 1%
    /// <summary>
    /// Deletion rate threshold for choosing sparse vs dense representation. If deletion rate is at or
    /// below this threshold, use SparseFixedBitSet; otherwise use dense FixedBitSet.
    /// </summary>
    private static readonly double SparseDenseThreshold = 0.01;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public Lucene90LiveDocsFormat()
    {
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
    public override IBits ReadLiveDocs(Directory dir, SegmentCommitInfo info, IOContext context)
    {
        long gen = info.DelGen;
        string name = IndexFileNames.FileNameFromGeneration(info.Info.Name, Extension, gen);
        int maxDoc = info.Info.MaxDoc;
        int delCount = info.DelCount;
        double deletionRate = (double)delCount / maxDoc;
        using (ChecksumIndexInput input = dir.OpenChecksumInput(name))
        {
            Exception priorE = null;
            try
            {
                CodecUtil.CheckIndexHeader(input, CodecName, VersionStart, VersionCurrent, info.Info.Id, LongUtils.ToString(gen, Character.MaxRadix));
                return ReadLiveDocs(input, maxDoc, deletionRate, delCount);
            }
            catch (Exception exception)
            {
                priorE = exception;
            }
            finally
            {
                CodecUtil.CheckFooter(input, priorE);
            }
        }

        throw new InvalidOperationException();
    }

    /// <summary>
    /// Reads live docs from input and chooses between sparse and dense representation based on
    /// deletion rate.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
    private IBits ReadLiveDocs(IndexInput input, int maxDoc, double deletionRate, int expectedDelCount)
    {
        IBits liveDocs;
        int actualDelCount;
        if (deletionRate <= SparseDenseThreshold)
        {
            SparseFixedBitSet sparse = ReadSparseFixedBitSet(input, maxDoc);
            actualDelCount = sparse.Cardinality();
            liveDocs = SparseLiveDocs.CreateBuilder(sparse, maxDoc).WithDeletedCount(actualDelCount).Build();
        }
        else
        {
            FixedBitSet dense = ReadFixedBitSet(input, maxDoc);
            actualDelCount = maxDoc - dense.Cardinality();
            liveDocs = DenseLiveDocs.CreateBuilder(dense, maxDoc).WithDeletedCount(actualDelCount).Build();
        }

        if (actualDelCount != expectedDelCount)
        {
            throw new CorruptIndexException("bits.deleted=" + actualDelCount + " info.delcount=" + expectedDelCount, input);
        }

        return liveDocs;
    }

    private FixedBitSet ReadFixedBitSet(IndexInput input, int length)
    {
        long[] data = new long[FixedBitSet.Bits2words(length)];
        input.ReadLongs(data, 0, data.Length);
        return new FixedBitSet(data, length);
    }

    private SparseFixedBitSet ReadSparseFixedBitSet(IndexInput input, int length)
    {
        long[] data = new long[FixedBitSet.Bits2words(length)];
        input.ReadLongs(data, 0, data.Length);
        SparseFixedBitSet sparse = new SparseFixedBitSet(length);
        for (int wordIndex = 0; wordIndex < data.Length; wordIndex++)
        {
            long word = data[wordIndex];
            // Semantic inversion: disk format stores LIVE docs (bit=1 means live, bit=0 means deleted)
            // but SparseLiveDocs stores DELETED docs (bit=1 means deleted).
            // Skip words with all bits set (all docs live in disk format = no deletions to convert)
            if (word == -1L)
            {
                continue;
            }

            int baseDocId = wordIndex << 6;
            int maxDocInWord = Math.Min(baseDocId + 64, length);
            for (int docId = baseDocId; docId < maxDocInWord; docId++)
            {
                int bitIndex = docId & 63;
                // If bit is 0 in disk format (deleted doc), set it in sparse representation (bit=1 means
                // deleted)
                if ((word & (1L << bitIndex)) == 0)
                {
                    sparse.Set(docId);
                }
            }
        }

        return sparse;
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
    public override void WriteLiveDocs(IBits bits, Directory dir, SegmentCommitInfo info, int newDelCount, IOContext context)
    {
        long gen = info.NextDelGen;
        string name = IndexFileNames.FileNameFromGeneration(info.Info.Name, Extension, gen);
        int delCount;
        using (IndexOutput output = dir.CreateOutput(name, context))
        {
            CodecUtil.WriteIndexHeader(output, CodecName, VersionCurrent, info.Info.Id, LongUtils.ToString(gen, Character.MaxRadix));
            delCount = WriteBits(output, bits);
            CodecUtil.WriteFooter(output);
        }

        if (delCount != info.DelCount + newDelCount)
        {
            throw new CorruptIndexException("bits.deleted=" + delCount + " info.delcount=" + info.DelCount + " newdelcount=" + newDelCount, name);
        }
    }

    private int WriteBits(IndexOutput output, IBits bits)
    {
        int delCount = bits.Length;
        // Copy bits in batches of 1024 bits at once using Bits#applyMask, which is faster than checking
        // bits one by one.
        FixedBitSet copy = new FixedBitSet(1024);
        // Ahead of Java, where this is an int: it overflows behind the last batch of a segment that is all but full
        for (long start = 0; start < bits.Length; start += copy.Length)
        {
            int offset = (int)start;
            int numBitsToCopy = Math.Min(bits.Length - offset, copy.Length);
            copy.Set(0, copy.Length);
            if (numBitsToCopy < copy.Length)
            {
                // Clear ghost bits
                copy.Clear(numBitsToCopy, copy.Length);
            }

            bits.ApplyMask(copy, offset);
            delCount -= copy.Cardinality();
            int longCount = FixedBitSet.Bits2words(numBitsToCopy);
            for (int i = 0; i < longCount; ++i)
            {
                output.WriteLong(copy.Bits[i]);
            }
        }

        return delCount;
    }

    public override void Files(SegmentCommitInfo info, ICollection<string> files)
    {
        if (info.HasDeletions)
        {
            files.Add(IndexFileNames.FileNameFromGeneration(info.Info.Name, Extension, info.DelGen));
        }
    }
}
