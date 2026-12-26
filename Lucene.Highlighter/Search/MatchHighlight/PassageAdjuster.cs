namespace Lucene.Search.MatchHighlight;

/// <summary>
/// Adjusts the range of one or more passages over a given value. An example adjuster could shift
/// passage boundary to the next or previous word delimiter or white space, for example.
/// </summary>
public interface IPassageAdjuster
{
    void CurrentValue(string value);

    OffsetRange Adjust(Passage p);
}
