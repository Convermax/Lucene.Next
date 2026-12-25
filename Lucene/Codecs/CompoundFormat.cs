using Lucene.Store;
using Lucene.Index;

namespace Lucene.Codecs;

/// <summary>
/// Encodes/decodes compound files
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class CompoundFormat
{
    // Explicitly declared so that we have non-empty javadoc
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected CompoundFormat()
    {
    }

    // TODO: this is very minimal. If we need more methods,
    // we can add 'producer' classes.
    // docs
    /// <summary>
    /// Default document count threshold for using compound files with LogDocMergePolicy
    /// </summary>
    internal static readonly int DefaultCfsThresholdDocSize = 65536;
    // 64MB
    /// <summary>
    /// Default byte size threshold for using compound files with other merge policies (64MB)
    /// </summary>
    internal static readonly long DefaultCfsThresholdByteSize = 64L * 1024 * 1024;
    /// <summary>
    /// Default maximum segment size allowed for compound files (no limit)
    /// </summary>
    internal static readonly long DefaultMaxCfsSegmentSize = long.MaxValue;
    /// <summary>
    /// Document count threshold for LogDocMergePolicy
    /// </summary>
    private int cfsThresholdDocSize = DefaultCfsThresholdDocSize;
    /// <summary>
    /// Byte size threshold for other merge policies
    /// </summary>
    private long cfsThresholdByteSize = DefaultCfsThresholdByteSize;
    /// <summary>
    /// Whether compound files should be used at all
    /// </summary>
    private bool shouldUseCompoundFile = true;
    /// <summary>
    /// Maximum segment size that can be stored as compound file
    /// </summary>
    private long maxCFSSegmentSize = DefaultMaxCfsSegmentSize;

    /// <summary>
    /// Gets or sets the document count threshold for using compound files with LogDocMergePolicy. Segments
    /// with document count less than or equal to this threshold will use compound files.
    /// </summary>
    /// <param name = "threshold">the document count threshold</param>
    public virtual int CfsThresholdDocSize
    {
        get => this.cfsThresholdDocSize;
        set => this.cfsThresholdDocSize = value;
    }

    /// <summary>
    /// Gets or sets the byte size threshold for using compound files with merge policies other than
    /// LogDocMergePolicy. Segments with size less than or equal to this threshold will use compound
    /// files.
    /// </summary>
    /// <param name = "thresholdBytes">the byte size threshold in bytes</param>
    public virtual long CfsThresholdByteSize
    {
        get => this.cfsThresholdByteSize;
        set => this.cfsThresholdByteSize = value;
    }

    /// <summary>
    /// Enables or disables the use of compound files entirely. When disabled, no segments will use
    /// compound files regardless of other settings.
    /// </summary>
    /// <param name = "useCompoundFile">true to enable compound files, false to disable</param>
    public virtual bool ShouldUseCompoundFile
    {
        get => this.shouldUseCompoundFile;
        set => this.shouldUseCompoundFile = value;
    }

    /// <summary>
    /// Gets or sets the maximum size limit for compound file segments in megabytes. If a merged segment will
    /// be larger than this value, it will be left as a non-compound file even if compound files are
    /// enabled. Set this to double.PositiveInfinity (default) to always use CFS when other conditions
    /// are met.
    /// </summary>
    /// <value>The maximum segment size in MB (must be &gt;= 0)</value>
    /// <exception cref="ArgumentException">if v is negative</exception>
    public virtual double MaxCFSSegmentSizeMB
    {
        get => maxCFSSegmentSize / 1024.0 / 1024.0;
        set
        {
            if (value < 0.0)
            {
                throw new ArgumentException("maxCFSSegmentSizeMB must be >=0 (got " + value + ")");
            }

            // Convert MB to bytes
            value *= 1024 * 1024;
            this.maxCFSSegmentSize = value > long.MaxValue ? long.MaxValue : (long)value;
        }
    }

    /// <summary>
    /// <para>
    /// Determines whether a segment should use the compound file format based on its size and merge
    /// policy.
    /// </para>
    /// <para>
    /// The decision logic is as follows:
    /// </para>
    /// <list type="number">
    /// <item><description>If compound files are disabled globally, return false</description></item>
    /// <item><description>If segment size exceeds the maximum CFS segment size, return false</description></item>
    /// <item><description>For DOCS-based policies: use CFS if document count ≤ document threshold</description></item>
    /// <item><description>For BYTES-based policies: use CFS if byte size ≤ byte threshold</description></item>
    /// </list>
    /// </summary>
    /// <param name="mergedInfoSize">the size of the segment (document count for DOCS-based policies, bytes
    ///     for BYTES-based policies)</param>
    /// <param name="mergePolicy">the merge policy being used</param>
    /// <returns>true if the segment should use compound file format, false otherwise</returns>
    /// <exception cref="IOException">if an I/O error occurs</exception>
    public virtual bool UseCompoundFile(long mergedInfoSize, MergePolicy mergePolicy)
    {
        // Check if compound files are globally disabled
        if (this.shouldUseCompoundFile == false)
        {
            return false;
        }

        // Check if segment exceeds maximum allowed size for CFS
        if (mergedInfoSize > maxCFSSegmentSize)
        {
            return false;
        }

        // Apply appropriate threshold based on merge policy's size unit
        if (mergePolicy.SizeUnit == SizeUnit.Docs)
        {
            return mergedInfoSize <= this.cfsThresholdDocSize;
        }
        else
        {
            return mergedInfoSize <= this.cfsThresholdByteSize;
        }
    }

    /// <summary>
    /// Returns a Directory view (read-only) for the compound files in this segment
    /// </summary>
    public abstract CompoundDirectory GetCompoundReader(Directory dir, SegmentInfo si);
    /// <summary>
    /// Packs the provided segment's files into a compound format. All files referenced by the provided
    /// <see cref="SegmentInfo"/> must have <see cref="CodecUtil.WriteIndexHeader"/> and <see cref="CodecUtil.WriteFooter"/>.
    /// </summary>
    public abstract void Write(Directory dir, SegmentInfo si, IOContext context);
}
