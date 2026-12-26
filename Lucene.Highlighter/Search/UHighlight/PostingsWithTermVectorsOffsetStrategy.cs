using Lucene.Index;

namespace Lucene.Search.UHighlight;

/// <summary>
/// Like <see cref="PostingsOffsetStrategy"/> but also uses term vectors (only terms needed) for multi-term
/// queries.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class PostingsWithTermVectorsOffsetStrategy : FieldOffsetStrategy
{
    public PostingsWithTermVectorsOffsetStrategy(UHComponents components) : base(components)
    {
    }

    public override OffsetsEnum GetOffsetsEnum(LeafReader leafReader, int docId, string content)
    {
        Terms docTerms = leafReader.GetTermVectors().Get(docId, Field);
        if (docTerms == null)
        {
            return OffsetsEnum.Empty;
        }

        leafReader = new TermVectorFilteredLeafReader(leafReader, docTerms, Field);

        return CreateOffsetsEnumFromReader(leafReader, docId);
    }

    public override UnifiedHighlighter.OffsetSource OffsetSource => UnifiedHighlighter.OffsetSource.PostingsWithTermVectors;
}
