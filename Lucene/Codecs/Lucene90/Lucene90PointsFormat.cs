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
    internal static readonly string DataCodecName = "Lucene90PointsFormatData";
    internal static readonly string IndexCodecName = "Lucene90PointsFormatIndex";
    internal static readonly string MetaCodecName = "Lucene90PointsFormatMeta";
    /// <summary>
    /// Filename extension for the leaf blocks
    /// </summary>
    public static readonly string DataExtension = "kdd";
    /// <summary>
    /// Filename extension for the index per field
    /// </summary>
    public static readonly string IndexExtension = "kdi";
    /// <summary>
    /// Filename extension for the meta per field
    /// </summary>
    public static readonly string MetaExtension = "kdm";
    internal static readonly int VersionStart = 0;
    internal static readonly int VersionBkdVectorizedBpv24 = 1;
    internal static readonly int VersionCurrent = VersionBkdVectorizedBpv24;
    private static readonly Dictionary<int, int> VersionToBkdVersion = Map.Of(VersionStart, BKDWriter.VersionMetaFile, VersionBkdVectorizedBpv24, BKDWriter.VersionVectorizeBpv24AndIntroduceBpv21);
    private readonly int version;
    /// <summary>
    /// Sole constructor
    /// </summary>
    public Lucene90PointsFormat() : this(VersionCurrent)
    {
    }

    /// <summary>
    /// Constructor that takes a version. This is used for testing with older versions.
    /// </summary>
    internal Lucene90PointsFormat(int version)
    {
        if (VersionToBkdVersion.ContainsKey(version) == false)
        {
            throw new ArgumentException("Invalid version: " + version);
        }

        this.version = version;
    }

    public override PointsWriter GetFieldsWriter(SegmentWriteState state)
    {
        return new Lucene90PointsWriter(state, version);
    }

    public override PointsReader GetFieldsReader(SegmentReadState state)
    {
        return new Lucene90PointsReader(state);
    }

    internal static int BkdVersion(int version)
    {
        return VersionToBkdVersion[version];
    }
}
