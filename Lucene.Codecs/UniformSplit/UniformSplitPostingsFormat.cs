using Lucene.Codecs.Lucene104;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Codecs.UniformSplit;

/// <summary>
/// <see cref="Lucene.Codecs.PostingsFormat"/> based on the Uniform Split technique.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="UniformSplitTermsWriter"/>
public class UniformSplitPostingsFormat : PostingsFormat
{
    /// <summary>
    /// Extension of the file containing the terms dictionary (the FST "trie").
    /// </summary>
    public static readonly string TERMS_DICTIONARY_EXTENSION = "ustd";
    /// <summary>
    /// Extension of the file containing the terms blocks for each field and the fields metadata.
    /// </summary>
    public static readonly string TERMS_BLOCKS_EXTENSION = "ustb";
    public static readonly int VERSION_START = 0;
    public static readonly int VERSION_ENCODABLE_FIELDS_METADATA = 1;
    public static readonly int VERSION_CURRENT = VERSION_ENCODABLE_FIELDS_METADATA;
    public static readonly string NAME = "UniformSplit";
    protected readonly int targetNumBlockLines;
    protected readonly int deltaNumLines;
    protected readonly BlockEncoder blockEncoder;
    protected readonly BlockDecoder blockDecoder;
    protected readonly bool dictionaryOnHeap;
    /// <summary>
    /// Creates a <see cref="Lucene.Codecs.UniformSplit.UniformSplitPostingsFormat"/> with default settings.
    /// </summary>
    public UniformSplitPostingsFormat() : this(UniformSplitTermsWriter.DEFAULT_TARGET_NUM_BLOCK_LINES, UniformSplitTermsWriter.DEFAULT_DELTA_NUM_LINES, null, null, false)
    {
    }

    /// <param name="targetNumBlockLines">Target number of lines per block. Must be strictly greater than 0.
    ///     The parameters can be pre-validated with <see cref="UniformSplitTermsWriter.ValidateSettings(int, int)"/>. There is one term per block line, with
    ///     its corresponding details (<c>lucene.index.TermState</c>).</param>
    /// <param name="deltaNumLines">Maximum allowed delta variation of the number of lines per block. Must be
    ///     greater than or equal to 0 and strictly less than <c>targetNumBlockLines</c>. The block
    ///     size will be <c>targetNumBlockLines</c>+-<c>deltaNumLines</c>. The block size must always
    ///     be less than or equal to <see cref="UniformSplitTermsWriter.MAX_NUM_BLOCK_LINES"/>.</param>
    /// <param name="blockEncoder">Optional block encoder, may be null if none. If present, it is used to
    ///     encode all terms blocks, as well as the FST dictionary and the fields metadata.</param>
    /// <param name="blockDecoder">Optional block decoder, may be null if none. If present, it is used to
    ///     decode all terms blocks, as well as the FST dictionary and the fields metadata.</param>
    /// <param name="dictionaryOnHeap">Whether to force loading the terms dictionary on-heap. By default it is
    ///     kept off-heap without impact on performance. If block encoding/decoding is used, then the
    ///     dictionary is always loaded on-heap whatever this parameter value is.</param>
    public UniformSplitPostingsFormat(int targetNumBlockLines, int deltaNumLines, BlockEncoder blockEncoder, BlockDecoder blockDecoder, bool dictionaryOnHeap) : this(NAME, targetNumBlockLines, deltaNumLines, blockEncoder, blockDecoder, dictionaryOnHeap)
    {
    }

    /// <seealso cref="UniformSplitPostingsFormat(int, int, BlockEncoder, BlockDecoder, bool)"/>
    protected UniformSplitPostingsFormat(string name, int targetNumBlockLines, int deltaNumLines, BlockEncoder blockEncoder, BlockDecoder blockDecoder, bool dictionaryOnHeap) : base(name)
    {
        UniformSplitTermsWriter.ValidateSettings(targetNumBlockLines, deltaNumLines);
        ValidateBlockEncoder(blockEncoder, blockDecoder);
        this.targetNumBlockLines = targetNumBlockLines;
        this.deltaNumLines = deltaNumLines;
        this.blockEncoder = blockEncoder;
        this.blockDecoder = blockDecoder;
        this.dictionaryOnHeap = dictionaryOnHeap;
    }

    public override FieldsConsumer FieldsConsumer(SegmentWriteState state)
    {
        PostingsWriterBase postingsWriter = new Lucene104PostingsWriter(state);
        try
        {
            return CreateUniformSplitTermsWriter(postingsWriter, state, targetNumBlockLines, deltaNumLines, blockEncoder);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, postingsWriter);
            throw;
        }
    }

    public override FieldsProducer FieldsProducer(SegmentReadState state)
    {
        PostingsReaderBase postingsReader = new Lucene104PostingsReader(state);
        try
        {
            return CreateUniformSplitTermsReader(postingsReader, state, blockDecoder);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, postingsReader);
            throw;
        }
    }

    protected virtual FieldsConsumer CreateUniformSplitTermsWriter(PostingsWriterBase postingsWriter, SegmentWriteState state, int targetNumBlockLines, int deltaNumLines, BlockEncoder blockEncoder)
    {
        return new UniformSplitTermsWriter(postingsWriter, state, targetNumBlockLines, deltaNumLines, blockEncoder);
    }

    protected virtual FieldsProducer CreateUniformSplitTermsReader(PostingsReaderBase postingsReader, SegmentReadState state, BlockDecoder blockDecoder)
    {
        return new UniformSplitTermsReader(postingsReader, state, blockDecoder, dictionaryOnHeap);
    }

    private static void ValidateBlockEncoder(BlockEncoder blockEncoder, BlockDecoder blockDecoder)
    {
        if (blockEncoder != null && blockDecoder == null || blockEncoder == null && blockDecoder != null)
        {
            throw new ArgumentException("Invalid blockEncoder=" + blockEncoder + " and blockDecoder=" + blockDecoder + ", both must be null or both must be non-null");
        }
    }
}
