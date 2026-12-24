using Lucene.Store;
using Lucene.Index;

namespace Lucene.Codecs.SimpleText;

public class SimpleTextTermVectorsFormat : TermVectorsFormat
{
    public override TermVectorsReader VectorsReader(Directory directory, SegmentInfo segmentInfo, FieldInfos fieldInfos, IOContext context)
    {
        return new SimpleTextTermVectorsReader(directory, segmentInfo, context);
    }

    public override TermVectorsWriter VectorsWriter(Directory directory, SegmentInfo segmentInfo, IOContext context)
    {
        return new SimpleTextTermVectorsWriter(directory, segmentInfo.name, context);
    }
}
