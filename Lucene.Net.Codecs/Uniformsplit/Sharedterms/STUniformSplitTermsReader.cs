using static Org.Apache.Lucene.Codecs.Uniformsplit.UniformSplitPostingsFormat;
using static Org.Apache.Lucene.Codecs.Uniformsplit.Sharedterms.STUniformSplitPostingsFormat;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Uniformsplit;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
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
public class STUniformSplitTermsReader : UniformSplitTermsReader
{
    /// <summary>
    /// </summary>
    /// <remarks>
    /// @seeUniformSplitTermsReader#UniformSplitTermsReader(PostingsReaderBase, SegmentReadState,
    ///     BlockDecoder, boolean)
    /// </remarks>
    public STUniformSplitTermsReader(PostingsReaderBase postingsReader, SegmentReadState state, BlockDecoder blockDecoder, bool dictionaryOnHeap) : this(postingsReader, state, blockDecoder, dictionaryOnHeap, FieldMetadata.Serializer.INSTANCE, NAME, VERSION_START, VERSION_CURRENT, TERMS_BLOCKS_EXTENSION, TERMS_DICTIONARY_EXTENSION)
    {
    }

    /// <summary>
    /// </summary>
    /// <remarks>
    /// @seeUniformSplitTermsReader#UniformSplitTermsReader(PostingsReaderBase, SegmentReadState,
    ///     BlockDecoder, boolean)
    /// </remarks>
    protected STUniformSplitTermsReader(PostingsReaderBase postingsReader, SegmentReadState state, BlockDecoder blockDecoder, bool dictionaryOnHeap, FieldMetadata.Serializer fieldMetadataReader, string codecName, int versionStart, int versionCurrent, string termsBlocksExtension, string dictionaryExtension) : base(postingsReader, state, blockDecoder, dictionaryOnHeap, fieldMetadataReader, codecName, versionStart, versionCurrent, termsBlocksExtension, dictionaryExtension)
    {
    }

    protected override void FillFieldMap(PostingsReaderBase postingsReader, SegmentReadState state, BlockDecoder blockDecoder, bool dictionaryOnHeap, IndexInput dictionaryInput, IndexInput blockInput, Collection<FieldMetadata> fieldMetadataCollection, FieldInfos fieldInfos)
    {
        if (!fieldMetadataCollection.IsEmpty())
        {
            FieldMetadata unionFieldMetadata = CreateUnionFieldMetadata(fieldMetadataCollection);
            // Share the same immutable dictionary between all fields.
            IndexDictionary.BrowserSupplier dictionaryBrowserSupplier = CreateDictionaryBrowserSupplier(state, dictionaryInput, unionFieldMetadata, blockDecoder, dictionaryOnHeap);
            foreach (FieldMetadata fieldMetadata in fieldMetadataCollection)
            {
                fieldToTermsMap.Put(fieldMetadata.GetFieldInfo().name, new STUniformSplitTerms(blockInput, fieldMetadata, unionFieldMetadata, postingsReader, blockDecoder, fieldInfos, dictionaryBrowserSupplier));
            }
        }
    }

    /// <summary>
    /// Creates a virtual {@link FieldMetadata} that is the union of the given {@link FieldMetadata}s.
    /// Its {@link FieldMetadata#getFirstBlockStartFP}, {@link FieldMetadata#getLastBlockStartFP} and
    /// {@link FieldMetadata#getLastTerm()} are respectively the min and max among the {@link
    /// FieldMetadata}s provided as parameter.
    /// </summary>
    protected virtual FieldMetadata CreateUnionFieldMetadata(IEnumerable<FieldMetadata> fieldMetadataIterable)
    {
        UnionFieldMetadataBuilder builder = new UnionFieldMetadataBuilder();
        foreach (FieldMetadata fieldMetadata in fieldMetadataIterable)
        {
            builder.AddFieldMetadata(fieldMetadata);
        }

        return builder.Build();
    }
}