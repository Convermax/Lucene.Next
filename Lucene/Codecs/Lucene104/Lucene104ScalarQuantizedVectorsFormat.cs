using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene99;
using Lucene.Index;
using static Lucene.Util.Quantization.QuantizedByteVectorValues;
using Lucene.Store;
using Lucene.Util.Quantization;
using static Lucene.Util.Quantization.OptimizedScalarQuantizer;
using Lucene.Search;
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
public class Lucene104ScalarQuantizedVectorsFormat : FlatVectorsFormat
{
    public static readonly string QUANTIZED_VECTOR_COMPONENT = "QVEC";
    public static readonly string NAME = "Lucene104ScalarQuantizedVectorsFormat";
    internal static readonly int VERSION_START = 0;
    internal static readonly int VERSION_CURRENT = VERSION_START;
    internal static readonly string META_CODEC_NAME = "Lucene104ScalarQuantizedVectorsFormatMeta";
    internal static readonly string VECTOR_DATA_CODEC_NAME = "Lucene104ScalarQuantizedVectorsFormatData";
    internal static readonly string META_EXTENSION = "vemq";
    internal static readonly string VECTOR_DATA_EXTENSION = "veq";
    internal static readonly int DIRECT_MONOTONIC_BLOCK_SHIFT = 16;

    /// <summary>
    /// Writes the corrective terms that follow a quantized record. Index-side records and query-side
    /// records share this layout, so this is the one definition of it.
    /// </summary>
    internal static void WriteCorrections(DataOutput output, OptimizedScalarQuantizer.QuantizationResult corrections)
    {
        output.WriteInt(FloatUtils.FloatToIntBits(corrections.lowerInterval));
        output.WriteInt(FloatUtils.FloatToIntBits(corrections.upperInterval));
        output.WriteInt(FloatUtils.FloatToIntBits(corrections.additionalCorrection));
        output.WriteInt(corrections.quantizedComponentSum);
    }

    /// <summary>
    /// Packs a quantized query-side record from {@code scratch} into {@code dest} and writes it with
    /// its corrections. The writer and the reader produce query-side records through this method.
    /// </summary>
    internal static void WriteQueryRecord(DataOutput @out, byte[] scratch, byte[] dest, QuantizationResult corrections)
    {
        OptimizedScalarQuantizer.TransposeHalfByte(scratch, dest);
        @out.WriteBytes(dest, dest.Length);
        WriteCorrections(@out, corrections);
    }

    private static readonly FlatVectorsFormat rawVectorFormat = new Lucene99FlatVectorsFormat(FlatVectorScorerUtil.GetLucene99FlatVectorsScorer());
    private static readonly Lucene104ScalarQuantizedVectorScorer scorer = new Lucene104ScalarQuantizedVectorScorer(FlatVectorScorerUtil.GetLucene99FlatVectorsScorer());
    private readonly ScalarEncoding encoding;
    private readonly int numMergeWorkers;
    private readonly TaskExecutor mergeExec;

    /// <summary>
    /// Creates a new instance with UNSIGNED_BYTE encoding.
    /// </summary>
    public Lucene104ScalarQuantizedVectorsFormat() : this(ScalarEncoding.UNSIGNED_BYTE)
    {
    }

    /// <summary>
    /// Creates a new instance with the chosen quantization encoding.
    /// </summary>
    public Lucene104ScalarQuantizedVectorsFormat(ScalarEncoding encoding) : this(encoding, 1, null)
    {
    }

    /// <summary>
    /// Creates a new instance whose merges quantize vectors on {@code numMergeWorkers} tasks, run by
    /// {@code mergeExec} or, if that is null, by the merge's intra-merge executor.
    /// </summary>
    internal Lucene104ScalarQuantizedVectorsFormat(ScalarEncoding encoding, int numMergeWorkers, TaskExecutor mergeExec) : base(NAME)
    {
        this.encoding = encoding;
        this.numMergeWorkers = numMergeWorkers;
        this.mergeExec = mergeExec;
    }

    public override FlatVectorsWriter FieldsWriter(SegmentWriteState state)
    {
        return new Lucene104ScalarQuantizedVectorsWriter(state, encoding, rawVectorFormat.FieldsWriter(RescoreOnly(state)), scorer, numMergeWorkers, mergeExec);
    }

    public override FlatVectorsReader FieldsReader(SegmentReadState state)
    {
        return new Lucene104ScalarQuantizedVectorsReader(state, rawVectorFormat.FieldsReader(RescoreOnly(state)), scorer);
    }

    public override int GetMaxDimensions(string fieldName)
    {
        return 1024;
    }

    public override string ToString()
    {
        return "Lucene104ScalarQuantizedVectorsFormat(name=" + NAME + ", encoding=" + encoding + ", flatVectorScorer=" + scorer + ", rawVectorFormat=" + rawVectorFormat + ")";
    }

    /// <summary>
    /// The raw vectors are only read back to rescore.
    /// </summary>
    private static SegmentReadState RescoreOnly(SegmentReadState state)
    {
        return new SegmentReadState(state, state.context.Union(NoReuseHint.INSTANCE));
    }

    private static SegmentWriteState RescoreOnly(SegmentWriteState state)
    {
        return new SegmentWriteState(state, state.context.Union(NoReuseHint.INSTANCE));
    }
}