using static Org.Apache.Lucene.Codecs.Lucene912.Lucene912PostingsFormat;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Lucene912;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Codecs.Uniformsplit;
public class DeltaBaseTermStateSerializer : Accountable
{
    private static readonly long RAM_USAGE = RamUsageEstimator.ShallowSizeOfInstance(typeof(DeltaBaseTermStateSerializer));
    private static readonly long INT_BLOCK_TERM_STATE_RAM_USAGE = RamUsageEstimator.ShallowSizeOfInstance(typeof(Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState));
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

    /// <summary>
    /// </summary>
    /// <returns>The base doc start file pointer. It is the file pointer of the first {@link TermState}
    ///     written after {@link #resetBaseStartFP()} is called.</returns>
    public virtual long GetBaseDocStartFP()
    {
        return baseDocStartFP;
    }

    /// <summary>
    /// </summary>
    /// <returns>The base position start file pointer. It is the file pointer of the first {@link
    ///     TermState} written after {@link #resetBaseStartFP()} is called.</returns>
    public virtual long GetBasePosStartFP()
    {
        return basePosStartFP;
    }

    /// <summary>
    /// </summary>
    /// <returns>The base payload start file pointer. It is the file pointer of the first {@link
    ///     TermState} written after {@link #resetBaseStartFP()} is called.</returns>
    public virtual long GetBasePayStartFP()
    {
        return basePayStartFP;
    }

    /// <summary>
    /// Writes a {@link BlockTermState} to the provided {@link DataOutput}.
    /// 
    /// <p>Simpler variant of {@link Lucene912PostingsWriter#encodeTerm(DataOutput, FieldInfo,
    /// BlockTermState, boolean)}.
    /// </summary>
    public virtual void WriteTermState(Org.Apache.Lucene.Store.DataOutput termStatesOutput, FieldInfo fieldInfo, BlockTermState termState)
    {
        IndexOptions indexOptions = fieldInfo.GetIndexOptions();
        bool hasFreqs = indexOptions != IndexOptions.DOCS;
        bool hasPositions = indexOptions.CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) >= 0;
        bool hasOffsets = indexOptions.CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS) >= 0;
        bool hasPayloads = fieldInfo.HasPayloads();
        Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState intTermState = (Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState)(termState);
        termStatesOutput.WriteVInt(intTermState.docFreq);
        if (hasFreqs)
        {
            if (!(intTermState.totalTermFreq >= intTermState.docFreq))
                Debug.Fail("intTermState.totalTermFreq>=intTermState.docFreq");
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
    /// Reads a {@link BlockTermState} from the provided {@link DataInput}.
    /// 
    /// <p>Simpler variant of {@link Lucene912PostingsReader#decodeTerm(DataInput, FieldInfo,
    /// BlockTermState, boolean)}.
    /// </summary>
    /// <param name = "reuse">{@link BlockTermState} to reuse; or null to create a new one.</param>
    public virtual BlockTermState ReadTermState(long baseDocStartFP, long basePosStartFP, long basePayStartFP, Org.Apache.Lucene.Store.DataInput termStatesInput, FieldInfo fieldInfo, BlockTermState reuse)
    {
        IndexOptions indexOptions = fieldInfo.GetIndexOptions();
        bool hasFreqs = indexOptions != IndexOptions.DOCS;
        bool hasPositions = indexOptions.CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) >= 0;
        Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState intTermState = reuse != null ? Reset((Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState)(reuse)) : new Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState();
        intTermState.docFreq = termStatesInput.ReadVInt();
        intTermState.totalTermFreq = hasFreqs ? intTermState.docFreq + termStatesInput.ReadVLong() : intTermState.docFreq;
        if (!(intTermState.totalTermFreq >= intTermState.docFreq))
            Debug.Fail("intTermState.totalTermFreq>=intTermState.docFreq");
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
            bool hasOffsets = indexOptions.CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS) >= 0;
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

    protected virtual Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState Reset(Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState termState)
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

    /// <summary>
    /// </summary>
    /// <returns>The estimated RAM usage of the given {@link TermState}.</returns>
    public static long RamBytesUsed(TermState termState)
    {
        return termState is Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState ? INT_BLOCK_TERM_STATE_RAM_USAGE : RamUsageEstimator.ShallowSizeOf(termState);
    }
}