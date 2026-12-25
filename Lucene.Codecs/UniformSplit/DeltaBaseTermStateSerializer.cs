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
    private static readonly long RamUsage = RamUsageEstimator.ShallowSizeOfInstance(typeof(DeltaBaseTermStateSerializer));
    private static readonly long IntBlockTermStateRamUsage = RamUsageEstimator.ShallowSizeOfInstance(typeof(IntBlockTermState));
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
    public virtual long BaseDocStartFP => baseDocStartFP;

    /// <returns>The base position start file pointer. It is the file pointer of the first <see cref="TermState"/> written after <see cref="ResetBaseStartFP()"/> is called.</returns>
    public virtual long BasePosStartFP => basePosStartFP;

    /// <returns>The base payload start file pointer. It is the file pointer of the first <see cref="TermState"/> written after <see cref="ResetBaseStartFP()"/> is called.</returns>
    public virtual long BasePayStartFP => basePayStartFP;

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
        IndexOptions indexOptions = fieldInfo.IndexOptions;
        bool hasFreqs = indexOptions != IndexOptions.Docs;
        bool hasPositions = indexOptions.Subsumes(IndexOptions.DocsAndFreqsAndPositions);
        bool hasOffsets = indexOptions.Subsumes(IndexOptions.DocsAndFreqsAndPositionsAndOffsets);
        bool hasPayloads = fieldInfo.HasPayloads;
        IntBlockTermState intTermState = (IntBlockTermState)termState;
        termStatesOutput.WriteVInt(intTermState.DocFreq);
        if (hasFreqs)
        {
            if (Asserts.Enabled && !(intTermState.TotalTermFreq >= intTermState.DocFreq))
                throw new InvalidOperationException("intTermState.totalTermFreq>=intTermState.docFreq");
            termStatesOutput.WriteVLong(intTermState.TotalTermFreq - intTermState.DocFreq);
        }

        if (intTermState.SingletonDocID != -1)
        {
            termStatesOutput.WriteVInt(intTermState.SingletonDocID);
        }
        else
        {
            if (baseDocStartFP == 0)
            {
                baseDocStartFP = intTermState.DocStartFP;
            }

            termStatesOutput.WriteVLong(intTermState.DocStartFP - baseDocStartFP);
        }

        if (hasPositions)
        {
            if (basePosStartFP == 0)
            {
                basePosStartFP = intTermState.PosStartFP;
            }

            termStatesOutput.WriteVLong(intTermState.PosStartFP - basePosStartFP);
            if (hasPayloads || hasOffsets)
            {
                if (basePayStartFP == 0)
                {
                    basePayStartFP = intTermState.PayStartFP;
                }

                termStatesOutput.WriteVLong(intTermState.PayStartFP - basePayStartFP);
            }

            if (intTermState.LastPosBlockOffset != -1)
            {
                termStatesOutput.WriteVLong(intTermState.LastPosBlockOffset);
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
        IndexOptions indexOptions = fieldInfo.IndexOptions;
        bool hasFreqs = indexOptions != IndexOptions.Docs;
        bool hasPositions = indexOptions.Subsumes(IndexOptions.DocsAndFreqsAndPositions);
        IntBlockTermState intTermState = reuse != null ? Reset((IntBlockTermState)reuse) : new IntBlockTermState();
        intTermState.DocFreq = termStatesInput.ReadVInt();
        intTermState.TotalTermFreq = hasFreqs ? intTermState.DocFreq + termStatesInput.ReadVLong() : intTermState.DocFreq;
        if (Asserts.Enabled && !(intTermState.TotalTermFreq >= intTermState.DocFreq))
            throw new InvalidOperationException("intTermState.totalTermFreq>=intTermState.docFreq");
        if (intTermState.DocFreq == 1)
        {
            intTermState.SingletonDocID = termStatesInput.ReadVInt();
        }
        else
        {
            intTermState.DocStartFP = baseDocStartFP + termStatesInput.ReadVLong();
        }

        if (hasPositions)
        {
            intTermState.PosStartFP = basePosStartFP + termStatesInput.ReadVLong();
            bool hasOffsets = indexOptions.Subsumes(IndexOptions.DocsAndFreqsAndPositionsAndOffsets);
            if (hasOffsets || fieldInfo.HasPayloads)
            {
                intTermState.PayStartFP = basePayStartFP + termStatesInput.ReadVLong();
            }

            if (intTermState.TotalTermFreq > BlockSize)
            {
                intTermState.LastPosBlockOffset = termStatesInput.ReadVLong();
            }
        }

        return intTermState;
    }

    protected virtual IntBlockTermState Reset(IntBlockTermState termState)
    {
        // OrdTermState.
        termState.Ord = 0;
        // BlockTermState.
        termState.DocFreq = 0;
        termState.TotalTermFreq = 0;
        termState.TermBlockOrd = 0;
        termState.BlockFilePointer = 0;
        // IntBlockTermState.
        termState.DocStartFP = 0;
        termState.PosStartFP = 0;
        termState.PayStartFP = 0;
        termState.LastPosBlockOffset = -1;
        termState.SingletonDocID = -1;
        return termState;
    }

    public virtual long RamBytesUsed => RamUsage;

    /// <returns>The estimated RAM usage of the given <see cref="TermState"/>.</returns>
    public static long GetRamBytesUsed(TermState termState)
    {
        return termState is IntBlockTermState ? IntBlockTermStateRamUsage : RamUsageEstimator.ShallowSizeOf(termState);
    }
}
