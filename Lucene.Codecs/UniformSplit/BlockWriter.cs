using Lucene.Store;
using Lucene.Util;

namespace Lucene.Codecs.UniformSplit;

/// <summary>
/// <para>
/// Writes blocks in the block file.
/// </para>
/// <para>
/// According the Uniform Split technique, the writing combines three steps per block, and it is
/// repeated for all the field blocks:
/// </para>
/// <list type="number">
/// <item><description>Select the term with the shortest <see cref="TermBytes">minimal distinguishing prefix</see> (MDP) in
///       the neighborhood of the target block size (+- delta size)</description></item>
/// <item><description>The selected term becomes the first term of the next block, and its MDP is the next block
///       key.</description></item>
/// <item><description>The current block is written to the <see cref="UniformSplitPostingsFormat.TERMS_BLOCKS_EXTENSION">block file</see>. And its block key is added to the <see cref="IIndexDictionary">index dictionary</see>.</description></item>
/// </list>
/// <para>
/// This stateful <see cref="BlockWriter"/> is called repeatedly to add all the <see cref="BlockLine"/> terms of a field. Then
/// <c>FinishLastBlock</c> is called. And then this <see cref="BlockWriter"/> can be reused to add the
/// terms of another field.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class BlockWriter
{
    protected readonly int targetNumBlockLines;
    protected readonly int deltaNumLines;
    internal readonly List<BlockLine> blockLines;
    protected readonly IndexOutput blockOutput;
    internal readonly ByteBuffersDataOutput blockLinesWriteBuffer;
    internal readonly ByteBuffersDataOutput termStatesWriteBuffer;
    protected readonly BlockHeader.Serializer blockHeaderWriter;
    protected readonly BlockLine.Serializer blockLineWriter;
    protected readonly DeltaBaseTermStateSerializer termStateSerializer;
    protected readonly BlockEncoder blockEncoder;
    protected readonly ByteBuffersDataOutput blockWriteBuffer;
    protected FieldMetadata fieldMetadata;
    internal BytesRef lastTerm;
    protected readonly BlockHeader reusableBlockHeader;
    protected BytesRef scratchBytesRef;
    protected internal BlockWriter(IndexOutput blockOutput, int targetNumBlockLines, int deltaNumLines, BlockEncoder blockEncoder)
    {
        if (Asserts.Enabled && !(blockOutput != null))
            throw new InvalidOperationException("blockOutput!=null");
        if (Asserts.Enabled && !(targetNumBlockLines > 0))
            throw new InvalidOperationException("targetNumBlockLines>0");
        if (Asserts.Enabled && !(deltaNumLines >= 0))
            throw new InvalidOperationException("deltaNumLines>=0");
        if (Asserts.Enabled && !(deltaNumLines < targetNumBlockLines))
            throw new InvalidOperationException("deltaNumLines<targetNumBlockLines");
        this.blockOutput = blockOutput;
        this.targetNumBlockLines = targetNumBlockLines;
        this.deltaNumLines = deltaNumLines;
        this.blockEncoder = blockEncoder;
        this.blockLines = new List<BlockLine>(targetNumBlockLines);
        this.blockHeaderWriter = CreateBlockHeaderSerializer();
        this.blockLineWriter = CreateBlockLineSerializer();
        this.termStateSerializer = CreateDeltaBaseTermStateSerializer();
        this.blockLinesWriteBuffer = ByteBuffersDataOutput.NewResettableInstance();
        this.termStatesWriteBuffer = ByteBuffersDataOutput.NewResettableInstance();
        this.blockWriteBuffer = ByteBuffersDataOutput.NewResettableInstance();
        this.reusableBlockHeader = new BlockHeader();
        this.scratchBytesRef = new BytesRef();
    }

    protected virtual BlockHeader.Serializer CreateBlockHeaderSerializer()
    {
        return new BlockHeader.Serializer();
    }

    protected virtual BlockLine.Serializer CreateBlockLineSerializer()
    {
        return new BlockLine.Serializer();
    }

    protected virtual DeltaBaseTermStateSerializer CreateDeltaBaseTermStateSerializer()
    {
        return new DeltaBaseTermStateSerializer();
    }

    /// <summary>
    /// <para>
    /// Adds a new <see cref="BlockLine"/> term for the current field.
    /// </para>
    /// <para>
    /// This method determines whether the new term is part of the current block, or if it is part
    /// of the next block. In the latter case, a new block is started (including one or more of the
    /// lastly added lines), the current block is written to the block file, and the current block key
    /// is added to the <see cref="Lucene.Codecs.UniformSplit.IIndexDictionary.IBuilder"/>.
    /// </para>
    /// </summary>
    /// <param name="term">The block line term. The <see cref="BytesRef"/> instance is used directly, the caller is
    ///     responsible to make a deep copy if needed. This is required because we keep a list of block
    ///     lines until we decide to write the current block, and each line must have a different term
    ///     instance.</param>
    /// <param name="blockTermState">Block line details.</param>
    /// <param name="dictionaryBuilder">to which the block keys are added.</param>
    internal virtual void AddLine(BytesRef term, BlockTermState blockTermState, IIndexDictionary.IBuilder dictionaryBuilder)
    {
        if (Asserts.Enabled && !(term != null))
            throw new InvalidOperationException("term!=null");
        if (Asserts.Enabled && !(blockTermState != null))
            throw new InvalidOperationException("blockTermState!=null");
        int mdpLength = TermBytes.ComputeMdpLength(lastTerm, term);
        blockLines.Add(new BlockLine(new TermBytes(mdpLength, term), blockTermState));
        lastTerm = term;
        if (blockLines.Count >= targetNumBlockLines + deltaNumLines)
        {
            SplitAndWriteBlock(dictionaryBuilder);
        }
    }

    /// <summary>
    /// This method is called when there is no more term for the field. It writes the remaining lines
    /// added with <see cref="AddLine"/> as the last block of the field and resets this <see cref="BlockWriter"/>
    /// state. Then this <see cref="BlockWriter"/> can be used for another field.
    /// </summary>
    internal virtual void FinishLastBlock(IIndexDictionary.IBuilder dictionaryBuilder)
    {
        while (!blockLines.IsEmpty())
        {
            SplitAndWriteBlock(dictionaryBuilder);
        }

        fieldMetadata = null;
        lastTerm = null;
    }

    /// <summary>
    /// Defines the new block start according to <c>TargetNumBlockLines</c> and <c>DeltaNumLines</c>. The new block is started (including one or more of the lastly added lines),
    /// the current block is written to the block file, and the current block key is added to the
    /// <see cref="Lucene.Codecs.UniformSplit.IIndexDictionary.IBuilder"/>.
    /// </summary>
    protected virtual void SplitAndWriteBlock(IIndexDictionary.IBuilder dictionaryBuilder)
    {
        if (Asserts.Enabled && !(!blockLines.IsEmpty()))
            throw new InvalidOperationException("!blockLines.IsEmpty()");
        int numLines = blockLines.Count;
        if (numLines <= targetNumBlockLines - deltaNumLines)
        {
            WriteBlock(blockLines, dictionaryBuilder);
            blockLines.Clear();
            return;
        }

        int deltaStart = numLines - deltaNumLines * 2;
        if (Asserts.Enabled && !(deltaStart >= 1))
            throw new InvalidOperationException("blockLines size: " + numLines);
        int minMdpLength = int.MaxValue;
        int minMdpEndIndex = 0;
        for (int i = deltaStart; i < numLines; i++)
        {
            TermBytes term = blockLines[i].GetTermBytes();
            int mdpLength = term.GetMdpLength();
            if (mdpLength <= minMdpLength)
            {
                minMdpLength = mdpLength;
                minMdpEndIndex = i;
            }
        }

        IList<BlockLine> subList = blockLines.SubList(0, minMdpEndIndex);
        WriteBlock(subList, dictionaryBuilder);
        // Clear the written block lines to keep only the lines composing the next block.
        // ArrayList.subList().clear() is O(N) but still fast since we work on a small list.
        // It is internally an array copy and an iteration to set array refs to null.
        // For clarity we keep that until the day a CircularArrayList is available in the jdk.
        subList.Clear();
    }

    /// <summary>
    /// Writes a block and adds its block key to the dictionary builder.
    /// </summary>
    protected virtual void WriteBlock(IList<BlockLine> blockLines, IIndexDictionary.IBuilder dictionaryBuilder)
    {
        long blockStartFP = blockOutput.GetFilePointer();
        AddBlockKey(blockLines, dictionaryBuilder);
        int middle = blockLines.Count >> 1;
        int middleOffset = -1;
        BlockLine previousLine = null;
        for (int i = 0, size = blockLines.Count; i < size; i++)
        {
            bool isIncrementalEncodingSeed = i == 0;
            if (i == middle)
            {
                middleOffset = checked((int)blockLinesWriteBuffer.Size());
                isIncrementalEncodingSeed = true;
            }

            BlockLine line = blockLines[i];
            WriteBlockLine(isIncrementalEncodingSeed, line, previousLine);
            previousLine = line;
        }

        reusableBlockHeader.Reset(blockLines.Count, termStateSerializer.GetBaseDocStartFP(), termStateSerializer.GetBasePosStartFP(), termStateSerializer.GetBasePayStartFP(), checked((int)blockLinesWriteBuffer.Size()), middleOffset);
        blockHeaderWriter.Write(blockWriteBuffer, reusableBlockHeader);
        blockLinesWriteBuffer.CopyTo(blockWriteBuffer);
        termStatesWriteBuffer.CopyTo(blockWriteBuffer);
        if (blockEncoder == null)
        {
            blockOutput.WriteVInt(checked((int)blockWriteBuffer.Size()));
            blockWriteBuffer.CopyTo(blockOutput);
        }
        else
        {
            IWritableBytes encodedBytes = blockEncoder(blockWriteBuffer.ToDataInput(), checked((int)blockWriteBuffer.Size()));
            blockOutput.WriteVInt(checked((int)encodedBytes.Size()));
            encodedBytes.WriteTo(blockOutput);
        }

        blockLinesWriteBuffer.Reset();
        termStatesWriteBuffer.Reset();
        blockWriteBuffer.Reset();
        termStateSerializer.ResetBaseStartFP();
        UpdateFieldMetadata(blockStartFP);
    }

    /// <summary>
    /// updates the field metadata after all lines were written for the block.
    /// </summary>
    protected virtual void UpdateFieldMetadata(long blockStartFP)
    {
        if (Asserts.Enabled && !(fieldMetadata != null))
            throw new InvalidOperationException("fieldMetadata!=null");
        if (fieldMetadata.GetFirstBlockStartFP() == -1)
        {
            fieldMetadata.SetFirstBlockStartFP(blockStartFP);
        }

        fieldMetadata.SetLastBlockStartFP(blockStartFP);
    }

    internal virtual void SetField(FieldMetadata fieldMetadata)
    {
        this.fieldMetadata = fieldMetadata;
    }

    protected virtual void WriteBlockLine(bool isIncrementalEncodingSeed, BlockLine line, BlockLine previousLine)
    {
        if (Asserts.Enabled && !(fieldMetadata != null))
            throw new InvalidOperationException("fieldMetadata!=null");
        blockLineWriter.WriteLine(blockLinesWriteBuffer, line, previousLine, checked((int)termStatesWriteBuffer.Size()), isIncrementalEncodingSeed);
        blockLineWriter.WriteLineTermState(termStatesWriteBuffer, line, fieldMetadata.GetFieldInfo(), termStateSerializer);
    }

    /// <summary>
    /// Adds a new block key with its corresponding block file pointer to the <see cref="Lucene.Codecs.UniformSplit.IIndexDictionary.IBuilder"/> . The block key is the MDP (see <see cref="TermBytes"/>) of the block first
    /// term.
    /// </summary>
    protected virtual void AddBlockKey(IList<BlockLine> blockLines, IIndexDictionary.IBuilder dictionaryBuilder)
    {
        if (Asserts.Enabled && !(!blockLines.IsEmpty()))
            throw new InvalidOperationException("!blockLines.IsEmpty()");
        if (Asserts.Enabled && !(dictionaryBuilder != null))
            throw new InvalidOperationException("dictionaryBuilder!=null");
        TermBytes firstTerm = blockLines[0].GetTermBytes();
        if (Asserts.Enabled && !(firstTerm.GetTerm().offset == 0))
            throw new InvalidOperationException("firstTerm.GetTerm().offset==0");
        if (Asserts.Enabled && !(scratchBytesRef.offset == 0))
            throw new InvalidOperationException("scratchBytesRef.offset==0");
        scratchBytesRef.bytes = firstTerm.GetTerm().bytes;
        scratchBytesRef.length = firstTerm.GetMdpLength();
        dictionaryBuilder.Add(scratchBytesRef, blockOutput.GetFilePointer());
    }
}
