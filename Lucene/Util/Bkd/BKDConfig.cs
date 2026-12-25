namespace Lucene.Util.Bkd;

/// <summary>
/// Basic parameters for indexing points on the BKD tree.
/// </summary>
public record BKDConfig : ValidatedRecord
{
    /// <summary>
    /// Default maximum number of point in each leaf block
    /// </summary>
    public static readonly int DefaultMaxPointsInLeafNode = 512;
    /// <summary>
    /// Maximum number of index dimensions (2 * max index dimensions)
    /// </summary>
    public static readonly int MaxDims = 16;
    /// <summary>
    /// Maximum number of index dimensions
    /// </summary>
    public static readonly int MaxIndexDims = 8;
    private static readonly IList<BKDConfig> DefaultConfigs = new List<BKDConfig> { new BKDConfig(1, 1, 2, DefaultMaxPointsInLeafNode), new BKDConfig(1, 1, 4, DefaultMaxPointsInLeafNode), new BKDConfig(1, 1, 8, DefaultMaxPointsInLeafNode), new BKDConfig(1, 1, 16, DefaultMaxPointsInLeafNode), new BKDConfig(2, 2, 2, DefaultMaxPointsInLeafNode), new BKDConfig(2, 2, 4, DefaultMaxPointsInLeafNode), new BKDConfig(2, 2, 8, DefaultMaxPointsInLeafNode), new BKDConfig(2, 2, 16, DefaultMaxPointsInLeafNode), new BKDConfig(7, 4, 4, DefaultMaxPointsInLeafNode) };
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
        if (numDims < 1 || numDims > MaxDims)
        {
            throw new ArgumentException("numDims must be 1 .. " + MaxDims + " (got: " + numDims + ")");
        }

        if (numIndexDims < 1 || numIndexDims > MaxIndexDims)
        {
            throw new ArgumentException("numIndexDims must be 1 .. " + MaxIndexDims + " (got: " + numIndexDims + ")");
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

        if (maxPointsInLeafNode > ArrayUtil.MaxArrayLength)
        {
            throw new ArgumentException("maxPointsInLeafNode must be <= ArrayUtil.MAX_ARRAY_LENGTH (= " + ArrayUtil.MaxArrayLength + "); got " + maxPointsInLeafNode);
        }

        this.numDims = numDims;
        this.numIndexDims = numIndexDims;
        this.bytesPerDim = bytesPerDim;
        this.maxPointsInLeafNode = maxPointsInLeafNode;
    }

    public static BKDConfig Of(int numDims, int numIndexDims, int bytesPerDim, int maxPointsInLeafNode)
    {
        BKDConfig config = new BKDConfig(numDims, numIndexDims, bytesPerDim, maxPointsInLeafNode);
        int defaultConfigIndex = BKDConfig.DefaultConfigs.IndexOf(config);
        if (defaultConfigIndex != -1)
        {
            return BKDConfig.DefaultConfigs[defaultConfigIndex];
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
