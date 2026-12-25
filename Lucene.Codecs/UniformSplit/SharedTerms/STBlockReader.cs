using Lucene.Index;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Codecs.UniformSplit.SharedTerms;

/// <summary>
/// Reads terms blocks with the Shared Terms format.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="STBlockWriter"/>
public class STBlockReader : BlockReader
{
    protected readonly FieldInfos fieldInfos;
    public STBlockReader(IIndexDictionary.BrowserSupplier dictionaryBrowserSupplier, IndexInput blockInput, PostingsReaderBase postingsReader, FieldMetadata fieldMetadata, BlockDecoder blockDecoder, FieldInfos fieldInfos) : base(dictionaryBrowserSupplier, blockInput, postingsReader, fieldMetadata, blockDecoder)
    {
        this.fieldInfos = fieldInfos;
    }

    public override BytesRef Next()
    {
        BytesRef next;
        do
        {
            next = base.Next();
            if (next == null)
            {
                // No more terms.
                return null;
            } // Check if the term occurs for the searched field.
        }
        while (!TermOccursInField());
        // The term occurs for the searched field.
        return next;
    }

    private bool TermOccursInField()
    {
        ReadTermStateIfNotRead();
        return termState != null;
    }

    /// <summary>
    /// Moves to the next term line and reads it, whichever are the corresponding fields. The term
    /// details are not read yet. They will be read only when needed with <c>ReadTermStateIfNotRead()</c>.
    /// </summary>
    /// <returns>The read term bytes.</returns>
    protected override BytesRef NextTerm()
    {
        BytesRef nextTerm = base.NextTerm();
        if (nextTerm != null && base.IsBeyondLastTerm(nextTerm, blockStartFP))
        {
            return null;
        }

        return nextTerm;
    }

    public override TermsEnum.SeekStatus SeekCeil(BytesRef searchedTerm)
    {
        TermsEnum.SeekStatus seekStatus = SeekCeilIgnoreField(searchedTerm);
        if (seekStatus != SeekStatus.END)
        {
            if (!TermOccursInField())
            {
                // The term does not occur for the field.
                // We have to move the iterator to the next valid term for the field.
                BytesRef nextTerm = Next();
                seekStatus = nextTerm == null ? SeekStatus.END : SeekStatus.NOT_FOUND;
            }
        }

        return seekStatus;
    }

    // Visible for testing.
    internal virtual TermsEnum.SeekStatus SeekCeilIgnoreField(BytesRef searchedTerm)
    {
        return base.SeekCeil(searchedTerm);
    }

    public override bool SeekExact(BytesRef searchedTerm)
    {
        if (base.SeekExact(searchedTerm))
        {
            return TermOccursInField();
        }

        return false;
    }

    protected override bool IsBeyondLastTerm(BytesRef searchedTerm, long blockStartFP)
    {
        return blockStartFP > fieldMetadata.GetLastBlockStartFP() || base.IsBeyondLastTerm(searchedTerm, blockStartFP);
    }

    protected override STBlockLine.Serializer CreateBlockLineSerializer()
    {
        return new STBlockLine.Serializer();
    }

    /// <summary>
    /// Reads the <see cref="Lucene.Codecs.BlockTermState"/> on the current line for this reader's field.
    /// </summary>
    /// <returns>The <see cref="Lucene.Codecs.BlockTermState"/>; or null if the term does not occur for the field.</returns>
    protected override BlockTermState ReadTermState()
    {
        termStatesReadBuffer.SetPosition(blockFirstLineStart + blockHeader.GetTermStatesBaseOffset() + blockLine.GetTermStateRelativeOffset());
        return termState = ((STBlockLine.Serializer)blockLineReader).ReadTermStateForField(fieldMetadata.GetFieldInfo().number, termStatesReadBuffer, termStateSerializer, blockHeader, fieldInfos, scratchTermState);
    }
}
