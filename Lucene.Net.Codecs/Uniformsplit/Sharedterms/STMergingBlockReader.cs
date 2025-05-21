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
public class STMergingBlockReader : STBlockReader
{
    public STMergingBlockReader(IndexDictionary.BrowserSupplier dictionaryBrowserSupplier, IndexInput blockInput, PostingsReaderBase postingsReader, FieldMetadata fieldMetadata, BlockDecoder blockDecoder, FieldInfos fieldInfos) : base(dictionaryBrowserSupplier, blockInput, postingsReader, fieldMetadata, blockDecoder, fieldInfos)
    {
    }

    public override Org.Apache.Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef searchedTerm)
    {
        throw new NotSupportedException();
    }

    public override bool SeekExact(BytesRef searchedTerm)
    {
        throw new NotSupportedException();
    }

    public override void SeekExact(BytesRef term, TermState state)
    {
        throw new NotSupportedException();
    }

    public override void SeekExact(long ord)
    {
        throw new NotSupportedException();
    }

    protected override BlockTermState ReadTermStateIfNotRead()
    {
        throw new NotSupportedException();
    }

    public override BytesRef Next()
    {
        return NextTerm();
    }

    /// <summary>
    /// Creates a new {@link PostingsEnum} for the provided field and {@link BlockTermState}.
    /// </summary>
    /// <param name = "reuse">Previous {@link PostingsEnum} to reuse; or null to create a new one.</param>
    /// <param name = "flags">Postings flags.</param>
    public virtual PostingsEnum Postings(string fieldName, BlockTermState termState, PostingsEnum reuse, int flags)
    {
        return postingsReader.Postings(fieldInfos.FieldInfo(fieldName), termState, reuse, flags);
    }

    /// <summary>
    /// Reads all the fields {@link TermState}s of the current term and put them in the provided map.
    /// Clears the map first, before putting {@link TermState}s.
    /// </summary>
    public virtual void ReadFieldTermStatesMap(Dictionary<string, BlockTermState> fieldTermStatesMap)
    {
        if (Term() != null)
        {
            termStatesReadBuffer.SetPosition(blockFirstLineStart + blockHeader.GetTermStatesBaseOffset() + blockLine.GetTermStateRelativeOffset());
            ((STBlockLine.Serializer)(blockLineReader)).ReadFieldTermStatesMap(termStatesReadBuffer, termStateSerializer, blockHeader, fieldInfos, fieldTermStatesMap);
        }
    }
}