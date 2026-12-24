using Lucene.Codecs.Hnsw;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util.Hnsw;

namespace Lucene.Codecs.Lucene99;

/// <summary>
/// <para>
/// Lucene 9.9 vector format, which encodes numeric vector values into an associated graph connecting
/// the documents having values. The graph is used to power HNSW search. The format consists of two
/// files, and requires a <see cref="FlatVectorsFormat"/> to store the actual vectors:
///
/// <para><b>.vex (vector index)</b></para>
/// </para>
/// <para>
/// Stores graphs connecting the documents for each field organized as a list of nodes' neighbours
/// as following:
/// </para>
/// <list type="bullet">
/// <item><description>For each level:
///       <list type="bullet">
/// <item><description>For each node:
///             <list type="bullet">
/// <item><description><b>[vint]</b> the number of neighbor nodes</description></item>
/// <item><description><b>array[vint]</b> the delta encoded neighbor ordinals</description></item>
/// </list>
/// <para>
/// </para></description></item>
/// </list></description></item>
/// <item><description>After all levels are encoded, memory offsets for each node's neighbor nodes are appended to
///       the end of the file. The offsets are encoded by <c>Lucene.Util.Packed.DirectMonotonicWriter</c>.</description></item>
/// </list>
///
/// <para><b>.vem (vector metadata) file</b></para>
///
/// <para>
/// For each field:
/// </para>
/// <list type="bullet">
/// <item><description><b>[int32]</b> field number</description></item>
/// <item><description><b>[int32]</b> vector similarity function ordinal</description></item>
/// <item><description><b>[vlong]</b> offset to this field's index in the .vex file</description></item>
/// <item><description><b>[vlong]</b> length of this field's index data, in bytes</description></item>
/// <item><description><b>[vint]</b> dimension of this field's vectors</description></item>
/// <item><description><b>[int]</b> the number of documents having values for this field</description></item>
/// <item><description><b>[vint]</b> the maximum number of connections (neighbours) that each node can have</description></item>
/// <item><description><b>[vint]</b> number of levels in the graph</description></item>
/// <item><description>Graph nodes by level. For each level
///       <list type="bullet">
/// <item><description><b>[vint]</b> the number of nodes on this level</description></item>
/// <item><description><b>array[vint]</b> for levels greater than 0 list of nodes on this level, stored as
///             the level 0th delta encoded nodes' ordinals.</description></item>
/// </list>
/// <para>
/// </para></description></item>
/// </list>
///
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class Lucene99HnswVectorsFormat : KnnVectorsFormat
{
    internal static readonly string META_CODEC_NAME = "Lucene99HnswVectorsFormatMeta";
    internal static readonly string VECTOR_INDEX_CODEC_NAME = "Lucene99HnswVectorsFormatIndex";
    internal static readonly string META_EXTENSION = "vem";
    internal static readonly string VECTOR_INDEX_EXTENSION = "vex";
    public static readonly int VERSION_START = 0;
    public static readonly int VERSION_GROUPVARINT = 1;
    public static readonly int VERSION_CURRENT = VERSION_GROUPVARINT;
    /// <summary>
    /// <para>
    /// A maximum configurable maximum max conn.
    /// </para>
    /// <para>
    /// NOTE: We eagerly populate `float[MAX_CONN*2]` and `int[MAX_CONN*2]`, so exceptionally large
    /// numbers here will use an inordinate amount of heap
    /// </para>
    /// </summary>
    public static readonly int MAXIMUM_MAX_CONN = 512;
    /// <summary>
    /// Default number of maximum connections per node
    /// </summary>
    public static readonly int DEFAULT_MAX_CONN = HnswGraphBuilder.DEFAULT_MAX_CONN;
    /// <summary>
    /// The maximum size of the queue to maintain while searching during graph construction. This
    /// maximum value preserves the ratio of the `DEFAULT_BEAM_WIDTH`/`DEFAULT_MAX_CONN` (i.e. `6.25 *
    /// 16 = 3200`).
    /// </summary>
    public static readonly int MAXIMUM_BEAM_WIDTH = 3200;
    /// <summary>
    /// Default number of the size of the queue maintained while searching during a graph construction.
    /// </summary>
    public static readonly int DEFAULT_BEAM_WIDTH = HnswGraphBuilder.DEFAULT_BEAM_WIDTH;
    /// <summary>
    /// Default to use single-thread merge
    /// </summary>
    public static readonly int DEFAULT_NUM_MERGE_WORKER = 1;
    /// <summary>
    /// <para>
    /// Minimum estimated search effort (in terms of expected visited nodes) required before building
    /// an HNSW graph for a segment.
    /// </para>
    /// <para>
    /// This threshold is compared against the value produced by <c>Lucene.util.hnsw.HnswGraphSearcher.ExpectedVisitedNodes(int, int)</c>, which estimates
    /// how many nodes would be visited during a vector search based on the current graph size and
    /// <c>k</c> (neighbours to find).
    /// </para>
    /// <para>
    /// If the estimated number of visited nodes falls below this threshold, HNSW graph construction
    /// is skipped for that segment - typically for small flushes or low document count segments -
    /// since the overhead of building the graph would outweigh its search benefits.
    /// </para>
    /// <para>
    /// Default: <c>100</c>
    /// </para>
    /// </summary>
    public static readonly int HNSW_GRAPH_THRESHOLD = 100;
    internal static readonly int DIRECT_MONOTONIC_BLOCK_SHIFT = 16;
    /// <summary>
    /// Controls how many of the nearest neighbor candidates are connected to the new node. Defaults to
    /// <see cref="Lucene.Codecs.Lucene99.Lucene99HnswVectorsFormat.DEFAULT_MAX_CONN"/>. See <see cref="HnswGraph"/> for more details.
    /// </summary>
    private readonly int maxConn;
    /// <summary>
    /// The number of candidate neighbors to track while searching the graph for each newly inserted
    /// node. Defaults to <see cref="Lucene.Codecs.Lucene99.Lucene99HnswVectorsFormat.DEFAULT_BEAM_WIDTH"/>. See <see cref="HnswGraph"/>
    /// for details.
    /// </summary>
    private readonly int beamWidth;
    /// <summary>
    /// The format for storing, reading, and merging vectors on disk.
    /// </summary>
    private static readonly FlatVectorsFormat flatVectorsFormat = new Lucene99FlatVectorsFormat(FlatVectorScorerUtil.GetLucene99FlatVectorsScorer());
    private readonly int numMergeWorkers;
    private readonly TaskExecutor mergeExec;
    /// <summary>
    /// The threshold to use to bypass HNSW graph building for tiny segments in terms of k for a graph
    /// i.e. number of docs to match the query (default is <see cref="Lucene.Codecs.Lucene99.Lucene99HnswVectorsFormat.HNSW_GRAPH_THRESHOLD"/>).
    ///
    /// <list type="bullet">
    /// <item><description>0 indicates that the graph is always built.</description></item>
    /// <item><description>0 indicates that the graph needs certain or more nodes before it starts building.</description></item>
    /// <item><description>Negative values aren't allowed.</description></item>
    /// </list>
    /// </summary>
    private readonly int tinySegmentsThreshold;
    private readonly int writeVersion;
    /// <summary>
    /// Constructs a format using default graph construction parameters
    /// </summary>
    public Lucene99HnswVectorsFormat() : this(DEFAULT_MAX_CONN, DEFAULT_BEAM_WIDTH, DEFAULT_NUM_MERGE_WORKER, null, HNSW_GRAPH_THRESHOLD, VERSION_CURRENT)
    {
    }

    /// <summary>
    /// Constructs a format using the given graph construction parameters.
    /// </summary>
    /// <param name = "maxConn">the maximum number of connections to a node in the HNSW graph</param>
    /// <param name = "beamWidth">the size of the queue maintained during graph construction.</param>
    public Lucene99HnswVectorsFormat(int maxConn, int beamWidth) : this(maxConn, beamWidth, DEFAULT_NUM_MERGE_WORKER, null, HNSW_GRAPH_THRESHOLD, VERSION_CURRENT)
    {
    }

    /// <summary>
    /// Constructs a format using the given graph construction parameters.
    /// </summary>
    /// <param name = "maxConn">the maximum number of connections to a node in the HNSW graph</param>
    /// <param name = "beamWidth">the size of the queue maintained during graph construction.</param>
    /// <param name = "tinySegmentsThreshold">the expected number of vector operations to return k nearest
    ///     neighbors of the current graph size</param>
    public Lucene99HnswVectorsFormat(int maxConn, int beamWidth, int tinySegmentsThreshold) : this(maxConn, beamWidth, DEFAULT_NUM_MERGE_WORKER, null, tinySegmentsThreshold, VERSION_CURRENT)
    {
    }

    /// <summary>
    /// Constructs a format using the given graph construction parameters.
    /// </summary>
    /// <param name="maxConn">the maximum number of connections to a node in the HNSW graph</param>
    /// <param name="beamWidth">the size of the queue maintained during graph construction.</param>
    /// <param name="numMergeWorkers">number of workers (threads) that will be used when doing merge. If
    ///     larger than 1, a non-null <see cref="ExecutorService"/> must be passed as mergeExec</param>
    /// <param name="mergeExec">the <see cref="ExecutorService"/> that will be used by ALL vector writers that are
    ///     generated by this format to do the merge. If null, the configured <c>MergeScheduler.GetIntraMergeExecutor(MergePolicy.OneMerge)</c> is used.</param>
    public Lucene99HnswVectorsFormat(int maxConn, int beamWidth, int numMergeWorkers, ExecutorService mergeExec) : this(maxConn, beamWidth, numMergeWorkers, mergeExec, HNSW_GRAPH_THRESHOLD, VERSION_CURRENT)
    {
    }

    /// <summary>
    /// Constructs a format using the given graph construction parameters. (This is a Test-Only
    /// Constructor)
    /// </summary>
    /// <param name="maxConn">the maximum number of connections to a node in the HNSW graph</param>
    /// <param name="beamWidth">the size of the queue maintained during graph construction.</param>
    /// <param name="numMergeWorkers">number of workers (threads) that will be used when doing merge. If
    ///     larger than 1, a non-null <see cref="ExecutorService"/> must be passed as mergeExec</param>
    /// <param name="mergeExec">the <see cref="ExecutorService"/> that will be used by ALL vector writers that are
    ///     generated by this format to do the merge. If null, the configured <c>MergeScheduler.GetIntraMergeExecutor(MergePolicy.OneMerge)</c> is used.</param>
    /// <param name="tinySegmentsThreshold">the expected number of vector operations to return k nearest
    ///     neighbors of the current graph size</param>
    public Lucene99HnswVectorsFormat(int maxConn, int beamWidth, int numMergeWorkers, ExecutorService mergeExec, int tinySegmentsThreshold) : this(maxConn, beamWidth, numMergeWorkers, mergeExec, tinySegmentsThreshold, VERSION_CURRENT)
    {
    }

    /// <summary>
    /// Constructs a format using the given graph construction parameters.
    /// </summary>
    /// <param name="maxConn">the maximum number of connections to a node in the HNSW graph</param>
    /// <param name="beamWidth">the size of the queue maintained during graph construction.</param>
    /// <param name="numMergeWorkers">number of workers (threads) that will be used when doing merge. If
    ///     larger than 1, a non-null <see cref="ExecutorService"/> must be passed as mergeExec</param>
    /// <param name="mergeExec">the <see cref="ExecutorService"/> that will be used by ALL vector writers that are
    ///     generated by this format to do the merge. If null, the configured <c>MergeScheduler.GetIntraMergeExecutor(MergePolicy.OneMerge)</c> is used.</param>
    /// <param name="tinySegmentsThreshold">the expected number of vector operations to return k nearest
    ///     neighbors of the current graph size</param>
    /// <param name="writeVersion">the version used for the writer to encode docID's (VarInt=0, GroupVarInt=1)</param>
    internal Lucene99HnswVectorsFormat(int maxConn, int beamWidth, int numMergeWorkers, ExecutorService mergeExec, int tinySegmentsThreshold, int writeVersion) : base("Lucene99HnswVectorsFormat")
    {
        if (maxConn <= 0 || maxConn > MAXIMUM_MAX_CONN)
        {
            throw new ArgumentException("maxConn must be positive and less than or equal to " + MAXIMUM_MAX_CONN + "; maxConn=" + maxConn);
        }

        if (beamWidth <= 0 || beamWidth > MAXIMUM_BEAM_WIDTH)
        {
            throw new ArgumentException("beamWidth must be positive and less than or equal to " + MAXIMUM_BEAM_WIDTH + "; beamWidth=" + beamWidth);
        }

        this.maxConn = maxConn;
        this.beamWidth = beamWidth;
        this.tinySegmentsThreshold = tinySegmentsThreshold;
        this.writeVersion = writeVersion;
        if (numMergeWorkers == 1 && mergeExec != null)
        {
            throw new ArgumentException("No executor service is needed as we'll use single thread to merge");
        }

        this.numMergeWorkers = numMergeWorkers;
        if (mergeExec != null)
        {
            this.mergeExec = new TaskExecutor(mergeExec);
        }
        else
        {
            this.mergeExec = null;
        }
    }

    public override KnnVectorsWriter FieldsWriter(SegmentWriteState state)
    {
        return new Lucene99HnswVectorsWriter(state, maxConn, beamWidth, flatVectorsFormat, flatVectorsFormat.FieldsWriter(state), numMergeWorkers, mergeExec, tinySegmentsThreshold, writeVersion);
    }

    public override KnnVectorsReader FieldsReader(SegmentReadState state)
    {
        return new Lucene99HnswVectorsReader(state, flatVectorsFormat.FieldsReader(state.WithHints(FileTypeHint.DATA, FileDataHint.KNN_VECTORS, DataAccessHint.RANDOM)));
    }

    public override int GetMaxDimensions(string fieldName)
    {
        return 1024;
    }

    public override string ToString()
    {
        return "Lucene99HnswVectorsFormat(name=Lucene99HnswVectorsFormat, maxConn=" + maxConn + ", beamWidth=" + beamWidth + ", tinySegmentsThreshold=" + tinySegmentsThreshold + ", flatVectorFormat=" + flatVectorsFormat + ")";
    }
}
