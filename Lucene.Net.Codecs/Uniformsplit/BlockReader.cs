using Org.Apache.Lucene.Codecs;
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
public class BlockReader : BaseTermsEnum, Accountable
{
    private static readonly long BASE_RAM_USAGE = RamUsageEstimator.ShallowSizeOfInstance(typeof(BlockReader)) + RamUsageEstimator.ShallowSizeOfInstance(typeof(IndexInput)) + RamUsageEstimator.ShallowSizeOfInstance(typeof(ByteArrayDataInput)) * 2;
    /// <summary>
    /// {@link IndexInput} on the {@link UniformSplitPostingsFormat#TERMS_BLOCKS_EXTENSION block file}.
    /// </summary>
    protected IndexInput blockInput;
    protected readonly PostingsReaderBase postingsReader;
    protected readonly FieldMetadata fieldMetadata;
    protected readonly BlockDecoder blockDecoder;
    protected BlockHeader.Serializer blockHeaderReader;
    protected BlockLine.Serializer blockLineReader;
    /// <summary>
    /// In-memory read buffer for the current block.
    /// </summary>
    protected ByteArrayDataInput blockReadBuffer;
    /// <summary>
    /// In-memory read buffer for the details region of the current block. It shares the same byte
    /// array as {@link #blockReadBuffer}, with a different position.
    /// </summary>
    protected ByteArrayDataInput termStatesReadBuffer;
    protected DeltaBaseTermStateSerializer termStateSerializer;
    /// <summary>
    /// {@link IndexDictionary.Browser} supplier for lazy loading.
    /// </summary>
    protected readonly IndexDictionary.BrowserSupplier dictionaryBrowserSupplier;
    /// <summary>
    /// Holds the {@link IndexDictionary.Browser} once loaded.
    /// </summary>
    protected IndexDictionary.Browser dictionaryBrowser;
    /// <summary>
    /// Current block start file pointer, absolute in the {@link
    /// UniformSplitPostingsFormat#TERMS_BLOCKS_EXTENSION block file}.
    /// </summary>
    protected long blockStartFP;
    /// <summary>
    /// Current block header.
    /// </summary>
    protected BlockHeader blockHeader;
    /// <summary>
    /// Current block line.
    /// </summary>
    protected BlockLine blockLine;
    /// <summary>
    /// Current block line details.
    /// </summary>
    protected BlockTermState termState;
    /// <summary>
    /// Offset of the start of the first line of the current block (just after the header), relative to
    /// the block start.
    /// </summary>
    protected int blockFirstLineStart;
    /// <summary>
    /// Current line index in the block.
    /// </summary>
    protected int lineIndexInBlock;
    /// <summary>
    /// Whether the current {@link TermState} has been forced with a call to {@link
    /// #seekExact(BytesRef, TermState)}.
    /// </summary>
    /// <remarks>@see#forcedTerm</remarks>
    protected bool termStateForced;
    /// <summary>
    /// Set when {@link #seekExact(BytesRef, TermState)} is called.
    /// 
    /// <p>This optimizes the use-case when the caller calls first {@link #seekExact(BytesRef,
    /// TermState)} and then {@link #postings(PostingsEnum, int)}. In this case we don't access the
    /// terms block file (we don't seek) but directly the postings file because we already have the
    /// {@link TermState} with the file pointers to the postings file.
    /// </summary>
    protected BytesRefBuilder forcedTerm;
    // Scratch objects to avoid object reallocation.
    protected BytesRef scratchBlockBytes;
    protected readonly BlockTermState scratchTermState;
    protected BlockLine scratchBlockLine;
    /// <summary>
    /// </summary>
    /// <param name = "dictionaryBrowserSupplier">to load the {@link IndexDictionary.Browser} lazily in {@link
    ///     #seekCeil(BytesRef)}.</param>
    /// <param name = "blockDecoder">Optional block decoder, may be null if none. It can be used for
    ///     decompression or decryption.</param>
    protected BlockReader(IndexDictionary.BrowserSupplier dictionaryBrowserSupplier, IndexInput blockInput, PostingsReaderBase postingsReader, FieldMetadata fieldMetadata, BlockDecoder blockDecoder)
    {
        this.dictionaryBrowserSupplier = dictionaryBrowserSupplier;
        this.blockInput = blockInput;
        this.postingsReader = postingsReader;
        this.fieldMetadata = fieldMetadata;
        this.blockDecoder = blockDecoder;
        this.blockStartFP = -1;
        scratchTermState = postingsReader.NewTermState();
    }

    public override Org.Apache.Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef searchedTerm)
    {
        if (IsCurrentTerm(searchedTerm))
        {
            return SeekStatus.FOUND;
        }

        ClearTermState();
        long blockStartFP = GetOrCreateDictionaryBrowser().SeekBlock(searchedTerm);
        blockStartFP = Math.Max(blockStartFP, fieldMetadata.GetFirstBlockStartFP());
        if (IsBeyondLastTerm(searchedTerm, blockStartFP))
        {
            return SeekStatus.END;
        }

        Org.Apache.Lucene.Index.TermsEnum.SeekStatus seekStatus = SeekInBlock(searchedTerm, blockStartFP);
        if (seekStatus != SeekStatus.END)
        {
            return seekStatus;
        }

        // Go to next block.
        return NextTerm() == null ? SeekStatus.END : SeekStatus.NOT_FOUND;
    }

    public override bool SeekExact(BytesRef searchedTerm)
    {
        if (IsCurrentTerm(searchedTerm))
        {
            return true;
        }

        ClearTermState();
        long blockStartFP = GetOrCreateDictionaryBrowser().SeekBlock(searchedTerm);
        if (blockStartFP < fieldMetadata.GetFirstBlockStartFP() || IsBeyondLastTerm(searchedTerm, blockStartFP))
        {
            return false;
        }

        return SeekInBlock(searchedTerm, blockStartFP) == SeekStatus.FOUND;
    }

    protected virtual bool IsCurrentTerm(BytesRef searchedTerm)
    {
        // Optimization and also required to not search with the same BytesRef
        // instance as the BytesRef used to read the block line (BlockLine.Serializer).
        // Indeed getCurrentTerm() is allowed to return the same BytesRef instance.
        return searchedTerm.Equals(Term());
    }

    /// <summary>
    /// Indicates whether the searched term is beyond the last term of the field.
    /// </summary>
    /// <param name = "blockStartFP">The current block start file pointer.</param>
    protected virtual bool IsBeyondLastTerm(BytesRef searchedTerm, long blockStartFP)
    {
        return blockStartFP == fieldMetadata.GetLastBlockStartFP() && searchedTerm.CompareTo(fieldMetadata.GetLastTerm()) > 0;
    }

    /// <summary>
    /// Seeks to the provided term in the block starting at the provided file pointer. Does not exceed
    /// the block.
    /// </summary>
    protected virtual Org.Apache.Lucene.Index.TermsEnum.SeekStatus SeekInBlock(BytesRef searchedTerm, long blockStartFP)
    {
        InitializeHeader(searchedTerm, blockStartFP);
        if (blockHeader == null)
        {
            throw NewCorruptIndexException("Illegal absence of block", blockStartFP);
        }

        return SeekInBlock(searchedTerm);
    }

    /// <summary>
    /// Seeks to the provided term in this block.
    /// 
    /// <p>Does not exceed this block; {@link org.apache.lucene.index.TermsEnum.SeekStatus#END} is
    /// returned if it follows the block.
    /// 
    /// <p>Compares the line terms with the <code>searchedTerm</code>, taking advantage of the
    /// incremental encoding properties.
    /// 
    /// <p>Scans linearly the terms. Updates the current block line with the current term.
    /// </summary>
    protected virtual Org.Apache.Lucene.Index.TermsEnum.SeekStatus SeekInBlock(BytesRef searchedTerm)
    {
        if (CompareToMiddleAndJump(searchedTerm) == 0)
        {
            return SeekStatus.FOUND;
        }

        int comparisonOffset = 0;
        while (true)
        {
            if (ReadLineInBlock() == null)
            {
                // No more terms for the block.
                return SeekStatus.END;
            }

            TermBytes lineTermBytes = blockLine.GetTermBytes();
            BytesRef lineTerm = lineTermBytes.GetTerm();
            if (!(lineTerm.offset == 0))
                Debug.Fail("lineTerm.offset==0");
            // Equivalent to comparing with BytesRef.compareTo(),
            // but faster since we start comparing from min(comparisonOffset, suffixOffset).
            int suffixOffset = lineTermBytes.GetSuffixOffset();
            int start = Math.Min(comparisonOffset, suffixOffset);
            int end = Math.Min(searchedTerm.length, lineTerm.length);
            int comparison = searchedTerm.length - lineTerm.length;
            for (int i = start; i < end; i++)
            {
                // Compare unsigned bytes.
                int byteDiff = (searchedTerm.bytes[i + searchedTerm.offset] & 0xFF) - (lineTerm.bytes[i] & 0xFF);
                if (byteDiff != 0)
                {
                    comparison = byteDiff;
                    break;
                }

                comparisonOffset = i + 1;
            }

            if (comparison == 0)
            {
                return SeekStatus.FOUND;
            }
            else if (comparison < 0)
            {
                return SeekStatus.NOT_FOUND;
            }
        }
    }

    /// <summary>
    /// Compares the searched term to the middle term of the block. If the searched term is
    /// lexicographically equal or after the middle term then jumps to the second half of the block
    /// directly.
    /// </summary>
    /// <returns>The comparison between the searched term and the middle term.</returns>
    protected virtual int CompareToMiddleAndJump(BytesRef searchedTerm)
    {
        if (lineIndexInBlock != 0)
        {
            // Don't try to compare and jump if we are not positioned at the first line.
            // This can happen if we seek in the same current block and we continue
            // scanning from the current line (see initializeHeader()).
            return -1;
        }

        blockReadBuffer.SkipBytes(blockHeader.GetMiddleLineOffset());
        lineIndexInBlock = blockHeader.GetMiddleLineIndex();
        ReadLineInBlock();
        if (blockLine == null)
        {
            throw NewCorruptIndexException("Illegal absence of line at the middle of the block", null);
        }

        int compare = searchedTerm.CompareTo(Term());
        if (compare < 0)
        {
            blockReadBuffer.SetPosition(blockFirstLineStart);
            lineIndexInBlock = 0;
        }

        return compare;
    }

    /// <summary>
    /// Reads the current block line. Sets {@link #blockLine} and increments {@link #lineIndexInBlock}.
    /// </summary>
    /// <returns>The {@link BlockLine}; or null if there no more line in the block.</returns>
    protected virtual BlockLine ReadLineInBlock()
    {
        if (lineIndexInBlock >= blockHeader.GetLinesCount())
        {
            return blockLine = null;
        }

        bool isIncrementalEncodingSeed = lineIndexInBlock == 0 || lineIndexInBlock == blockHeader.GetMiddleLineIndex();
        lineIndexInBlock++;
        return blockLine = blockLineReader.ReadLine(blockReadBuffer, isIncrementalEncodingSeed, scratchBlockLine);
    }

    /// <summary>
    /// Positions this {@link BlockReader} without re-seeking the term dictionary.
    /// 
    /// <p>The block containing the term is not read by this method. It will be read lazily only if
    /// needed, for example if {@link #next()} is called. Calling {@link #postings} after this method
    /// does require the block to be read.
    /// </summary>
    public override void SeekExact(BytesRef term, TermState state)
    {
        termStateForced = true;
        termState = scratchTermState;
        termState.CopyFrom(state);
        if (forcedTerm == null)
        {
            forcedTerm = new BytesRefBuilder();
        }

        forcedTerm.CopyBytes(term);
    }

    /// <summary>
    /// Not supported.
    /// </summary>
    public override void SeekExact(long ord)
    {
        throw new NotSupportedException();
    }

    public override BytesRef Next()
    {
        if (termStateForced)
        {
            InitializeHeader(forcedTerm.Get(), termState.blockFilePointer);
            if (blockHeader == null)
            {
                throw NewCorruptIndexException("Illegal absence of block for TermState", termState.blockFilePointer);
            }

            for (int i = lineIndexInBlock; i < termState.termBlockOrd; i++)
            {
                ReadLineInBlock();
            }

            if (!(blockLine.GetTermBytes().GetTerm().Equals(forcedTerm.Get())))
                Debug.Fail("blockLine.GetTermBytes().GetTerm().Equals(forcedTerm.Get())");
        }

        ClearTermState();
        return NextTerm();
    }

    /// <summary>
    /// Moves to the next term line and reads it, it may be in the next block. The term details are not
    /// read yet. They will be read only when needed with {@link #readTermStateIfNotRead()}.
    /// </summary>
    /// <returns>The read term bytes; or null if there is no more term for the field.</returns>
    protected virtual BytesRef NextTerm()
    {
        if (blockHeader == null)
        {
            // Read the first block for the field.
            InitializeHeader(null, fieldMetadata.GetFirstBlockStartFP());
            if (blockHeader == null)
            {
                throw NewCorruptIndexException("Illegal absence of first block", fieldMetadata.GetFirstBlockStartFP());
            }
        }

        if (ReadLineInBlock() == null)
        {
            // No more line in the current block.
            // Read the next block starting at the current file pointer in the block file.
            InitializeHeader(null, blockInput.GetFilePointer());
            if (blockHeader == null)
            {
                // No more block for the field.
                return null;
            }

            ReadLineInBlock();
        }

        return Term();
    }

    /// <summary>
    /// Reads and sets {@link #blockHeader}. Sets null if there is no block for the field anymore.
    /// </summary>
    /// <param name = "searchedTerm">The searched term; or null if none.</param>
    /// <param name = "targetBlockStartFP">The file pointer of the block to read.</param>
    protected virtual void InitializeHeader(BytesRef searchedTerm, long targetBlockStartFP)
    {
        InitializeBlockReadLazily();
        if (blockStartFP == targetBlockStartFP)
        {
            // Optimization: If the block to read is already the current block, then
            // reuse it directly without reading nor decoding the block bytes.
            if (blockHeader == null)
            {
                throw NewCorruptIndexException("Illegal absence of block", blockStartFP);
            }

            if (searchedTerm == null || blockLine == null || searchedTerm.CompareTo(blockLine.GetTermBytes().GetTerm()) <= 0)
            {
                // If the searched term precedes lexicographically the current term,
                // then reset the position to the first term line of the block.
                // If the searched term equals the current term, we also need to reset
                // to scan again the current line.
                blockReadBuffer.SetPosition(blockFirstLineStart);
                lineIndexInBlock = 0;
            }
        }
        else
        {
            blockInput.Seek(targetBlockStartFP);
            blockStartFP = targetBlockStartFP;
            ReadHeader();
            blockFirstLineStart = blockReadBuffer.GetPosition();
            lineIndexInBlock = 0;
        }
    }

    protected virtual void InitializeBlockReadLazily()
    {
        if (blockStartFP == -1)
        {
            blockInput = blockInput.Clone();
            blockHeaderReader = CreateBlockHeaderSerializer();
            blockLineReader = CreateBlockLineSerializer();
            blockReadBuffer = new ByteArrayDataInput();
            termStatesReadBuffer = new ByteArrayDataInput();
            termStateSerializer = CreateDeltaBaseTermStateSerializer();
            scratchBlockBytes = new BytesRef();
            scratchBlockLine = new BlockLine(new TermBytes(0, scratchBlockBytes), 0);
        }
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
    /// Reads the block header. Sets {@link #blockHeader}.
    /// </summary>
    /// <returns>The block header; or null if there is no block for the field anymore.</returns>
    protected virtual BlockHeader ReadHeader()
    {
        if (blockInput.GetFilePointer() > fieldMetadata.GetLastBlockStartFP())
        {
            return blockHeader = null;
        }

        int numBlockBytes = blockInput.ReadVInt();
        BytesRef blockBytesRef = DecodeBlockBytesIfNeeded(numBlockBytes);
        blockReadBuffer.Reset(blockBytesRef.bytes, blockBytesRef.offset, blockBytesRef.length);
        termStatesReadBuffer.Reset(blockBytesRef.bytes, blockBytesRef.offset, blockBytesRef.length);
        return blockHeader = blockHeaderReader.Read(blockReadBuffer, blockHeader);
    }

    protected virtual BytesRef DecodeBlockBytesIfNeeded(int numBlockBytes)
    {
        scratchBlockBytes.bytes = ArrayUtil.Grow(scratchBlockBytes.bytes, numBlockBytes);
        blockInput.ReadBytes(scratchBlockBytes.bytes, 0, numBlockBytes);
        scratchBlockBytes.length = numBlockBytes;
        if (blockDecoder == null)
        {
            return scratchBlockBytes;
        }

        blockReadBuffer.Reset(scratchBlockBytes.bytes, 0, numBlockBytes);
        return blockDecoder.Decode(blockReadBuffer, numBlockBytes);
    }

    /// <summary>
    /// Reads the {@link BlockTermState} if it is not already set. Sets {@link #termState}.
    /// </summary>
    protected virtual BlockTermState ReadTermStateIfNotRead()
    {
        if (termState == null)
        {
            termState = ReadTermState();
            if (termState != null)
            {
                termState.termBlockOrd = lineIndexInBlock;
                termState.blockFilePointer = blockStartFP;
            }
        }

        return termState;
    }

    /// <summary>
    /// Reads the {@link BlockTermState} on the current line. Sets {@link #termState}.
    /// 
    /// <p>Overriding method may return null if there is no {@link BlockTermState} (in this case the
    /// extending class must support a null {@link #termState}).
    /// </summary>
    /// <returns>The {@link BlockTermState}; or null if none.</returns>
    protected virtual BlockTermState ReadTermState()
    {
        // We reuse scratchTermState safely as the read TermState is cloned in the termState() method.
        termStatesReadBuffer.SetPosition(blockFirstLineStart + blockHeader.GetTermStatesBaseOffset() + blockLine.GetTermStateRelativeOffset());
        return termState = termStateSerializer.ReadTermState(blockHeader.GetBaseDocsFP(), blockHeader.GetBasePositionsFP(), blockHeader.GetBasePayloadsFP(), termStatesReadBuffer, fieldMetadata.GetFieldInfo(), scratchTermState);
    }

    public override BytesRef Term()
    {
        if (termStateForced)
        {
            return forcedTerm.Get();
        }

        return blockLine == null ? null : blockLine.GetTermBytes().GetTerm();
    }

    public override long Ord()
    {
        throw new NotSupportedException();
    }

    public override int DocFreq()
    {
        ReadTermStateIfNotRead();
        return termState.docFreq;
    }

    public override long TotalTermFreq()
    {
        ReadTermStateIfNotRead();
        return termState.totalTermFreq;
    }

    public override TermState TermState()
    {
        ReadTermStateIfNotRead();
        return termState.Clone();
    }

    public override PostingsEnum Postings(PostingsEnum reuse, int flags)
    {
        ReadTermStateIfNotRead();
        return postingsReader.Postings(fieldMetadata.GetFieldInfo(), termState, reuse, flags);
    }

    public override ImpactsEnum Impacts(int flags)
    {
        ReadTermStateIfNotRead();
        return postingsReader.Impacts(fieldMetadata.GetFieldInfo(), termState, flags);
    }

    public virtual long RamBytesUsed()
    {
        return BASE_RAM_USAGE + (blockLineReader == null ? 0 : blockLineReader.RamBytesUsed()) + (blockReadBuffer == null ? 0 : RamUsageUtil.RamBytesUsedByByteArrayOfLength(blockReadBuffer.Length())) + (termStateSerializer == null ? 0 : termStateSerializer.RamBytesUsed()) + (forcedTerm == null ? 0 : RamUsageUtil.RamBytesUsed(forcedTerm)) + (blockHeader == null ? 0 : blockHeader.RamBytesUsed()) + (blockLine == null ? 0 : blockLine.RamBytesUsed()) + (termState == null ? 0 : RamUsageUtil.RamBytesUsed(termState));
    }

    protected virtual IndexDictionary.Browser GetOrCreateDictionaryBrowser()
    {
        if (dictionaryBrowser == null)
        {
            dictionaryBrowser = dictionaryBrowserSupplier.Get();
        }

        return dictionaryBrowser;
    }

    /// <summary>
    /// Called by the primary {@link TermsEnum} methods to clear the previous {@link TermState}.
    /// </summary>
    protected virtual void ClearTermState()
    {
        termState = null;
        termStateForced = false;
    }

    protected virtual Org.Apache.Lucene.Index.CorruptIndexException NewCorruptIndexException(string msg, long fp)
    {
        return new Org.Apache.Lucene.Index.CorruptIndexException(msg + (fp == null ? "" : " at FP " + fp) + " for field \"" + fieldMetadata.GetFieldInfo().name + "\"", blockInput);
    }
}