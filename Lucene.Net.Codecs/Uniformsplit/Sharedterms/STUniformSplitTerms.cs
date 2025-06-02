using Lucene.Codecs;
using Lucene.Codecs.Uniformsplit;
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

namespace Lucene.Codecs.Uniformsplit.Sharedterms;
public class STUniformSplitTerms : UniformSplitTerms
{
    protected readonly FieldMetadata unionFieldMetadata;
    protected readonly FieldInfos fieldInfos;
    protected STUniformSplitTerms(IndexInput blockInput, FieldMetadata fieldMetadata, FieldMetadata unionFieldMetadata, PostingsReaderBase postingsReader, BlockDecoder blockDecoder, FieldInfos fieldInfos, IndexDictionary.BrowserSupplier dictionaryBrowserSupplier) : base(blockInput, fieldMetadata, postingsReader, blockDecoder, dictionaryBrowserSupplier)
    {
        this.unionFieldMetadata = unionFieldMetadata;
        this.fieldInfos = fieldInfos;
    }

    public override Lucene.Index.TermsEnum Intersect(CompiledAutomaton compiled, BytesRef startTerm)
    {
        CheckIntersectAutomatonType(compiled);
        return new STIntersectBlockReader(compiled, startTerm, dictionaryBrowserSupplier, blockInput, postingsReader, fieldMetadata, blockDecoder, fieldInfos);
    }

    public override Lucene.Index.TermsEnum GetEnumerator()
    {
        return new STBlockReader(dictionaryBrowserSupplier, blockInput, postingsReader, fieldMetadata, blockDecoder, fieldInfos);
    }

    internal virtual STMergingBlockReader CreateMergingBlockReader()
    {
        return new STMergingBlockReader(dictionaryBrowserSupplier, blockInput, postingsReader, unionFieldMetadata, blockDecoder, fieldInfos);
    }
}