using Lucene.Index;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Codecs.UniformSplit;

/// <summary>
/// <para>
/// Seeks the block corresponding to a given term, read the block bytes, and scans the block terms.
/// </para>
/// <para>
/// Reads fully the block in <c>BlockReadBuffer</c>. Then scans the block terms in memory. The
/// details region is lazily decoded with <c>TermStatesReadBuffer</c> which shares the same byte
/// array with <c>BlockReadBuffer</c>. See <see cref="BlockWriter"/> and <see cref="BlockLine"/> for the block
/// format.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class BlockReader : BaseTermsEnum, IAccountable
{
    private static readonly long BASE_RAM_USAGE = RamUsageEstimator.ShallowSizeOfInstance(typeof(BlockReader)) + RamUsageEstimator.ShallowSizeOfInstance(typeof(IndexInput)) + RamUsageEstimator.ShallowSizeOfInstance(typeof(ByteArrayDataInput)) * 2;
    /// <summary>
    /// <see cref="IndexInput"/> on the <see cref="UniformSplitPostingsFormat.TERMS_BLOCKS_EXTENSION">block file</see>.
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
    /// array as <c>BlockReadBuffer</c>, with a different position.
    /// </summary>
    protected ByteArrayDataInput termStatesReadBuffer;
    protected DeltaBaseTermStateSerializer termStateSerializer;
    /// <summary>
    /// <c>IndexDictionary.Browser</c> supplier for lazy loading.
    /// </summary>
    protected readonly IIndexDictionary.BrowserSupplier dictionaryBrowserSupplier;
    /// <summary>
    /// Holds the <c>IndexDictionary.Browser</c> once loaded.
    /// </summary>
    protected IIndexDictionary.BrowserInterface dictionaryBrowser;
    /// <summary>
    /// Current block start file pointer, absolute in the <see cref="UniformSplitPostingsFormat.TERMS_BLOCKS_EXTENSION">block file</see>.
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
    internal int lineIndexInBlock;
    /// <summary>
    /// Whether the current <see cref="Lucene.Index.TermState"/> has been forced with a call to <see cref="SeekExact(BytesRef, TermState)"/>.
    /// </summary>
    /// <remarks>See <c>ForcedTerm</c></remarks>
    protected bool termStateForced;
    /// <summary>
    /// <para>
    /// Set when <see cref="SeekExact(BytesRef, TermState)"/> is called.
    /// </para>
    /// <para>
    /// This optimizes the use-case when the caller calls first <see cref="SeekExact(BytesRef, TermState)"/> and then <see cref="Postings(PostingsEnum, int)"/>. In this case we don't access the
    /// terms block file (we don't seek) but directly the postings file because we already have the
    /// <see cref="Lucene.Index.TermState"/> with the file pointers to the postings file.
    /// </para>
    /// </summary>
    protected BytesRefBuilder forcedTerm;
    // Scratch objects to avoid object reallocation.
    protected BytesRef scratchBlockBytes;
    protected readonly BlockTermState scratchTermState;
    protected BlockLine scratchBlockLine;
    /// <param name="dictionaryBrowserSupplier">to load the <c>IndexDictionary.Browser</c> lazily in <see cref="SeekCeil(BytesRef)"/>.</param>
    /// <param name="blockDecoder">Optional block decoder, may be null if none. It can be used for
    ///     decompression or decryption.</param>
    protected internal BlockReader(IIndexDictionary.BrowserSupplier dictionaryBrowserSupplier, IndexInput blockInput, PostingsReaderBase postingsReader, FieldMetadata fieldMetadata, BlockDecoder blockDecoder)
    {
        this.dictionaryBrowserSupplier = dictionaryBrowserSupplier;
        this.blockInput = blockInput;
        this.postingsReader = postingsReader;
        this.fieldMetadata = fieldMetadata;
        this.blockDecoder = blockDecoder;
        this.blockStartFP = -1;
        scratchTermState = postingsReader.NewTermState();
    }

    public override TermsEnum.SeekStatus SeekCeil(BytesRef searchedTerm)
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

        TermsEnum.SeekStatus seekStatus = SeekInBlock(searchedTerm, blockStartFP);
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
    internal virtual TermsEnum.SeekStatus SeekInBlock(BytesRef searchedTerm, long blockStartFP)
    {
        InitializeHeader(searchedTerm, blockStartFP);
        if (blockHeader == null)
        {
            throw NewCorruptIndexException("Illegal absence of block", blockStartFP);
        }

        return SeekInBlock(searchedTerm);
    }

    /// <summary>
    /// <para>
    /// Seeks to the provided term in this block.
    /// </para>
    /// <para>
    /// Does not exceed this block; <c>lucene.index.TermsEnum.SeekStatus.END</c> is
    /// returned if it follows the block.
    /// </para>
    /// <para>
    /// Compares the line terms with the <c>searchedTerm</c>, taking advantage of the
    /// incremental encoding properties.
    /// </para>
    /// <para>
    /// Scans linearly the terms. Updates the current block line with the current term.
    /// </para>
    /// </summary>
    internal virtual TermsEnum.SeekStatus SeekInBlock(BytesRef searchedTerm)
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
            if (Asserts.Enabled && !(lineTerm.offset == 0))
                throw new InvalidOperationException("lineTerm.offset==0");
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
    /// Reads the current block line. Sets <c>BlockLine</c> and increments <c>LineIndexInBlock</c>.
    /// </summary>
    /// <returns>The <see cref="BlockLine"/>; or null if there no more line in the block.</returns>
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
    /// <para>
    /// Positions this <see cref="BlockReader"/> without re-seeking the term dictionary.
    /// </para>
    /// <para>
    /// The block containing the term is not read by this method. It will be read lazily only if
    /// needed, for example if <see cref="Next()"/> is called. Calling <see cref="Postings"/> after this method
    /// does require the block to be read.
    /// </para>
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

            if (Asserts.Enabled && !blockLine.GetTermBytes().GetTerm().Equals(forcedTerm.Get()))
                throw new InvalidOperationException("blockLine.GetTermBytes().GetTerm().Equals(forcedTerm.Get())");
        }

        ClearTermState();
        return NextTerm();
    }

    /// <summary>
    /// Moves to the next term line and reads it, it may be in the next block. The term details are not
    /// read yet. They will be read only when needed with <see cref="ReadTermStateIfNotRead()"/>.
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
    /// Reads and sets <c>BlockHeader</c>. Sets null if there is no block for the field anymore.
    /// </summary>
    /// <param name="searchedTerm">The searched term; or null if none.</param>
    /// <param name="targetBlockStartFP">The file pointer of the block to read.</param>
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
    /// Reads the block header. Sets <c>BlockHeader</c>.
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
        return blockDecoder(blockReadBuffer, numBlockBytes);
    }

    /// <summary>
    /// Reads the <see cref="Lucene.Codecs.BlockTermState"/> if it is not already set. Sets <see cref="TermState"/>.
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
    /// <para>
    /// Reads the <see cref="Lucene.Codecs.BlockTermState"/> on the current line. Sets <see cref="TermState"/>.
    /// </para>
    /// <para>
    /// Overriding method may return null if there is no <see cref="Lucene.Codecs.BlockTermState"/> (in this case the
    /// extending class must support a null <see cref="TermState"/>).
    /// </para>
    /// </summary>
    /// <returns>The <see cref="Lucene.Codecs.BlockTermState"/>; or null if none.</returns>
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

    protected virtual IIndexDictionary.BrowserInterface GetOrCreateDictionaryBrowser()
    {
        if (dictionaryBrowser == null)
        {
            dictionaryBrowser = dictionaryBrowserSupplier();
        }

        return dictionaryBrowser;
    }

    /// <summary>
    /// Called by the primary <see cref="TermsEnum"/> methods to clear the previous <see cref="Lucene.Index.TermState"/>.
    /// </summary>
    protected virtual void ClearTermState()
    {
        termState = null;
        termStateForced = false;
    }

    protected virtual CorruptIndexException NewCorruptIndexException(string msg, long? fp)
    {
        return new CorruptIndexException(msg + (fp == null ? "" : " at FP " + fp) + " for field \"" + fieldMetadata.GetFieldInfo().name + "\"", blockInput);
    }
}
