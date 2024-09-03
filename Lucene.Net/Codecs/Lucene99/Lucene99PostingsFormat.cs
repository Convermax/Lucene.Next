using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Lucene90.Blocktree;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Packed;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Codecs.Lucene99;
public sealed class Lucene99PostingsFormat : PostingsFormat
{
    /// <summary>
    /// Filename extension for document number, frequencies, and skip data. See chapter: <a 
    ///href="#Frequencies">Frequencies and Skip Data</a>
    /// </summary>
    public static readonly string DOC_EXTENSION = "doc";
    /// <summary>
    /// Filename extension for positions. See chapter: <a href="#Positions">Positions</a>
    /// </summary>
    public static readonly string POS_EXTENSION = "pos";
    /// <summary>
    /// Filename extension for payloads and offsets. See chapter: <a href="#Payloads">Payloads and
    /// Offsets</a>
    /// </summary>
    public static readonly string PAY_EXTENSION = "pay";
    /// <summary>
    /// Size of blocks.
    /// </summary>
    public static readonly int BLOCK_SIZE = ForUtil.BLOCK_SIZE;
    /// <summary>
    /// Expert: The maximum number of skip levels. Smaller values result in slightly smaller indexes,
    /// but slower skipping in big posting lists.
    /// </summary>
    internal static readonly int MAX_SKIP_LEVELS = 10;
    internal static readonly string TERMS_CODEC = "Lucene90PostingsWriterTerms";
    internal static readonly string DOC_CODEC = "Lucene99PostingsWriterDoc";
    internal static readonly string POS_CODEC = "Lucene99PostingsWriterPos";
    internal static readonly string PAY_CODEC = "Lucene99PostingsWriterPay";
    // Increment version to change it
    internal static readonly int VERSION_START = 0;
    internal static readonly int VERSION_CURRENT = VERSION_START;
    private readonly int minTermBlockSize;
    private readonly int maxTermBlockSize;
    /// <summary>
    /// Creates {@code Lucene99PostingsFormat} with default settings.
    /// </summary>
    public Lucene99PostingsFormat() : this(Lucene90BlockTreeTermsWriter.DEFAULT_MIN_BLOCK_SIZE, Lucene90BlockTreeTermsWriter.DEFAULT_MAX_BLOCK_SIZE)
    {
    }

    /// <summary>
    /// Creates {@code Lucene99PostingsFormat} with custom values for {@code minBlockSize} and {@code
    /// maxBlockSize} passed to block terms dictionary.
    /// </summary>
    /// <remarks>
    /// @see
    ///     Lucene90BlockTreeTermsWriter#Lucene90BlockTreeTermsWriter(SegmentWriteState,PostingsWriterBase,int,int)
    /// </remarks>
    public Lucene99PostingsFormat(int minTermBlockSize, int maxTermBlockSize) : base("Lucene99")
    {
        Lucene90BlockTreeTermsWriter.ValidateSettings(minTermBlockSize, maxTermBlockSize);
        this.minTermBlockSize = minTermBlockSize;
        this.maxTermBlockSize = maxTermBlockSize;
    }

    public override string ToString()
    {
        return GetName();
    }

    public override FieldsConsumer FieldsConsumer(SegmentWriteState state)
    {
        PostingsWriterBase postingsWriter = new Lucene99PostingsWriter(state);
        bool success = false;
        try
        {
            FieldsConsumer ret = new Lucene90BlockTreeTermsWriter(state, postingsWriter, minTermBlockSize, maxTermBlockSize);
            success = true;
            return ret;
        }
        finally
        {
            if (!success)
            {
                IOUtils.CloseWhileHandlingException(postingsWriter);
            }
        }
    }

    public override FieldsProducer FieldsProducer(SegmentReadState state)
    {
        PostingsReaderBase postingsReader = new Lucene99PostingsReader(state);
        bool success = false;
        try
        {
            FieldsProducer ret = new Lucene90BlockTreeTermsReader(postingsReader, state);
            success = true;
            return ret;
        }
        finally
        {
            if (!success)
            {
                IOUtils.CloseWhileHandlingException(postingsReader);
            }
        }
    }

    /// <summary>
    /// Holds all state required for {@link Lucene99PostingsReader} to produce a {@link
    /// org.apache.lucene.index.PostingsEnum} without re-seeking the terms dict.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public sealed class IntBlockTermState : BlockTermState
    {
        /// <summary>
        /// file pointer to the start of the doc ids enumeration, in {@link #DOC_EXTENSION} file
        /// </summary>
        public long docStartFP;
        /// <summary>
        /// file pointer to the start of the positions enumeration, in {@link #POS_EXTENSION} file
        /// </summary>
        public long posStartFP;
        /// <summary>
        /// file pointer to the start of the payloads enumeration, in {@link #PAY_EXTENSION} file
        /// </summary>
        public long payStartFP;
        /// <summary>
        /// file offset for the start of the skip list, relative to docStartFP, if there are more than
        /// {@link ForUtil#BLOCK_SIZE} docs; otherwise -1
        /// </summary>
        public long skipOffset;
        /// <summary>
        /// file offset for the last position in the last block, if there are more than {@link
        /// ForUtil#BLOCK_SIZE} positions; otherwise -1
        /// 
        /// <p>One might think to use total term frequency to track how many positions are left to read
        /// as we decode the blocks, and decode the last block differently when num_left_positions &lt;
        /// BLOCK_SIZE. Unfortunately this won't work since the tracking will be messed up when we skip
        /// blocks as the skipper will only tell us new position offset (start of block) and number of
        /// positions to skip for that block, without telling us how many positions it has skipped.
        /// </summary>
        public long lastPosBlockOffset;
        /// <summary>
        /// docid when there is a single pulsed posting, otherwise -1. freq is always implicitly
        /// totalTermFreq in this case.
        /// </summary>
        public int singletonDocID;
        /// <summary>
        /// Sole constructor.
        /// </summary>
        public IntBlockTermState()
        {
            skipOffset = -1;
            lastPosBlockOffset = -1;
            singletonDocID = -1;
        }

        public override Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState Clone()
        {
            Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState other = new Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState();
            other.CopyFrom(this);
            return other;
        }

        public override void CopyFrom(TermState _other)
        {
            base.CopyFrom(_other);
            Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState other = (Org.Apache.Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState)(_other);
            docStartFP = other.docStartFP;
            posStartFP = other.posStartFP;
            payStartFP = other.payStartFP;
            lastPosBlockOffset = other.lastPosBlockOffset;
            skipOffset = other.skipOffset;
            singletonDocID = other.singletonDocID;
        }

        public override string ToString()
        {
            return base.ToString() + " docStartFP=" + docStartFP + " posStartFP=" + posStartFP + " payStartFP=" + payStartFP + " lastPosBlockOffset=" + lastPosBlockOffset + " singletonDocID=" + singletonDocID;
        }
    }
}