using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.UHighlight;

/// <summary>
/// Never returns offsets. Used when the query would highlight nothing.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class NoOpOffsetStrategy : FieldOffsetStrategy
{
    public static readonly NoOpOffsetStrategy Instance = new NoOpOffsetStrategy();

    private NoOpOffsetStrategy() : base(new UHComponents("_ignored_", _ => false, MatchNoDocsQuery.Instance, new BytesRef[0], PhraseHelper.None, new ILabelledCharArrayMatcher[0], false, new HashSet<UnifiedHighlighter.HighlightFlag>()))
    {
    }

    public override UnifiedHighlighter.OffsetSource OffsetSource => UnifiedHighlighter.OffsetSource.NoneNeeded;

    public override OffsetsEnum GetOffsetsEnum(LeafReader reader, int docId, string content)
    {
        return OffsetsEnum.Empty;
    }
}
