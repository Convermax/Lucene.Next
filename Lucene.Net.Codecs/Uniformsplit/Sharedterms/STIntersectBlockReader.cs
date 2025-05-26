using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Uniformsplit;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Automaton;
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
public class STIntersectBlockReader : IntersectBlockReader
{
    protected readonly FieldInfos fieldInfos;
    public STIntersectBlockReader(CompiledAutomaton compiled, BytesRef startTerm, IndexDictionary.BrowserSupplier dictionaryBrowserSupplier, IndexInput blockInput, PostingsReaderBase postingsReader, FieldMetadata fieldMetadata, BlockDecoder blockDecoder, FieldInfos fieldInfos) : base(compiled, startTerm, dictionaryBrowserSupplier, blockInput, postingsReader, fieldMetadata, blockDecoder)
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

    protected override STBlockLine.Serializer CreateBlockLineSerializer()
    {
        return new STBlockLine.Serializer();
    }

    /// <summary>
    /// Reads the {@link BlockTermState} on the current line for the specific field corresponding to
    /// this reader. Returns null if the term does not occur for the field.
    /// </summary>
    protected override BlockTermState ReadTermState()
    {
        termStatesReadBuffer.SetPosition(blockFirstLineStart + blockHeader.GetTermStatesBaseOffset() + blockLine.GetTermStateRelativeOffset());
        return ((STBlockLine.Serializer)(blockLineReader)).ReadTermStateForField(fieldMetadata.GetFieldInfo().number, termStatesReadBuffer, termStateSerializer, blockHeader, fieldInfos, scratchTermState);
    }
}