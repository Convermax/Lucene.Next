using Lucene.Index;

namespace Lucene.Codecs.SimpleText;

/// <summary>
/// <para>
/// For debugging, curiosity, transparency only!! Do not use this codec in production.
/// </para>
/// <para>
/// This codec stores all data in a single human-readable text file (_N.vec). You can view this in
/// any text editor, and even edit it to alter your index.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class SimpleTextKnnVectorsFormat : KnnVectorsFormat
{
    public SimpleTextKnnVectorsFormat() : base("SimpleTextKnnVectorsFormat")
    {
    }

    public override KnnVectorsWriter GetFieldsWriter(SegmentWriteState state)
    {
        return new SimpleTextKnnVectorsWriter(state);
    }

    public override KnnVectorsReader GetFieldsReader(SegmentReadState state)
    {
        return new SimpleTextKnnVectorsReader(state);
    }

    public override int GetMaxDimensions(string fieldName)
    {
        return KnnVectorsFormat.DefaultMaxDimensions;
    }

    /// <summary>
    /// Extension of vectors data file
    /// </summary>
    internal static readonly string VectorExtension = "vec";
    /// <summary>
    /// Extension of vectors index file
    /// </summary>
    internal static readonly string MetaExtension = "gri";
}
