using Lucene.Codecs.Hnsw;
using Lucene.Index;

namespace Lucene.Codecs.Lucene99;

public sealed class Lucene99FlatVectorsFormat : FlatVectorsFormat
{
    internal static readonly string NAME = "Lucene99FlatVectorsFormat";
    internal static readonly string META_CODEC_NAME = "Lucene99FlatVectorsFormatMeta";
    internal static readonly string VECTOR_DATA_CODEC_NAME = "Lucene99FlatVectorsFormatData";
    internal static readonly string META_EXTENSION = "vemf";
    internal static readonly string VECTOR_DATA_EXTENSION = "vec";
    public static readonly int VERSION_START = 0;
    public static readonly int VERSION_CURRENT = VERSION_START;
    internal static readonly int DIRECT_MONOTONIC_BLOCK_SHIFT = 16;
    private readonly FlatVectorsScorer vectorsScorer;
    /// <summary>
    /// Constructs a format
    /// </summary>
    public Lucene99FlatVectorsFormat(FlatVectorsScorer vectorsScorer) : base(NAME)
    {
        this.vectorsScorer = vectorsScorer;
    }

    public override FlatVectorsWriter FieldsWriter(SegmentWriteState state)
    {
        return new Lucene99FlatVectorsWriter(state, vectorsScorer);
    }

    public override FlatVectorsReader FieldsReader(SegmentReadState state)
    {
        return new Lucene99FlatVectorsReader(state, vectorsScorer);
    }

    public override string ToString()
    {
        return "Lucene99FlatVectorsFormat(" + "vectorsScorer=" + vectorsScorer + ')';
    }
}
