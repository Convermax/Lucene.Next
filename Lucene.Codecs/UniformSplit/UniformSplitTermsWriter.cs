using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using static Lucene.Codecs.UniformSplit.UniformSplitPostingsFormat;

namespace Lucene.Codecs.UniformSplit;

/// <summary>
/// <para>
/// A block-based terms index and dictionary that assigns terms to nearly uniform length blocks. This
/// technique is called Uniform Split.
/// </para>
/// <para>
/// The block construction is driven by two parameters, <c>targetNumBlockLines</c> and <c>deltaNumLines</c>. Each block size (number of terms) is <c>targetNumBlockLines</c>+-<c>deltaNumLines</c>. The algorithm computes the minimal distinguishing prefix (MDP) between each term
/// and its previous term (alphabetically ordered). Then it selects in the neighborhood of the <c>targetNumBlockLines</c>, and within the <c>deltaNumLines</c>, the term with the minimal MDP. This
/// term becomes the first term of the next block and its MDP is the block key. This block key is
/// added to the terms dictionary trie.
/// </para>
/// <para>
/// We call dictionary the trie structure in memory, and block file the disk file containing the
/// block lines, with one term and its corresponding term state details per line.
/// </para>
/// <para>
/// When seeking a term, the dictionary seeks the floor leaf of the trie for the searched term and
/// jumps to the corresponding file pointer in the block file. There, the block terms are scanned for
/// the exact searched term.
/// </para>
/// <para>
/// The terms inside a block do not need to share a prefix. Only the block key is used to find the
/// block from the dictionary trie. And the block key is selected because it is the locally smallest
/// MDP. This makes the dictionary trie very compact.
/// </para>
/// <para>
/// An interesting property of the Uniform Split technique is the very linear balance between
/// memory usage and lookup performance. By decreasing the target block size, the block scan becomes
/// faster, and since there are more blocks, the dictionary trie memory usage increases.
/// Additionally, small blocks are faster to read from disk. A good sweet spot for the target block
/// size is 32 with delta of 3 (10%) (default values). This can be tuned in the constructor.
/// </para>
/// <para>
/// There are additional optimizations:
/// </para>
/// <list type="bullet">
/// <item><description>Each block has a header that allows the lookup to jump directly to the middle term with a
///       fast comparison. This reduces the linear scan by 2 for a small disk size increase.</description></item>
/// <item><description>Each block term is incrementally encoded according to its previous term. This both reduces
///       the disk size and speeds up the block scan.</description></item>
/// <item><description>All term line details (the terms states) are written after all terms. This allows faster
///       term scan without needing to decode the term states.</description></item>
/// <item><description>All file pointers are base-encoded. Their value is relative to the block base file pointer
///       (not to the previous file pointer), this allows to read the term state of any term
///       independently.</description></item>
/// </list>
/// <para>
/// Blocks can be compressed or encrypted with an optional <see cref="BlockEncoder"/> provided in the
/// constructor.
/// </para>
/// <para>
/// The <see cref="UniformSplitPostingsFormat.TERMS_BLOCKS_EXTENSION">block file</see> contains all the term
/// blocks for each field sequentially. It also contains the fields metadata at the end of the file.
/// </para>
/// <para>
/// The <see cref="UniformSplitPostingsFormat.TERMS_DICTIONARY_EXTENSION">dictionary file</see> contains the
/// trie (<c>Lucene.Util.Fst.FST</c> bytes) for each field sequentially.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class UniformSplitTermsWriter : FieldsConsumer
{
    /// <summary>
    /// Default value for the target block size (number of terms per block).
    /// </summary>
    public static readonly int DEFAULT_TARGET_NUM_BLOCK_LINES = 32;
    /// <summary>
    /// Default value for the maximum allowed delta variation of the block size (delta of the number of
    /// terms per block). The block size will be [target block size]+-[allowed delta].
    /// </summary>
    public static readonly int DEFAULT_DELTA_NUM_LINES = (int)(DEFAULT_TARGET_NUM_BLOCK_LINES * 0.1);
    /// <summary>
    /// Upper limit of the block size (maximum number of terms per block).
    /// </summary>
    internal static readonly int MAX_NUM_BLOCK_LINES = 1000;
    protected readonly FieldInfos fieldInfos;
    protected readonly PostingsWriterBase postingsWriter;
    protected readonly int maxDoc;
    protected readonly int targetNumBlockLines;
    protected readonly int deltaNumLines;
    protected readonly BlockEncoder blockEncoder;
    protected readonly FieldMetadata.Serializer fieldMetadataWriter;
    protected readonly IndexOutput blockOutput;
    protected readonly IndexOutput dictionaryOutput;
    /// <summary>
    /// </summary>
    /// <param name = "blockEncoder">Optional block encoder, may be null if none. It can be used for compression
    ///     or encryption.</param>
    public UniformSplitTermsWriter(PostingsWriterBase postingsWriter, SegmentWriteState state, BlockEncoder blockEncoder) : this(postingsWriter, state, DEFAULT_TARGET_NUM_BLOCK_LINES, DEFAULT_DELTA_NUM_LINES, blockEncoder)
    {
    }

    /// <summary>
    /// </summary>
    /// <param name = "blockEncoder">Optional block encoder, may be null if none. It can be used for compression
    ///     or encryption.</param>
    public UniformSplitTermsWriter(PostingsWriterBase postingsWriter, SegmentWriteState state, int targetNumBlockLines, int deltaNumLines, BlockEncoder blockEncoder) : this(postingsWriter, state, targetNumBlockLines, deltaNumLines, blockEncoder, FieldMetadata.Serializer.INSTANCE, NAME, VERSION_CURRENT, TERMS_BLOCKS_EXTENSION, TERMS_DICTIONARY_EXTENSION)
    {
    }

    /// <param name="targetNumBlockLines">Target number of lines per block. Must be strictly greater than 0.
    ///     The parameters can be pre-validated with <see cref="ValidateSettings(int, int)"/>. There is one
    ///     term per block line, with its corresponding details (<c>lucene.index.TermState</c>).</param>
    /// <param name="deltaNumLines">Maximum allowed delta variation of the number of lines per block. Must be
    ///     greater than or equal to 0 and strictly less than <c>targetNumBlockLines</c>. The block
    ///     size will be <c>targetNumBlockLines</c>+-<c>deltaNumLines</c>. The block size must always
    ///     be less than or equal to <see cref="MAX_NUM_BLOCK_LINES"/>.</param>
    /// <param name="blockEncoder">Optional block encoder, may be null if none. It can be used for compression
    ///     or encryption.</param>
    protected UniformSplitTermsWriter(PostingsWriterBase postingsWriter, SegmentWriteState state, int targetNumBlockLines, int deltaNumLines, BlockEncoder blockEncoder, FieldMetadata.Serializer fieldMetadataWriter, string codecName, int versionCurrent, string termsBlocksExtension, string dictionaryExtension)
    {
        ValidateSettings(targetNumBlockLines, deltaNumLines);
        IndexOutput blockOutput = null;
        IndexOutput dictionaryOutput = null;
        try
        {
            this.fieldInfos = state.fieldInfos;
            this.postingsWriter = postingsWriter;
            this.maxDoc = state.segmentInfo.MaxDoc();
            this.targetNumBlockLines = targetNumBlockLines;
            this.deltaNumLines = deltaNumLines;
            this.blockEncoder = blockEncoder;
            this.fieldMetadataWriter = fieldMetadataWriter;
            string termsName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, termsBlocksExtension);
            blockOutput = state.directory.CreateOutput(termsName, state.context);
            CodecUtil.WriteIndexHeader(blockOutput, codecName, versionCurrent, state.segmentInfo.GetId(), state.segmentSuffix);
            string indexName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, dictionaryExtension);
            dictionaryOutput = state.directory.CreateOutput(indexName, state.context);
            CodecUtil.WriteIndexHeader(dictionaryOutput, codecName, versionCurrent, state.segmentInfo.GetId(), state.segmentSuffix);
            postingsWriter.Init(blockOutput, state);
            this.blockOutput = blockOutput;
            this.dictionaryOutput = dictionaryOutput;
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, blockOutput, dictionaryOutput);
            throw;
        }
    }

    /// <summary>
    /// Validates the <see cref="UniformSplitTermsWriter(PostingsWriterBase, SegmentWriteState, int, int, BlockEncoder)">constructor</see> settings.
    /// </summary>
    /// <param name="targetNumBlockLines">Target number of lines per block. Must be strictly greater than 0.</param>
    /// <param name="deltaNumLines">Maximum allowed delta variation of the number of lines per block. Must be
    ///     greater than or equal to 0 and strictly less than <c>targetNumBlockLines</c>.
    ///     Additionally, <c>targetNumBlockLines</c> + <c>deltaNumLines</c> must be less than or
    ///     equal to <see cref="MAX_NUM_BLOCK_LINES"/>.</param>
    internal static void ValidateSettings(int targetNumBlockLines, int deltaNumLines)
    {
        if (targetNumBlockLines <= 0)
        {
            throw new ArgumentException("Invalid negative or nul targetNumBlockLines=" + targetNumBlockLines);
        }

        if (deltaNumLines < 0)
        {
            throw new ArgumentException("Invalid negative deltaNumLines=" + deltaNumLines);
        }

        if (deltaNumLines >= targetNumBlockLines)
        {
            throw new ArgumentException("Invalid too large deltaNumLines=" + deltaNumLines + ", it must be < targetNumBlockLines=" + targetNumBlockLines);
        }

        if (targetNumBlockLines + deltaNumLines > UniformSplitTermsWriter.MAX_NUM_BLOCK_LINES)
        {
            throw new ArgumentException("Invalid (targetNumBlockLines + deltaNumLines)=" + (targetNumBlockLines + deltaNumLines) + ", it must be <= MAX_NUM_BLOCK_LINES=" + UniformSplitTermsWriter.MAX_NUM_BLOCK_LINES);
        }
    }

    public override void Write(Fields fields, NormsProducer normsProducer)
    {
        BlockWriter blockWriter = new BlockWriter(blockOutput, targetNumBlockLines, deltaNumLines, blockEncoder);
        ByteBuffersDataOutput fieldsOutput = new ByteBuffersDataOutput();
        int fieldsNumber = 0;
        foreach (string field in fields)
        {
            Terms terms = fields.Terms(field);
            if (terms != null)
            {
                TermsEnum termsEnum = terms.GetEnumerator();
                FieldInfo fieldInfo = fieldInfos.FieldInfo(field);
                fieldsNumber += WriteFieldTerms(blockWriter, fieldsOutput, termsEnum, fieldInfo, normsProducer);
            }
        }

        WriteFieldsMetadata(fieldsNumber, fieldsOutput);
        CodecUtil.WriteFooter(dictionaryOutput);
    }

    protected virtual void WriteFieldsMetadata(int fieldsNumber, ByteBuffersDataOutput fieldsOutput)
    {
        long fieldsStartPosition = blockOutput.GetFilePointer();
        blockOutput.WriteVInt(fieldsNumber);
        if (blockEncoder == null)
        {
            WriteUnencodedFieldsMetadata(fieldsOutput);
        }
        else
        {
            WriteEncodedFieldsMetadata(fieldsOutput);
        }

        // Must be a fixed length. Read by UniformSplitTermsReader when seeking fields metadata.
        blockOutput.WriteLong(fieldsStartPosition);
        CodecUtil.WriteFooter(blockOutput);
    }

    protected virtual void WriteUnencodedFieldsMetadata(ByteBuffersDataOutput fieldsOutput)
    {
        fieldsOutput.CopyTo(blockOutput);
    }

    protected virtual void WriteEncodedFieldsMetadata(ByteBuffersDataOutput fieldsOutput)
    {
        IWritableBytes encodedBytes = blockEncoder(fieldsOutput.ToDataInput(), fieldsOutput.Size());
        blockOutput.WriteVLong(encodedBytes.Size());
        encodedBytes.WriteTo(blockOutput);
    }

    /// <summary>
    /// </summary>
    /// <returns>1 if the field was written; 0 otherwise.</returns>
    protected virtual int WriteFieldTerms(BlockWriter blockWriter, DataOutput fieldsOutput, TermsEnum termsEnum, FieldInfo fieldInfo, NormsProducer normsProducer)
    {
        FieldMetadata fieldMetadata = new FieldMetadata(fieldInfo, maxDoc);
        fieldMetadata.SetDictionaryStartFP(dictionaryOutput.GetFilePointer());
        postingsWriter.SetField(fieldInfo);
        blockWriter.SetField(fieldMetadata);
        IIndexDictionary.IBuilder dictionaryBuilder = new FSTDictionary.Builder();
        BytesRef lastTerm = null;
        while (termsEnum.Next() != null)
        {
            BlockTermState blockTermState = WritePostingLine(termsEnum, fieldMetadata, normsProducer);
            if (blockTermState != null)
            {
                lastTerm = BytesRef.DeepCopyOf(termsEnum.Term());
                blockWriter.AddLine(lastTerm, blockTermState, dictionaryBuilder);
            }
        }

        // Flush remaining terms.
        blockWriter.FinishLastBlock(dictionaryBuilder);
        if (fieldMetadata.GetNumTerms() > 0)
        {
            fieldMetadata.SetLastTerm(lastTerm);
            fieldMetadataWriter.Write(fieldsOutput, fieldMetadata);
            WriteDictionary(dictionaryBuilder);
            return 1;
        }

        return 0;
    }

    /// <summary>
    /// Writes the posting values for the current term in the given <see cref="TermsEnum"/> and updates the
    /// <see cref="FieldMetadata"/> stats.
    /// </summary>
    /// <returns>the written <see cref="Lucene.Codecs.BlockTermState"/>; or null if none.</returns>
    protected virtual BlockTermState WritePostingLine(TermsEnum termsEnum, FieldMetadata fieldMetadata, NormsProducer normsProducer)
    {
        BlockTermState state = postingsWriter.WriteTerm(termsEnum.Term(), termsEnum, fieldMetadata.GetDocsSeen(), normsProducer);
        if (state == null)
        {
            // No doc for this term.
            return null;
        }

        fieldMetadata.UpdateStats(state);
        return state;
    }

    /// <summary>
    /// Writes the dictionary index (FST) to disk.
    /// </summary>
    protected virtual void WriteDictionary(IIndexDictionary.IBuilder dictionaryBuilder)
    {
        dictionaryBuilder.Build().Write(dictionaryOutput, blockEncoder);
    }

    public override void Dispose()
    {
        IOUtils.Dispose(blockOutput, dictionaryOutput, postingsWriter);
    }
}
