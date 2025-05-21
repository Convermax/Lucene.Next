using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Codecs.Uniformsplit;
public class BlockHeader : Accountable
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
    protected BlockHeader(int linesCount, long baseDocsFP, long basePositionsFP, long basePayloadsFP, int termStatesBaseOffset, int middleLineOffset)
    {
        Reset(linesCount, baseDocsFP, basePositionsFP, basePayloadsFP, termStatesBaseOffset, middleLineOffset);
    }

    /// <summary>
    /// Empty constructor. {@link #reset} must be called before writing.
    /// </summary>
    protected BlockHeader()
    {
    }

    protected virtual BlockHeader Reset(int linesCount, long baseDocsFP, long basePositionsFP, long basePayloadsFP, int termStatesBaseOffset, int middleTermOffset)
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
        public virtual void Write(Org.Apache.Lucene.Store.DataOutput output, BlockHeader blockHeader)
        {
            if (!(blockHeader.linesCount > 0))
                Debug.Fail("Block header is not initialized");
            output.WriteVInt(blockHeader.linesCount);
            output.WriteVLong(blockHeader.baseDocsFP);
            output.WriteVLong(blockHeader.basePositionsFP);
            output.WriteVLong(blockHeader.basePayloadsFP);
            output.WriteVInt(blockHeader.termStatesBaseOffset);
            output.WriteVInt(blockHeader.middleLineOffset);
        }

        public virtual BlockHeader Read(Org.Apache.Lucene.Store.DataInput input, BlockHeader reuse)
        {
            int linesCount = input.ReadVInt();
            if (linesCount <= 0 || linesCount > UniformSplitTermsWriter.MAX_NUM_BLOCK_LINES)
            {
                throw new Org.Apache.Lucene.Index.CorruptIndexException("Illegal number of lines in block: " + linesCount, input);
            }

            long baseDocsFP = input.ReadVLong();
            long basePositionsFP = input.ReadVLong();
            long basePayloadsFP = input.ReadVLong();
            int termStatesBaseOffset = input.ReadVInt();
            if (termStatesBaseOffset < 0)
            {
                throw new Org.Apache.Lucene.Index.CorruptIndexException("Illegal termStatesBaseOffset= " + termStatesBaseOffset, input);
            }

            int middleTermOffset = input.ReadVInt();
            if (middleTermOffset < 0)
            {
                throw new Org.Apache.Lucene.Index.CorruptIndexException("Illegal middleTermOffset= " + middleTermOffset, input);
            }

            BlockHeader blockHeader = reuse == null ? new BlockHeader() : reuse;
            return blockHeader.Reset(linesCount, baseDocsFP, basePositionsFP, basePayloadsFP, termStatesBaseOffset, middleTermOffset);
        }
    }
}