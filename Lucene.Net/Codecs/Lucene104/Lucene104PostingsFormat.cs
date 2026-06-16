using Lucene.Codecs;
using Lucene.Codecs.Lucene103.Blocktree;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Packed;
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

namespace Lucene.Codecs.Lucene104;
public sealed class Lucene104PostingsFormat : PostingsFormat
{
    /// <summary>
    /// Filename extension for some small metadata about how postings are encoded.
    /// </summary>
    public static readonly string META_EXTENSION = "psm";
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
    internal static readonly int BLOCK_MASK = BLOCK_SIZE - 1;
    /// <summary>
    /// We insert skip data on every block and every SKIP_FACTOR=32 blocks.
    /// </summary>
    public static readonly int LEVEL1_FACTOR = 32;
    /// <summary>
    /// Total number of docs covered by level 1 skip data: 32 * 256 = 8,192
    /// </summary>
    public static readonly int LEVEL1_NUM_DOCS = LEVEL1_FACTOR * BLOCK_SIZE;
    internal static readonly int LEVEL1_MASK = LEVEL1_NUM_DOCS - 1;
    /// <summary>
    /// Return the class that implements {@link ImpactsEnum} in this {@link PostingsFormat}. This is
    /// internally used to help the JVM make good inlining decisions.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public static Type GetImpactsEnumImpl()
    {
        return typeof(Lucene104PostingsReader.BlockPostingsEnum);
    }

    internal static readonly string TERMS_CODEC = "Lucene104PostingsWriterTerms";
    internal static readonly string META_CODEC = "Lucene104PostingsWriterMeta";
    internal static readonly string DOC_CODEC = "Lucene104PostingsWriterDoc";
    internal static readonly string POS_CODEC = "Lucene104PostingsWriterPos";
    internal static readonly string PAY_CODEC = "Lucene104PostingsWriterPay";
    internal static readonly int VERSION_START = 0;
    internal static readonly int VERSION_CURRENT = VERSION_START;
    private readonly int version;
    private readonly int minTermBlockSize;
    private readonly int maxTermBlockSize;
    /// <summary>
    /// Creates {@code Lucene104PostingsFormat} with default settings.
    /// </summary>
    public Lucene104PostingsFormat() : this(Lucene103BlockTreeTermsWriter.DEFAULT_MIN_BLOCK_SIZE, Lucene103BlockTreeTermsWriter.DEFAULT_MAX_BLOCK_SIZE)
    {
    }

    /// <summary>
    /// Creates {@code Lucene104PostingsFormat} with custom values for {@code minBlockSize} and {@code
    /// maxBlockSize} passed to block terms dictionary.
    /// </summary>
    /// <remarks>
    /// @see
    ///     Lucene103BlockTreeTermsWriter#Lucene103BlockTreeTermsWriter(SegmentWriteState,PostingsWriterBase,int,int)
    /// </remarks>
    public Lucene104PostingsFormat(int minTermBlockSize, int maxTermBlockSize) : this(minTermBlockSize, maxTermBlockSize, VERSION_CURRENT)
    {
    }

    /// <summary>
    /// Expert constructor that allows setting the version.
    /// </summary>
    public Lucene104PostingsFormat(int minTermBlockSize, int maxTermBlockSize, int version) : base("Lucene104")
    {
        if (version < VERSION_START || version > VERSION_CURRENT)
        {
            throw new ArgumentException("Version out of range: " + version);
        }

        this.version = version;
        Lucene103BlockTreeTermsWriter.ValidateSettings(minTermBlockSize, maxTermBlockSize);
        this.minTermBlockSize = minTermBlockSize;
        this.maxTermBlockSize = maxTermBlockSize;
    }

    public override FieldsConsumer FieldsConsumer(SegmentWriteState state)
    {
        PostingsWriterBase postingsWriter = new Lucene104PostingsWriter(state, version);
        try
        {
            return new Lucene103BlockTreeTermsWriter(state, postingsWriter, minTermBlockSize, maxTermBlockSize);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, postingsWriter);
            throw t;
        }
    }

    public override FieldsProducer FieldsProducer(SegmentReadState state)
    {
        PostingsReaderBase postingsReader = new Lucene104PostingsReader(state);
        try
        {
            return new Lucene103BlockTreeTermsReader(postingsReader, state);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, postingsReader);
            throw t;
        }
    }

    /// <summary>
    /// Holds all state required for {@link Lucene104PostingsReader} to produce a {@link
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
            lastPosBlockOffset = -1;
            singletonDocID = -1;
        }

        public override Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState Clone()
        {
            Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState other = new Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState();
            other.CopyFrom(this);
            return other;
        }

        public override void CopyFrom(TermState _other)
        {
            base.CopyFrom(_other);
            Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState other = (Lucene.Codecs.Lucene99.Lucene99PostingsFormat.IntBlockTermState)(_other);
            docStartFP = other.docStartFP;
            posStartFP = other.posStartFP;
            payStartFP = other.payStartFP;
            lastPosBlockOffset = other.lastPosBlockOffset;
            singletonDocID = other.singletonDocID;
        }

        public override string ToString()
        {
            return base.ToString() + " docStartFP=" + docStartFP + " posStartFP=" + posStartFP + " payStartFP=" + payStartFP + " lastPosBlockOffset=" + lastPosBlockOffset + " singletonDocID=" + singletonDocID;
        }
    }
}