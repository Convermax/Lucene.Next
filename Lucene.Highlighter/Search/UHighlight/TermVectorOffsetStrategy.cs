using Lucene.Index;
using Lucene.Search.Highlight;

namespace Lucene.Search.UHighlight;

/// <summary>
/// Uses term vectors that contain offsets.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class TermVectorOffsetStrategy : FieldOffsetStrategy
{
    public TermVectorOffsetStrategy(UHComponents components) : base(components)
    {
    }

    public override UnifiedHighlighter.OffsetSource OffsetSource => UnifiedHighlighter.OffsetSource.TermVectors;

    public override OffsetsEnum GetOffsetsEnum(LeafReader reader, int docId, string content)
    {
        Terms tvTerms = reader.GetTermVectors().Get(docId, Field);
        if (tvTerms == null)
        {
            return OffsetsEnum.Empty;
        }

        LeafReader singleDocReader = new TermVectorLeafReader(Field, tvTerms);
        return CreateOffsetsEnumFromReader(new OverlaySingleDocTermsLeafReader(reader, singleDocReader, Field, docId), docId);
    }
}
