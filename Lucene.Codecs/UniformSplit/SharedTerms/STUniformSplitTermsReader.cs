using Lucene.Index;
using Lucene.Store;
using static Lucene.Codecs.UniformSplit.SharedTerms.STUniformSplitPostingsFormat;

namespace Lucene.Codecs.UniformSplit.SharedTerms;

/// <summary>
/// A block-based terms index and dictionary based on the Uniform Split technique, and sharing all
/// the fields terms in the same dictionary, with all the fields of a term in the same block line.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="STUniformSplitTermsWriter"/>
public class STUniformSplitTermsReader : UniformSplitTermsReader
{
    /// <seealso cref="Lucene.Codecs.UniformSplit.UniformSplitTermsReader.UniformSplitTermsReader(PostingsReaderBase, SegmentReadState, BlockDecoder, bool)"/>
    public STUniformSplitTermsReader(PostingsReaderBase postingsReader, SegmentReadState state, BlockDecoder blockDecoder, bool dictionaryOnHeap) : this(postingsReader, state, blockDecoder, dictionaryOnHeap, FieldMetadata.Serializer.INSTANCE, NAME, UniformSplitPostingsFormat.VERSION_START, VERSION_CURRENT, TERMS_BLOCKS_EXTENSION, TERMS_DICTIONARY_EXTENSION)
    {
    }

    /// <seealso cref="Lucene.Codecs.UniformSplit.UniformSplitTermsReader.UniformSplitTermsReader(PostingsReaderBase, SegmentReadState, BlockDecoder, bool)"/>
    protected STUniformSplitTermsReader(PostingsReaderBase postingsReader, SegmentReadState state, BlockDecoder blockDecoder, bool dictionaryOnHeap, FieldMetadata.Serializer fieldMetadataReader, string codecName, int versionStart, int versionCurrent, string termsBlocksExtension, string dictionaryExtension) : base(postingsReader, state, blockDecoder, dictionaryOnHeap, fieldMetadataReader, codecName, versionStart, versionCurrent, termsBlocksExtension, dictionaryExtension)
    {
    }

    protected override void FillFieldMap(PostingsReaderBase postingsReader, SegmentReadState state, BlockDecoder blockDecoder, bool dictionaryOnHeap, IndexInput dictionaryInput, IndexInput blockInput, ICollection<FieldMetadata> fieldMetadataCollection, FieldInfos fieldInfos)
    {
        if (!fieldMetadataCollection.IsEmpty())
        {
            FieldMetadata unionFieldMetadata = CreateUnionFieldMetadata(fieldMetadataCollection);
            // Share the same immutable dictionary between all fields.
            IIndexDictionary.BrowserSupplier dictionaryBrowserSupplier = CreateDictionaryBrowserSupplier(state, dictionaryInput, unionFieldMetadata, blockDecoder, dictionaryOnHeap);
            foreach (FieldMetadata fieldMetadata in fieldMetadataCollection)
            {
                fieldToTermsMap.Put(fieldMetadata.GetFieldInfo().name, new STUniformSplitTerms(blockInput, fieldMetadata, unionFieldMetadata, postingsReader, blockDecoder, fieldInfos, dictionaryBrowserSupplier));
            }
        }
    }

    /// <summary>
    /// Creates a virtual <see cref="Lucene.Codecs.UniformSplit.FieldMetadata"/> that is the union of the given <see cref="Lucene.Codecs.UniformSplit.FieldMetadata"/>s.
    /// Its <see cref="Lucene.Codecs.UniformSplit.FieldMetadata.GetFirstBlockStartFP"/>, <see cref="Lucene.Codecs.UniformSplit.FieldMetadata.GetLastBlockStartFP"/> and
    /// <see cref="Lucene.Codecs.UniformSplit.FieldMetadata.GetLastTerm()"/> are respectively the min and max among the <see cref="Lucene.Codecs.UniformSplit.FieldMetadata"/>s provided as parameter.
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
