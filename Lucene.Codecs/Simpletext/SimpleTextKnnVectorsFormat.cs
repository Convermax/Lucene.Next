using Lucene.Index;

namespace Lucene.Codecs.Simpletext;

public sealed class SimpleTextKnnVectorsFormat : KnnVectorsFormat
{
    public SimpleTextKnnVectorsFormat() : base("SimpleTextKnnVectorsFormat")
    {
    }

    public override KnnVectorsWriter FieldsWriter(SegmentWriteState state)
    {
        return new SimpleTextKnnVectorsWriter(state);
    }

    public override KnnVectorsReader FieldsReader(SegmentReadState state)
    {
        return new SimpleTextKnnVectorsReader(state);
    }

    public override int GetMaxDimensions(string fieldName)
    {
        return KnnVectorsFormat.DEFAULT_MAX_DIMENSIONS;
    }

    /// <summary>
    /// Extension of vectors data file
    /// </summary>
    internal static readonly string VECTOR_EXTENSION = "vec";
    /// <summary>
    /// Extension of vectors index file
    /// </summary>
    internal static readonly string META_EXTENSION = "gri";
}
