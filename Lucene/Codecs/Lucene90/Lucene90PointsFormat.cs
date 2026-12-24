using Lucene.Index;
using Lucene.Util.Bkd;

namespace Lucene.Codecs.Lucene90;

/// <summary>
/// <para>
/// Lucene 9.0 point format, which encodes dimensional values in a block KD-tree structure for fast
/// 1D range and N dimensional shape intersection filtering. See <see href="https://www.cs.duke.edu/~pankaj/publications/papers/bkd-sstd.pdf">this paper</see> for
/// details.
/// </para>
/// <para>
/// Data is stored across three files
/// </para>
/// <list type="bullet">
/// <item><description>A .kdm file that records metadata about the fields, such as numbers of dimensions or
///       numbers of bytes per dimension.</description></item>
/// <item><description>A .kdi file that stores inner nodes of the tree.</description></item>
/// <item><description>A .kdd file that stores leaf nodes, where most of the data lives.</description></item>
/// </list>
/// <para>
/// See <see href="https://cwiki.apache.org/confluence/pages/viewpage.action?pageId=173081898">this
/// wiki</see> for detailed data structures of the three files.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class Lucene90PointsFormat : PointsFormat
{
    internal static readonly string DATA_CODEC_NAME = "Lucene90PointsFormatData";
    internal static readonly string INDEX_CODEC_NAME = "Lucene90PointsFormatIndex";
    internal static readonly string META_CODEC_NAME = "Lucene90PointsFormatMeta";
    /// <summary>
    /// Filename extension for the leaf blocks
    /// </summary>
    public static readonly string DATA_EXTENSION = "kdd";
    /// <summary>
    /// Filename extension for the index per field
    /// </summary>
    public static readonly string INDEX_EXTENSION = "kdi";
    /// <summary>
    /// Filename extension for the meta per field
    /// </summary>
    public static readonly string META_EXTENSION = "kdm";
    internal static readonly int VERSION_START = 0;
    internal static readonly int VERSION_BKD_VECTORIZED_BPV24 = 1;
    internal static readonly int VERSION_CURRENT = VERSION_BKD_VECTORIZED_BPV24;
    private static readonly Dictionary<int, int> VERSION_TO_BKD_VERSION = Map.Of(VERSION_START, BKDWriter.VERSION_META_FILE, VERSION_BKD_VECTORIZED_BPV24, BKDWriter.VERSION_VECTORIZE_BPV24_AND_INTRODUCE_BPV21);
    private readonly int version;
    /// <summary>
    /// Sole constructor
    /// </summary>
    public Lucene90PointsFormat() : this(VERSION_CURRENT)
    {
    }

    /// <summary>
    /// Constructor that takes a version. This is used for testing with older versions.
    /// </summary>
    internal Lucene90PointsFormat(int version)
    {
        if (VERSION_TO_BKD_VERSION.ContainsKey(version) == false)
        {
            throw new ArgumentException("Invalid version: " + version);
        }

        this.version = version;
    }

    public override PointsWriter FieldsWriter(SegmentWriteState state)
    {
        return new Lucene90PointsWriter(state, version);
    }

    public override PointsReader FieldsReader(SegmentReadState state)
    {
        return new Lucene90PointsReader(state);
    }

    internal static int BkdVersion(int version)
    {
        return VERSION_TO_BKD_VERSION[version];
    }
}
