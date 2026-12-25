using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene99;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util.Quantization;
using static Lucene.Util.Quantization.OptimizedScalarQuantizer;

namespace Lucene.Codecs.Lucene104;

/// <summary>
/// <para>
/// The quantization format used here is a per-vector optimized scalar quantization. These ideas are
/// evolutions of LVQ proposed in <see href="https://arxiv.org/abs/2304.04759">Similarity search in the
/// blink of an eye with compressed indices</see> by Cecilia Aguerrebere et al., the previous work on
/// globally optimized scalar quantization in Apache Lucene, and <see href="https://arxiv.org/abs/1908.10396">Accelerating Large-Scale Inference with Anisotropic
/// Vector Quantization</see> by Ruiqi Guo et. al. Also see <c>Lucene.Util.Quantization.OptimizedScalarQuantizer</c>. Some of key features are:
/// </para>
/// <list type="bullet">
/// <item><description>Estimating the distance between two vectors using their centroid centered distance. This
///       requires some additional corrective factors, but allows for centroid centering to occur.</description></item>
/// <item><description>Optimized scalar quantization to single bit level of centroid centered vectors.</description></item>
/// <item><description>Asymmetric quantization of vectors, where query vectors are quantized to half-byte (4 bits)
///       precision (normalized to the centroid) and then compared directly against the single bit
///       quantized vectors in the index.</description></item>
/// <item><description>Transforming the half-byte quantized query vectors in such a way that the comparison with
///       single bit vectors can be done with bit arithmetic.</description></item>
/// </list>
/// <para>
/// A previous work related to improvements over regular LVQ is <see href="https://arxiv.org/abs/2409.09913">Practical and Asymptotically Optimal Quantization of
/// High-Dimensional Vectors in Euclidean Space for Approximate Nearest Neighbor Search</see> by
/// Jianyang Gao, et. al.
/// </para>
/// <para>
/// The format is stored within two files:
///
/// <para><b>.veq (vector data) file</b></para>
/// </para>
/// <para>
/// Stores the quantized vectors in a flat format. Additionally, it stores each vector's
/// corrective factors. At the end of the file, additional information is stored for vector ordinal
/// to centroid ordinal mapping and sparse vector information.
/// </para>
/// <list type="bullet">
/// <item><description>For each vector:
///       <list type="bullet">
/// <item><description><b>[byte]</b> the quantized values. Each dimension may be up to 8 bits, and multiple
///             dimensions may be packed into a single byte.</description></item>
/// <item><description><b>[float]</b> the optimized quantiles and an additional similarity dependent
///             corrective factor.</description></item>
/// <item><description><b>[int]</b> the sum of the quantized components</description></item>
/// </list>
/// <para>
/// </para></description></item>
/// <item><description>After the vectors, sparse vector information keeping track of monotonic blocks.</description></item>
/// </list>
///
/// <para><b>.vemq (vector metadata) file</b></para>
///
/// <para>
/// Stores the metadata for the vectors. This includes the number of vectors, the number of
/// dimensions, and file offset information.
/// </para>
/// <list type="bullet">
/// <item><description><b>int</b> the field number</description></item>
/// <item><description><b>int</b> the vector encoding ordinal</description></item>
/// <item><description><b>int</b> the vector similarity ordinal</description></item>
/// <item><description><b>vint</b> the vector dimensions</description></item>
/// <item><description><b>vlong</b> the offset to the vector data in the .veq file</description></item>
/// <item><description><b>vlong</b> the length of the vector data in the .veq file</description></item>
/// <item><description><b>vint</b> the number of vectors</description></item>
/// <item><description><b>vint</b> the wire number for ScalarEncoding</description></item>
/// <item><description><b>[float]</b> the centroid</description></item>
/// <item><description><b>float</b> the centroid square magnitude</description></item>
/// <item><description>The sparse vector information, if required, mapping vector ordinal to doc ID</description></item>
/// </list>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class Lucene104ScalarQuantizedVectorsFormat : FlatVectorsFormat
{
    public static readonly string QuantizedVectorComponent = "QVEC";
    public static readonly string FormatName = "Lucene104ScalarQuantizedVectorsFormat";
    internal static readonly int VersionStart = 0;
    internal static readonly int VersionCurrent = VersionStart;
    internal static readonly string MetaCodecName = "Lucene104ScalarQuantizedVectorsFormatMeta";
    internal static readonly string VectorDataCodecName = "Lucene104ScalarQuantizedVectorsFormatData";
    internal static readonly string MetaExtension = "vemq";
    internal static readonly string VectorDataExtension = "veq";
    internal static readonly int DirectMonotonicBlockShift = 16;

    /// <summary>
    /// Writes the corrective terms that follow a quantized record. Index-side records and query-side
    /// records share this layout, so this is the one definition of it.
    /// </summary>
    internal static void WriteCorrections(DataOutput output, OptimizedScalarQuantizer.QuantizationResult corrections)
    {
        output.WriteInt(FloatUtils.FloatToIntBits(corrections.LowerInterval));
        output.WriteInt(FloatUtils.FloatToIntBits(corrections.UpperInterval));
        output.WriteInt(FloatUtils.FloatToIntBits(corrections.AdditionalCorrection));
        output.WriteInt(corrections.QuantizedComponentSum);
    }

    /// <summary>
    /// Packs a quantized query-side record from <c>scratch</c> into <c>dest</c> and writes it with
    /// its corrections. The writer and the reader produce query-side records through this method.
    /// </summary>
    internal static void WriteQueryRecord(DataOutput @out, byte[] scratch, byte[] dest, QuantizationResult corrections)
    {
        OptimizedScalarQuantizer.TransposeHalfByte(scratch, dest);
        @out.WriteBytes(dest, dest.Length);
        WriteCorrections(@out, corrections);
    }

    private static readonly FlatVectorsFormat rawVectorFormat = new Lucene99FlatVectorsFormat(FlatVectorScorerUtil.Lucene99FlatVectorsScorer);
    private static readonly Lucene104ScalarQuantizedVectorScorer scorer = new Lucene104ScalarQuantizedVectorScorer(FlatVectorScorerUtil.Lucene99FlatVectorsScorer);
    private readonly ScalarEncoding encoding;
    private readonly int numMergeWorkers;
    private readonly TaskExecutor mergeExec;

    /// <summary>
    /// Creates a new instance with UnsignedByte encoding.
    /// </summary>
    public Lucene104ScalarQuantizedVectorsFormat() : this(ScalarEncoding.UnsignedByte)
    {
    }

    /// <summary>
    /// Creates a new instance with the chosen quantization encoding.
    /// </summary>
    public Lucene104ScalarQuantizedVectorsFormat(ScalarEncoding encoding) : this(encoding, 1, null)
    {
    }

    /// <summary>
    /// Creates a new instance whose merges quantize vectors on <c>numMergeWorkers</c> tasks, run by
    /// <c>mergeExec</c> or, if that is null, by the merge's intra-merge executor.
    /// </summary>
    internal Lucene104ScalarQuantizedVectorsFormat(ScalarEncoding encoding, int numMergeWorkers, TaskExecutor mergeExec) : base(FormatName)
    {
        this.encoding = encoding;
        this.numMergeWorkers = numMergeWorkers;
        this.mergeExec = mergeExec;
    }

    public override FlatVectorsWriter GetFieldsWriter(SegmentWriteState state)
    {
        return new Lucene104ScalarQuantizedVectorsWriter(state, encoding, rawVectorFormat.GetFieldsWriter(RescoreOnly(state)), scorer, numMergeWorkers, mergeExec);
    }

    public override FlatVectorsReader GetFieldsReader(SegmentReadState state)
    {
        return new Lucene104ScalarQuantizedVectorsReader(state, rawVectorFormat.GetFieldsReader(RescoreOnly(state)), scorer);
    }

    public override int GetMaxDimensions(string fieldName)
    {
        return 1024;
    }

    public override string ToString()
    {
        return "Lucene104ScalarQuantizedVectorsFormat(name=" + FormatName + ", encoding=" + encoding.Name() + ", flatVectorScorer=" + scorer + ", rawVectorFormat=" + rawVectorFormat + ")";
    }

    /// <summary>
    /// The raw vectors are only read back to rescore.
    /// </summary>
    private static SegmentReadState RescoreOnly(SegmentReadState state)
    {
        return new SegmentReadState(state, state.Context.Union(NoReuseHint.Instance));
    }

    private static SegmentWriteState RescoreOnly(SegmentWriteState state)
    {
        return new SegmentWriteState(state, state.Context.Union(NoReuseHint.Instance));
    }
}
