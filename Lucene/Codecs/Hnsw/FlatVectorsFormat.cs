using Lucene.Index;

namespace Lucene.Codecs.Hnsw;

/// <summary>
/// Encodes/decodes per-document vectors and provides a scoring interface for the flat stored vectors
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class FlatVectorsFormat : KnnVectorsFormat
{
    /// <summary>
    /// Sole constructor
    /// </summary>
    protected FlatVectorsFormat(string name) : base(name)
    {
    }

    /// <summary>
    /// Returns a <see cref="FlatVectorsWriter"/> to write the vectors to the index.
    /// </summary>
    public abstract override FlatVectorsWriter GetFieldsWriter(SegmentWriteState state);
    /// <summary>
    /// Returns a <see cref="Lucene.Codecs.KnnVectorsReader"/> to read the vectors from the index.
    /// </summary>
    public abstract override FlatVectorsReader GetFieldsReader(SegmentReadState state);
    public override int GetMaxDimensions(string fieldName)
    {
        return 1024;
    }
}
