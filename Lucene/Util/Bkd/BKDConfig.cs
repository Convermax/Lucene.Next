namespace Lucene.Util.Bkd;

/// <summary>
/// Basic parameters for indexing points on the BKD tree.
/// </summary>
public record BKDConfig : ValidatedRecord
{
    /// <summary>
    /// Default maximum number of point in each leaf block
    /// </summary>
    public static readonly int DEFAULT_MAX_POINTS_IN_LEAF_NODE = 512;
    /// <summary>
    /// Maximum number of index dimensions (2 * max index dimensions)
    /// </summary>
    public static readonly int MAX_DIMS = 16;
    /// <summary>
    /// Maximum number of index dimensions
    /// </summary>
    public static readonly int MAX_INDEX_DIMS = 8;
    private static readonly IList<BKDConfig> DEFAULT_CONFIGS = new List<BKDConfig> { new BKDConfig(1, 1, 2, DEFAULT_MAX_POINTS_IN_LEAF_NODE), new BKDConfig(1, 1, 4, DEFAULT_MAX_POINTS_IN_LEAF_NODE), new BKDConfig(1, 1, 8, DEFAULT_MAX_POINTS_IN_LEAF_NODE), new BKDConfig(1, 1, 16, DEFAULT_MAX_POINTS_IN_LEAF_NODE), new BKDConfig(2, 2, 2, DEFAULT_MAX_POINTS_IN_LEAF_NODE), new BKDConfig(2, 2, 4, DEFAULT_MAX_POINTS_IN_LEAF_NODE), new BKDConfig(2, 2, 8, DEFAULT_MAX_POINTS_IN_LEAF_NODE), new BKDConfig(2, 2, 16, DEFAULT_MAX_POINTS_IN_LEAF_NODE), new BKDConfig(7, 4, 4, DEFAULT_MAX_POINTS_IN_LEAF_NODE) };
    public int numDims;
    public int numIndexDims;
    public int bytesPerDim;
    public int maxPointsInLeafNode;

    /// <summary>
    /// Creates a new BKDConfig.
    /// </summary>
    /// <param name="numDims">How many dimensions we are storing at the leaf (data) node</param>
    /// <param name="numIndexDims">How many dimensions we are indexing in the internal nodes</param>
    /// <param name="bytesPerDim">How many bytes each value in each dimension takes.</param>
    /// <param name="maxPointsInLeafNode">max points allowed on a Leaf block</param>
    public BKDConfig(int numDims, int numIndexDims, int bytesPerDim, int maxPointsInLeafNode)
    {
        // Check inputs are on bounds
        if (numDims < 1 || numDims > MAX_DIMS)
        {
            throw new ArgumentException("numDims must be 1 .. " + MAX_DIMS + " (got: " + numDims + ")");
        }

        if (numIndexDims < 1 || numIndexDims > MAX_INDEX_DIMS)
        {
            throw new ArgumentException("numIndexDims must be 1 .. " + MAX_INDEX_DIMS + " (got: " + numIndexDims + ")");
        }

        if (numIndexDims > numDims)
        {
            throw new ArgumentException("numIndexDims cannot exceed numDims (" + numDims + ") (got: " + numIndexDims + ")");
        }

        if (bytesPerDim <= 0)
        {
            throw new ArgumentException("bytesPerDim must be > 0; got " + bytesPerDim);
        }

        if (maxPointsInLeafNode <= 0)
        {
            throw new ArgumentException("maxPointsInLeafNode must be > 0; got " + maxPointsInLeafNode);
        }

        if (maxPointsInLeafNode > ArrayUtil.MAX_ARRAY_LENGTH)
        {
            throw new ArgumentException("maxPointsInLeafNode must be <= ArrayUtil.MAX_ARRAY_LENGTH (= " + ArrayUtil.MAX_ARRAY_LENGTH + "); got " + maxPointsInLeafNode);
        }

        this.numDims = numDims;
        this.numIndexDims = numIndexDims;
        this.bytesPerDim = bytesPerDim;
        this.maxPointsInLeafNode = maxPointsInLeafNode;
    }

    public static BKDConfig Of(int numDims, int numIndexDims, int bytesPerDim, int maxPointsInLeafNode)
    {
        BKDConfig config = new BKDConfig(numDims, numIndexDims, bytesPerDim, maxPointsInLeafNode);
        int defaultConfigIndex = BKDConfig.DEFAULT_CONFIGS.IndexOf(config);
        if (defaultConfigIndex != -1)
        {
            return BKDConfig.DEFAULT_CONFIGS[defaultConfigIndex];
        }
        else
        {
            return config;
        }
    }

    /// <summary>
    /// numDims * bytesPerDim
    /// </summary>
    public virtual int PackedBytesLength()
    {
        return numDims * bytesPerDim;
    }

    /// <summary>
    /// numIndexDims * bytesPerDim
    /// </summary>
    public virtual int PackedIndexBytesLength()
    {
        return numIndexDims * bytesPerDim;
    }

    /// <summary>
    /// (numDims * bytesPerDim) + sizeof(int) (packedBytesLength plus docID size)
    /// </summary>
    public virtual int BytesPerDoc()
    {
        return PackedBytesLength() + sizeof(int);
    }
}
