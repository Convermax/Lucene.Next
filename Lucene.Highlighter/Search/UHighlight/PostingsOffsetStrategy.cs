using Lucene.Index;

namespace Lucene.Search.UHighlight;

/// <summary>
/// Uses offsets in postings -- <see cref="IndexOptions.DocsAndFreqsAndPositionsAndOffsets"/>. This
/// does not support multi-term queries; the highlighter will fallback on analysis for that.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class PostingsOffsetStrategy : FieldOffsetStrategy
{
    public PostingsOffsetStrategy(UHComponents components) : base(components)
    {
    }

    public override OffsetsEnum GetOffsetsEnum(LeafReader reader, int docId, string content)
    {
        return CreateOffsetsEnumFromReader(reader, docId);
    }

    public override UnifiedHighlighter.OffsetSource OffsetSource => UnifiedHighlighter.OffsetSource.Postings;
}
