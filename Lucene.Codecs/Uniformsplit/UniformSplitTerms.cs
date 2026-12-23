using Lucene.Codecs;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Automaton;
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

namespace Lucene.Codecs.Uniformsplit;
public class UniformSplitTerms : Terms
{
    protected readonly IndexInput blockInput;
    protected readonly FieldMetadata fieldMetadata;
    protected readonly PostingsReaderBase postingsReader;
    protected readonly BlockDecoder blockDecoder;
    protected readonly IndexDictionary.BrowserSupplier dictionaryBrowserSupplier;
    /// <summary>
    /// </summary>
    /// <param name = "blockDecoder">Optional block decoder, may be null if none. It can be used for
    ///     decompression or decryption.</param>
    public UniformSplitTerms(IndexInput blockInput, FieldMetadata fieldMetadata, PostingsReaderBase postingsReader, BlockDecoder blockDecoder, IndexDictionary.BrowserSupplier dictionaryBrowserSupplier)
    {
        if (Asserts.Enabled && !(fieldMetadata != null))
            throw new InvalidOperationException("fieldMetadata!=null");
        if (Asserts.Enabled && !(fieldMetadata.GetFieldInfo() != null))
            throw new InvalidOperationException("fieldMetadata.GetFieldInfo()!=null");
        if (Asserts.Enabled && !(fieldMetadata.GetLastTerm() != null))
            throw new InvalidOperationException("fieldMetadata.GetLastTerm()!=null");
        if (Asserts.Enabled && !(dictionaryBrowserSupplier != null))
            throw new InvalidOperationException("dictionaryBrowserSupplier!=null");
        this.blockInput = blockInput;
        this.fieldMetadata = fieldMetadata;
        this.postingsReader = postingsReader;
        this.blockDecoder = blockDecoder;
        this.dictionaryBrowserSupplier = dictionaryBrowserSupplier;
    }

    public override Lucene.Index.TermsEnum GetEnumerator()
    {
        return new BlockReader(dictionaryBrowserSupplier, blockInput, postingsReader, fieldMetadata, blockDecoder);
    }

    public override Lucene.Index.TermsEnum Intersect(CompiledAutomaton compiled, BytesRef startTerm)
    {
        CheckIntersectAutomatonType(compiled);
        return new IntersectBlockReader(compiled, startTerm, dictionaryBrowserSupplier, blockInput, postingsReader, fieldMetadata, blockDecoder);
    }

    protected virtual void CheckIntersectAutomatonType(CompiledAutomaton automaton)
    {
        // This check is consistent with other impls and precondition stated in javadoc.
        if (automaton.type != CompiledAutomaton.AUTOMATON_TYPE.NORMAL)
        {
            throw new ArgumentException("please use CompiledAutomaton.getTermsEnum instead");
        }
    }

    public override BytesRef GetMax()
    {
        return fieldMetadata.GetLastTerm();
    }

    public override long Size()
    {
        return fieldMetadata.GetNumTerms();
    }

    public override long GetSumTotalTermFreq()
    {
        return fieldMetadata.GetSumTotalTermFreq();
    }

    public override long GetSumDocFreq()
    {
        return fieldMetadata.GetSumDocFreq();
    }

    public override int GetDocCount()
    {
        return fieldMetadata.GetDocCount();
    }

    public override bool HasFreqs()
    {
        return fieldMetadata.GetFieldInfo().GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS);
    }

    public override bool HasOffsets()
    {
        return fieldMetadata.GetFieldInfo().GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
    }

    public override bool HasPositions()
    {
        return fieldMetadata.GetFieldInfo().GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
    }

    public override bool HasPayloads()
    {
        return fieldMetadata.GetFieldInfo().HasPayloads();
    }
}