using Lucene.Store;
using Lucene.Util;

namespace Lucene.Codecs.UniformSplit.SharedTerms;

/// <summary>
/// <para>
/// Writes terms blocks with the Shared Terms format.
/// </para>
/// <para>
/// As defined in <see cref="STUniformSplitTermsWriter"/>, all the fields terms are shared in the same
/// dictionary. Each block line contains a term and all the fields <c>Lucene.Index.TermState</c>s for this term.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class STBlockWriter : BlockWriter
{
    protected readonly HashSet<FieldMetadata> fieldsInBlock;
    public STBlockWriter(IndexOutput blockOutput, int targetNumBlockLines, int deltaNumLines, BlockEncoder blockEncoder) : base(blockOutput, targetNumBlockLines, deltaNumLines, blockEncoder)
    {
        fieldsInBlock = new HashSet<FieldMetadata>();
    }

    /// <summary>
    /// <para>
    /// Adds a new <see cref="Lucene.Codecs.UniformSplit.BlockLine"/> term for the current field.
    /// </para>
    /// <para>
    /// This method determines whether the new term is part of the current block, or if it is part
    /// of the next block. In the latter case, a new block is started (including one or more of the
    /// lastly added lines), the current block is written to the block file, and the current block key
    /// is added to the <c>lucene.codecs.uniformsplit.IndexDictionary.Builder</c>.
    /// </para>
    /// </summary>
    /// <param name="term">The block line term. The <see cref="BytesRef"/> instance is used directly, the caller is
    ///     responsible to make a deep copy if needed. This is required because we keep a list of block
    ///     lines until we decide to write the current block, and each line must have a different term
    ///     instance.</param>
    /// <param name="termStates">Block line details for all fields in the line.</param>
    /// <param name="dictionaryBuilder">to which the block keys are added.</param>
    public virtual void AddLine(BytesRef term, IList<FieldMetadataTermState> termStates, IIndexDictionary.IBuilder dictionaryBuilder)
    {
        if (termStates.IsEmpty())
        {
            return;
        }

        int mdpLength = TermBytes.ComputeMdpLength(lastTerm, term);
        blockLines.Add(new STBlockLine(new TermBytes(mdpLength, term), termStates));
        lastTerm = term;
        if (blockLines.Count >= targetNumBlockLines + deltaNumLines)
        {
            SplitAndWriteBlock(dictionaryBuilder);
        }
    }

    internal override void FinishLastBlock(IIndexDictionary.IBuilder dictionaryBuilder)
    {
        // Make this method accessible to package.
        base.FinishLastBlock(dictionaryBuilder);
    }

    protected override BlockLine.Serializer CreateBlockLineSerializer()
    {
        return new STBlockLine.Serializer();
    }

    protected override void WriteBlockLine(bool isIncrementalEncodingSeed, BlockLine line, BlockLine previousLine)
    {
        blockLineWriter.WriteLine(blockLinesWriteBuffer, line, previousLine, checked((int)termStatesWriteBuffer.Size()), isIncrementalEncodingSeed);
        ((STBlockLine.Serializer)blockLineWriter).WriteLineTermStates(termStatesWriteBuffer, (STBlockLine)line, termStateSerializer);
        ((STBlockLine)line).CollectFields(fieldsInBlock);
    }

    protected override void UpdateFieldMetadata(long blockStartFP)
    {
        if (Asserts.Enabled && !(!fieldsInBlock.IsEmpty()))
            throw new InvalidOperationException("!fieldsInBlock.IsEmpty()");
        foreach (FieldMetadata fieldMetadata in fieldsInBlock)
        {
            if (fieldMetadata.GetFirstBlockStartFP() == -1)
            {
                fieldMetadata.SetFirstBlockStartFP(blockStartFP);
            }

            fieldMetadata.SetLastBlockStartFP(blockStartFP);
        }

        fieldsInBlock.Clear();
    }
}
