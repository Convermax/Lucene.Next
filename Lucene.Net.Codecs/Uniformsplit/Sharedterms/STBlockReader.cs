using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Uniformsplit;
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

namespace Org.Apache.Lucene.Codecs.Uniformsplit.Sharedterms;
public class STBlockReader : BlockReader
{
    protected readonly FieldInfos fieldInfos;
    public STBlockReader(IndexDictionary.BrowserSupplier dictionaryBrowserSupplier, IndexInput blockInput, PostingsReaderBase postingsReader, FieldMetadata fieldMetadata, BlockDecoder blockDecoder, FieldInfos fieldInfos) : base(dictionaryBrowserSupplier, blockInput, postingsReader, fieldMetadata, blockDecoder)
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
    /// details are not read yet. They will be read only when needed with {@link
    /// #readTermStateIfNotRead()}.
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

    public override Org.Apache.Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef searchedTerm)
    {
        Org.Apache.Lucene.Index.TermsEnum.SeekStatus seekStatus = SeekCeilIgnoreField(searchedTerm);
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
    internal virtual Org.Apache.Lucene.Index.TermsEnum.SeekStatus SeekCeilIgnoreField(BytesRef searchedTerm)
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
    /// Reads the {@link BlockTermState} on the current line for this reader's field.
    /// </summary>
    /// <returns>The {@link BlockTermState}; or null if the term does not occur for the field.</returns>
    protected override BlockTermState ReadTermState()
    {
        termStatesReadBuffer.SetPosition(blockFirstLineStart + blockHeader.GetTermStatesBaseOffset() + blockLine.GetTermStateRelativeOffset());
        return termState = ((STBlockLine.Serializer)(blockLineReader)).ReadTermStateForField(fieldMetadata.GetFieldInfo().number, termStatesReadBuffer, termStateSerializer, blockHeader, fieldInfos, scratchTermState);
    }
}