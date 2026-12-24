using Lucene.Index;

namespace Lucene.Codecs.Simpletext;

public sealed class SimpleTextPointsFormat : PointsFormat
{
    public override PointsWriter FieldsWriter(SegmentWriteState state)
    {
        return new SimpleTextPointsWriter(state);
    }

    public override PointsReader FieldsReader(SegmentReadState state)
    {
        return new SimpleTextPointsReader(state);
    }

    /// <summary>
    /// Extension of points data file
    /// </summary>
    internal static readonly string POINT_EXTENSION = "dim";
    /// <summary>
    /// Extension of points index file
    /// </summary>
    internal static readonly string POINT_INDEX_EXTENSION = "dii";
}
