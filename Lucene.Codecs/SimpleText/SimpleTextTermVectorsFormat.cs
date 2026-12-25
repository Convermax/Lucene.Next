using Lucene.Store;
using Lucene.Index;

namespace Lucene.Codecs.SimpleText;

/// <summary>
/// <para>
/// plain text term vectors format.
/// </para>
/// <para>
/// <b>FOR RECREATIONAL USE ONLY</b>
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class SimpleTextTermVectorsFormat : TermVectorsFormat
{
    public override TermVectorsReader GetVectorsReader(Directory directory, SegmentInfo segmentInfo, FieldInfos fieldInfos, IOContext context)
    {
        return new SimpleTextTermVectorsReader(directory, segmentInfo, context);
    }

    public override TermVectorsWriter GetVectorsWriter(Directory directory, SegmentInfo segmentInfo, IOContext context)
    {
        return new SimpleTextTermVectorsWriter(directory, segmentInfo.Name, context);
    }
}
