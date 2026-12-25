using Lucene.Index;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Codecs.UniformSplit;

/// <summary>
/// <para>
/// Block header containing block metadata.
/// </para>
/// <para>
/// Holds the number of lines in the block.
/// </para>
/// <para>
/// Holds the base file pointers to apply delta base encoding to all the file pointers in the
/// block with <see cref="DeltaBaseTermStateSerializer"/>.
/// </para>
/// <para>
/// Holds the offset to the details region of the block (the term states).
/// </para>
/// <para>
/// Holds the offset to the middle term of the block to divide the number of terms to scan by 2.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class BlockHeader : IAccountable
{
    private static readonly long RAM_USAGE = RamUsageEstimator.ShallowSizeOfInstance(typeof(BlockHeader));
    protected int linesCount;
    protected long baseDocsFP;
    protected long basePositionsFP;
    protected long basePayloadsFP;
    protected int termStatesBaseOffset;
    protected int middleLineIndex;
    protected int middleLineOffset;
    /// <summary>
    /// </summary>
    /// <param name = "linesCount">Number of lines in the block.</param>
    /// <param name = "baseDocsFP">File pointer to the docs of the first term with docs in the block.</param>
    /// <param name = "basePositionsFP">File pointer to the positions of the first term with positions in the
    ///     block.</param>
    /// <param name = "basePayloadsFP">File pointer to the payloads of the first term with payloads in the
    ///     block.</param>
    /// <param name = "termStatesBaseOffset">Offset to the details region of the block (the term states),
    ///     relative to the block start.</param>
    /// <param name = "middleLineOffset">Offset to the middle term of the block, relative to the block start.</param>
    internal BlockHeader(int linesCount, long baseDocsFP, long basePositionsFP, long basePayloadsFP, int termStatesBaseOffset, int middleLineOffset)
    {
        Reset(linesCount, baseDocsFP, basePositionsFP, basePayloadsFP, termStatesBaseOffset, middleLineOffset);
    }

    /// <summary>
    /// Empty constructor. <see cref="Reset"/> must be called before writing.
    /// </summary>
    protected internal BlockHeader()
    {
    }

    internal virtual BlockHeader Reset(int linesCount, long baseDocsFP, long basePositionsFP, long basePayloadsFP, int termStatesBaseOffset, int middleTermOffset)
    {
        this.baseDocsFP = baseDocsFP;
        this.basePositionsFP = basePositionsFP;
        this.basePayloadsFP = basePayloadsFP;
        this.linesCount = linesCount;
        this.middleLineIndex = linesCount >> 1;
        this.termStatesBaseOffset = termStatesBaseOffset;
        this.middleLineOffset = middleTermOffset;
        return this;
    }

    /// <summary>
    /// </summary>
    /// <returns>The number of lines in the block.</returns>
    public virtual int GetLinesCount()
    {
        return linesCount;
    }

    /// <summary>
    /// </summary>
    /// <returns>The index of the middle line of the block.</returns>
    public virtual int GetMiddleLineIndex()
    {
        return middleLineIndex;
    }

    /// <summary>
    /// </summary>
    /// <returns>The offset to the middle line of the block, relative to the block start.</returns>
    public virtual int GetMiddleLineOffset()
    {
        return middleLineOffset;
    }

    /// <summary>
    /// </summary>
    /// <returns>The offset to the details region of the block (the term states), relative to the block
    ///     start.</returns>
    public virtual int GetTermStatesBaseOffset()
    {
        return termStatesBaseOffset;
    }

    /// <summary>
    /// </summary>
    /// <returns>The file pointer to the docs of the first term with docs in the block.</returns>
    public virtual long GetBaseDocsFP()
    {
        return baseDocsFP;
    }

    /// <summary>
    /// </summary>
    /// <returns>The file pointer to the positions of the first term with positions in the block.</returns>
    public virtual long GetBasePositionsFP()
    {
        return basePositionsFP;
    }

    /// <summary>
    /// </summary>
    /// <returns>The file pointer to the payloads of the first term with payloads in the block.</returns>
    public virtual long GetBasePayloadsFP()
    {
        return basePayloadsFP;
    }

    public virtual long RamBytesUsed()
    {
        return RAM_USAGE;
    }

    /// <summary>
    /// Reads/writes block header.
    /// </summary>
    public class Serializer
    {
        public virtual void Write(DataOutput output, BlockHeader blockHeader)
        {
            if (Asserts.Enabled && !(blockHeader.linesCount > 0))
                throw new InvalidOperationException("Block header is not initialized");
            output.WriteVInt(blockHeader.linesCount);
            output.WriteVLong(blockHeader.baseDocsFP);
            output.WriteVLong(blockHeader.basePositionsFP);
            output.WriteVLong(blockHeader.basePayloadsFP);
            output.WriteVInt(blockHeader.termStatesBaseOffset);
            output.WriteVInt(blockHeader.middleLineOffset);
        }

        public virtual BlockHeader Read(DataInput input, BlockHeader reuse)
        {
            int linesCount = input.ReadVInt();
            if (linesCount <= 0 || linesCount > UniformSplitTermsWriter.MAX_NUM_BLOCK_LINES)
            {
                throw new CorruptIndexException("Illegal number of lines in block: " + linesCount, input);
            }

            long baseDocsFP = input.ReadVLong();
            long basePositionsFP = input.ReadVLong();
            long basePayloadsFP = input.ReadVLong();
            int termStatesBaseOffset = input.ReadVInt();
            if (termStatesBaseOffset < 0)
            {
                throw new CorruptIndexException("Illegal termStatesBaseOffset= " + termStatesBaseOffset, input);
            }

            int middleTermOffset = input.ReadVInt();
            if (middleTermOffset < 0)
            {
                throw new CorruptIndexException("Illegal middleTermOffset= " + middleTermOffset, input);
            }

            BlockHeader blockHeader = reuse == null ? new BlockHeader() : reuse;
            return blockHeader.Reset(linesCount, baseDocsFP, basePositionsFP, basePayloadsFP, termStatesBaseOffset, middleTermOffset);
        }
    }
}
