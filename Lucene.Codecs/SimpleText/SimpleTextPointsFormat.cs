using Lucene.Index;

namespace Lucene.Codecs.SimpleText;

/// <summary>
/// <para>
/// For debugging, curiosity, transparency only!! Do not use this codec in production.
/// </para>
/// <para>
/// This codec stores all dimensional data in a single human-readable text file (_N.dim). You can
/// view this in any text editor, and even edit it to alter your index.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class SimpleTextPointsFormat : PointsFormat
{
    public override PointsWriter GetFieldsWriter(SegmentWriteState state)
    {
        return new SimpleTextPointsWriter(state);
    }

    public override PointsReader GetFieldsReader(SegmentReadState state)
    {
        return new SimpleTextPointsReader(state);
    }

    /// <summary>
    /// Extension of points data file
    /// </summary>
    internal static readonly string PointExtension = "dim";
    /// <summary>
    /// Extension of points index file
    /// </summary>
    internal static readonly string PointIndexExtension = "dii";
}
