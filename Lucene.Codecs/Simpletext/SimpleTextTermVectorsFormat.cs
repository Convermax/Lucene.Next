using Lucene.Index;

namespace Lucene.Codecs.Simpletext;

public class SimpleTextTermVectorsFormat : TermVectorsFormat
{
    public override TermVectorsReader VectorsReader(Lucene.Store.Directory directory, Lucene.Index.SegmentInfo segmentInfo, FieldInfos fieldInfos, Lucene.Store.IOContext context)
    {
        return new SimpleTextTermVectorsReader(directory, segmentInfo, context);
    }

    public override TermVectorsWriter VectorsWriter(Lucene.Store.Directory directory, Lucene.Index.SegmentInfo segmentInfo, Lucene.Store.IOContext context)
    {
        return new SimpleTextTermVectorsWriter(directory, segmentInfo.name, context);
    }
}
