using Org.Apache.Lucene.Codecs;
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
public class BlockWriter
{
    protected readonly int targetNumBlockLines;
    protected readonly int deltaNumLines;
    protected readonly IList<BlockLine> blockLines;
    protected readonly Org.Apache.Lucene.Store.IndexOutput blockOutput;
    protected readonly ByteBuffersDataOutput blockLinesWriteBuffer;
    protected readonly ByteBuffersDataOutput termStatesWriteBuffer;
    protected readonly BlockHeader.Serializer blockHeaderWriter;
    protected readonly BlockLine.Serializer blockLineWriter;
    protected readonly DeltaBaseTermStateSerializer termStateSerializer;
    protected readonly BlockEncoder blockEncoder;
    protected readonly ByteBuffersDataOutput blockWriteBuffer;
    protected FieldMetadata fieldMetadata;
    protected BytesRef lastTerm;
    protected readonly BlockHeader reusableBlockHeader;
    protected BytesRef scratchBytesRef;
    protected BlockWriter(Org.Apache.Lucene.Store.IndexOutput blockOutput, int targetNumBlockLines, int deltaNumLines, BlockEncoder blockEncoder)
    {
        if (!(blockOutput != null))
            Debug.Fail("blockOutput!=null");
        if (!(targetNumBlockLines > 0))
            Debug.Fail("targetNumBlockLines>0");
        if (!(deltaNumLines >= 0))
            Debug.Fail("deltaNumLines>=0");
        if (!(deltaNumLines < targetNumBlockLines))
            Debug.Fail("deltaNumLines<targetNumBlockLines");
        this.blockOutput = blockOutput;
        this.targetNumBlockLines = targetNumBlockLines;
        this.deltaNumLines = deltaNumLines;
        this.blockEncoder = blockEncoder;
        this.blockLines = new List(targetNumBlockLines);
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
    /// Adds a new {@link BlockLine} term for the current field.
    /// 
    /// <p>This method determines whether the new term is part of the current block, or if it is part
    /// of the next block. In the latter case, a new block is started (including one or more of the
    /// lastly added lines), the current block is written to the block file, and the current block key
    /// is added to the {@link IndexDictionary.Builder}.
    /// </summary>
    /// <param name = "term">The block line term. The {@link BytesRef} instance is used directly, the caller is
    ///     responsible to make a deep copy if needed. This is required because we keep a list of block
    ///     lines until we decide to write the current block, and each line must have a different term
    ///     instance.</param>
    /// <param name = "blockTermState">Block line details.</param>
    /// <param name = "dictionaryBuilder">to which the block keys are added.</param>
    protected virtual void AddLine(BytesRef term, BlockTermState blockTermState, IndexDictionary.Builder dictionaryBuilder)
    {
        if (!(term != null))
            Debug.Fail("term!=null");
        if (!(blockTermState != null))
            Debug.Fail("blockTermState!=null");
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
    /// added with {@link #addLine} as the last block of the field and resets this {@link BlockWriter}
    /// state. Then this {@link BlockWriter} can be used for another field.
    /// </summary>
    protected virtual void FinishLastBlock(IndexDictionary.Builder dictionaryBuilder)
    {
        while (!blockLines.IsEmpty())
        {
            SplitAndWriteBlock(dictionaryBuilder);
        }

        fieldMetadata = null;
        lastTerm = null;
    }

    /// <summary>
    /// Defines the new block start according to {@link #targetNumBlockLines} and {@link
    /// #deltaNumLines}. The new block is started (including one or more of the lastly added lines),
    /// the current block is written to the block file, and the current block key is added to the
    /// {@link IndexDictionary.Builder}.
    /// </summary>
    protected virtual void SplitAndWriteBlock(IndexDictionary.Builder dictionaryBuilder)
    {
        if (!(!blockLines.IsEmpty()))
            Debug.Fail("!blockLines.IsEmpty()");
        int numLines = blockLines.Count;
        if (numLines <= targetNumBlockLines - deltaNumLines)
        {
            WriteBlock(blockLines, dictionaryBuilder);
            blockLines.Clear();
            return;
        }

        int deltaStart = numLines - deltaNumLines * 2;
        if (!(deltaStart >= 1))
            Debug.Fail("blockLines size: " + numLines);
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
    protected virtual void WriteBlock(IList<BlockLine> blockLines, IndexDictionary.Builder dictionaryBuilder)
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
                middleOffset = Math.ToIntExact(blockLinesWriteBuffer.Count);
                isIncrementalEncodingSeed = true;
            }

            BlockLine line = blockLines[i];
            WriteBlockLine(isIncrementalEncodingSeed, line, previousLine);
            previousLine = line;
        }

        reusableBlockHeader.Reset(blockLines.Count, termStateSerializer.GetBaseDocStartFP(), termStateSerializer.GetBasePosStartFP(), termStateSerializer.GetBasePayStartFP(), Math.ToIntExact(blockLinesWriteBuffer.Count), middleOffset);
        blockHeaderWriter.Write(blockWriteBuffer, reusableBlockHeader);
        blockLinesWriteBuffer.CopyTo(blockWriteBuffer);
        termStatesWriteBuffer.CopyTo(blockWriteBuffer);
        if (blockEncoder == null)
        {
            blockOutput.WriteVInt(Math.ToIntExact(blockWriteBuffer.Count));
            blockWriteBuffer.CopyTo(blockOutput);
        }
        else
        {
            BlockEncoder.WritableBytes encodedBytes = blockEncoder.Encode(blockWriteBuffer.ToDataInput(), blockWriteBuffer.Count);
            blockOutput.WriteVInt(Math.ToIntExact(encodedBytes.Count));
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
        if (!(fieldMetadata != null))
            Debug.Fail("fieldMetadata!=null");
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
        if (!(fieldMetadata != null))
            Debug.Fail("fieldMetadata!=null");
        blockLineWriter.WriteLine(blockLinesWriteBuffer, line, previousLine, Math.ToIntExact(termStatesWriteBuffer.Count), isIncrementalEncodingSeed);
        blockLineWriter.WriteLineTermState(termStatesWriteBuffer, line, fieldMetadata.GetFieldInfo(), termStateSerializer);
    }

    /// <summary>
    /// Adds a new block key with its corresponding block file pointer to the {@link
    /// IndexDictionary.Builder} . The block key is the MDP (see {@link TermBytes}) of the block first
    /// term.
    /// </summary>
    protected virtual void AddBlockKey(IList<BlockLine> blockLines, IndexDictionary.Builder dictionaryBuilder)
    {
        if (!(!blockLines.IsEmpty()))
            Debug.Fail("!blockLines.IsEmpty()");
        if (!(dictionaryBuilder != null))
            Debug.Fail("dictionaryBuilder!=null");
        TermBytes firstTerm = blockLines[0].GetTermBytes();
        if (!(firstTerm.GetTerm().offset == 0))
            Debug.Fail("firstTerm.GetTerm().offset==0");
        if (!(scratchBytesRef.offset == 0))
            Debug.Fail("scratchBytesRef.offset==0");
        scratchBytesRef.bytes = firstTerm.GetTerm().bytes;
        scratchBytesRef.length = firstTerm.GetMdpLength();
        dictionaryBuilder.Add(scratchBytesRef, blockOutput.GetFilePointer());
    }
}