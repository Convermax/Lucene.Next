using Lucene.Index;

namespace Lucene.Codecs.UniformSplit.SharedTerms;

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
    /// Creates a {@link STUniformSplitPostingsFormat} with default settings.
    /// </summary>
    public STUniformSplitPostingsFormat() : this(UniformSplitTermsWriter.DEFAULT_TARGET_NUM_BLOCK_LINES, UniformSplitTermsWriter.DEFAULT_DELTA_NUM_LINES, null, null, false)
    {
    }

    /// <summary>
    /// </summary>
    /// <remarks>
    /// @seeUniformSplitPostingsFormat#UniformSplitPostingsFormat(int, int, BlockEncoder,
    ///     BlockDecoder, boolean)
    /// </remarks>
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
