using Lucene.Store;
using Lucene.Index;
using Lucene.Util;
using static Lucene.Codecs.Lucene104.Lucene104PostingsFormat;

namespace Lucene.Codecs.UniformSplit;

/// <summary>
/// <para>
/// <see cref="TermState"/> serializer which encodes each file pointer as a delta relative to a base file
/// pointer. It differs from <see cref="Lucene.Codecs.Lucene104.Lucene104PostingsWriter.EncodeTerm"/> which encodes each file
/// pointer as a delta relative to the previous file pointer.
/// </para>
/// <para>
/// It automatically sets the base file pointer to the first valid file pointer for doc start FP,
/// pos start FP, pay start FP. These base file pointers have to be reset
/// by the caller before starting to write a new block.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class DeltaBaseTermStateSerializer : IAccountable
{
    private static readonly long RAM_USAGE = RamUsageEstimator.ShallowSizeOfInstance(typeof(DeltaBaseTermStateSerializer));
    private static readonly long INT_BLOCK_TERM_STATE_RAM_USAGE = RamUsageEstimator.ShallowSizeOfInstance(typeof(IntBlockTermState));
    protected long baseDocStartFP;
    protected long basePosStartFP;
    protected long basePayStartFP;
    public DeltaBaseTermStateSerializer()
    {
        ResetBaseStartFP();
    }

    /// <summary>
    /// Resets the base file pointers to 0. This method has to be called before starting to write a new
    /// block.
    /// </summary>
    public virtual void ResetBaseStartFP()
    {
        this.baseDocStartFP = 0;
        this.basePosStartFP = 0;
        this.basePayStartFP = 0;
    }

    /// <returns>The base doc start file pointer. It is the file pointer of the first <see cref="TermState"/>
    ///     written after <see cref="ResetBaseStartFP()"/> is called.</returns>
    public virtual long GetBaseDocStartFP()
    {
        return baseDocStartFP;
    }

    /// <returns>The base position start file pointer. It is the file pointer of the first <see cref="TermState"/> written after <see cref="ResetBaseStartFP()"/> is called.</returns>
    public virtual long GetBasePosStartFP()
    {
        return basePosStartFP;
    }

    /// <returns>The base payload start file pointer. It is the file pointer of the first <see cref="TermState"/> written after <see cref="ResetBaseStartFP()"/> is called.</returns>
    public virtual long GetBasePayStartFP()
    {
        return basePayStartFP;
    }

    /// <summary>
    /// <para>
    /// Writes a <see cref="Lucene.Codecs.BlockTermState"/> to the provided <see cref="DataOutput"/>.
    /// </para>
    /// <para>
    /// Simpler variant of <see cref="Lucene.Codecs.Lucene104.Lucene104PostingsWriter.EncodeTerm(DataOutput, FieldInfo, BlockTermState, bool)"/>.
    /// </para>
    /// </summary>
    public virtual void WriteTermState(DataOutput termStatesOutput, FieldInfo fieldInfo, BlockTermState termState)
    {
        IndexOptions indexOptions = fieldInfo.GetIndexOptions();
        bool hasFreqs = indexOptions != IndexOptions.DOCS;
        bool hasPositions = indexOptions.Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
        bool hasOffsets = indexOptions.Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
        bool hasPayloads = fieldInfo.HasPayloads();
        IntBlockTermState intTermState = (IntBlockTermState)termState;
        termStatesOutput.WriteVInt(intTermState.docFreq);
        if (hasFreqs)
        {
            if (Asserts.Enabled && !(intTermState.totalTermFreq >= intTermState.docFreq))
                throw new InvalidOperationException("intTermState.totalTermFreq>=intTermState.docFreq");
            termStatesOutput.WriteVLong(intTermState.totalTermFreq - intTermState.docFreq);
        }

        if (intTermState.singletonDocID != -1)
        {
            termStatesOutput.WriteVInt(intTermState.singletonDocID);
        }
        else
        {
            if (baseDocStartFP == 0)
            {
                baseDocStartFP = intTermState.docStartFP;
            }

            termStatesOutput.WriteVLong(intTermState.docStartFP - baseDocStartFP);
        }

        if (hasPositions)
        {
            if (basePosStartFP == 0)
            {
                basePosStartFP = intTermState.posStartFP;
            }

            termStatesOutput.WriteVLong(intTermState.posStartFP - basePosStartFP);
            if (hasPayloads || hasOffsets)
            {
                if (basePayStartFP == 0)
                {
                    basePayStartFP = intTermState.payStartFP;
                }

                termStatesOutput.WriteVLong(intTermState.payStartFP - basePayStartFP);
            }

            if (intTermState.lastPosBlockOffset != -1)
            {
                termStatesOutput.WriteVLong(intTermState.lastPosBlockOffset);
            }
        }
    }

    /// <summary>
    /// <para>
    /// Reads a <see cref="Lucene.Codecs.BlockTermState"/> from the provided <see cref="DataInput"/>.
    /// </para>
    /// <para>
    /// Simpler variant of <see cref="Lucene.Codecs.Lucene104.Lucene104PostingsReader.DecodeTerm(DataInput, FieldInfo, BlockTermState, bool)"/>.
    /// </para>
    /// </summary>
    /// <param name="reuse"><see cref="Lucene.Codecs.BlockTermState"/> to reuse; or null to create a new one.</param>
    public virtual BlockTermState ReadTermState(long baseDocStartFP, long basePosStartFP, long basePayStartFP, DataInput termStatesInput, FieldInfo fieldInfo, BlockTermState reuse)
    {
        IndexOptions indexOptions = fieldInfo.GetIndexOptions();
        bool hasFreqs = indexOptions != IndexOptions.DOCS;
        bool hasPositions = indexOptions.Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
        IntBlockTermState intTermState = reuse != null ? Reset((IntBlockTermState)reuse) : new IntBlockTermState();
        intTermState.docFreq = termStatesInput.ReadVInt();
        intTermState.totalTermFreq = hasFreqs ? intTermState.docFreq + termStatesInput.ReadVLong() : intTermState.docFreq;
        if (Asserts.Enabled && !(intTermState.totalTermFreq >= intTermState.docFreq))
            throw new InvalidOperationException("intTermState.totalTermFreq>=intTermState.docFreq");
        if (intTermState.docFreq == 1)
        {
            intTermState.singletonDocID = termStatesInput.ReadVInt();
        }
        else
        {
            intTermState.docStartFP = baseDocStartFP + termStatesInput.ReadVLong();
        }

        if (hasPositions)
        {
            intTermState.posStartFP = basePosStartFP + termStatesInput.ReadVLong();
            bool hasOffsets = indexOptions.Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
            if (hasOffsets || fieldInfo.HasPayloads())
            {
                intTermState.payStartFP = basePayStartFP + termStatesInput.ReadVLong();
            }

            if (intTermState.totalTermFreq > BLOCK_SIZE)
            {
                intTermState.lastPosBlockOffset = termStatesInput.ReadVLong();
            }
        }

        return intTermState;
    }

    protected virtual IntBlockTermState Reset(IntBlockTermState termState)
    {
        // OrdTermState.
        termState.ord = 0;
        // BlockTermState.
        termState.docFreq = 0;
        termState.totalTermFreq = 0;
        termState.termBlockOrd = 0;
        termState.blockFilePointer = 0;
        // IntBlockTermState.
        termState.docStartFP = 0;
        termState.posStartFP = 0;
        termState.payStartFP = 0;
        termState.lastPosBlockOffset = -1;
        termState.singletonDocID = -1;
        return termState;
    }

    public virtual long RamBytesUsed()
    {
        return RAM_USAGE;
    }

    /// <returns>The estimated RAM usage of the given <see cref="TermState"/>.</returns>
    public static long RamBytesUsed(TermState termState)
    {
        return termState is IntBlockTermState ? INT_BLOCK_TERM_STATE_RAM_USAGE : RamUsageEstimator.ShallowSizeOf(termState);
    }
}
