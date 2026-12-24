using Lucene.Index;

namespace Lucene.Codecs.UniformSplit.SharedTerms;

/// <summary>
/// <para>
/// <see cref="Lucene.Codecs.PostingsFormat"/> based on the Uniform Split technique and supporting Shared Terms.
/// </para>
/// <para>
/// Shared Terms means the terms of all fields are stored in the same block file, with multiple
/// fields associated to one term (one block line). In the same way, the dictionary trie is also
/// shared between all fields. This highly reduces the memory required by the field dictionary
/// compared to having one separate dictionary per field.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class STUniformSplitPostingsFormat : UniformSplitPostingsFormat
{
    /// <summary>
    /// Extension of the file containing the terms dictionary (the FST "trie").
    /// </summary>
    public new static readonly string TERMS_DICTIONARY_EXTENSION = "stustd";
    /// <summary>
    /// Extension of the file containing the terms blocks for each field and the fields metadata.
    /// </summary>
    public new static readonly string TERMS_BLOCKS_EXTENSION = "stustb";
    public new static readonly int VERSION_CURRENT = UniformSplitPostingsFormat.VERSION_CURRENT;
    public new static readonly string NAME = "SharedTermsUniformSplit";
    /// <summary>
    /// Creates a <see cref="Lucene.Codecs.UniformSplit.SharedTerms.STUniformSplitPostingsFormat"/> with default settings.
    /// </summary>
    public STUniformSplitPostingsFormat() : this(UniformSplitTermsWriter.DEFAULT_TARGET_NUM_BLOCK_LINES, UniformSplitTermsWriter.DEFAULT_DELTA_NUM_LINES, null, null, false)
    {
    }

    /// <seealso cref="Lucene.Codecs.UniformSplit.UniformSplitPostingsFormat.UniformSplitPostingsFormat(int, int, BlockEncoder, BlockDecoder, bool)"/>
    public STUniformSplitPostingsFormat(int targetNumBlockLines, int deltaNumLines, BlockEncoder blockEncoder, BlockDecoder blockDecoder, bool dictionaryOnHeap) : this(NAME, targetNumBlockLines, deltaNumLines, blockEncoder, blockDecoder, dictionaryOnHeap)
    {
    }

    protected STUniformSplitPostingsFormat(string name, int targetNumBlockLines, int deltaNumLines, BlockEncoder blockEncoder, BlockDecoder blockDecoder, bool dictionaryOnHeap) : base(name, targetNumBlockLines, deltaNumLines, blockEncoder, blockDecoder, dictionaryOnHeap)
    {
    }

    protected override FieldsConsumer CreateUniformSplitTermsWriter(PostingsWriterBase postingsWriter, SegmentWriteState state, int targetNumBlockLines, int deltaNumLines, BlockEncoder blockEncoder)
    {
        return new STUniformSplitTermsWriter(postingsWriter, state, targetNumBlockLines, deltaNumLines, blockEncoder);
    }

    protected override FieldsProducer CreateUniformSplitTermsReader(PostingsReaderBase postingsReader, SegmentReadState state, BlockDecoder blockDecoder)
    {
        return new STUniformSplitTermsReader(postingsReader, state, blockDecoder, dictionaryOnHeap);
    }
}
