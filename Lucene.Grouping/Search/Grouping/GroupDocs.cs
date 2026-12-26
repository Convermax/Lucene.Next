namespace Lucene.Search.Grouping;

/// <summary>
/// Represents one group in the results.
/// </summary>
/// <param name="GroupValue">The groupField value for all docs in this group; this may be null if hits did
///     not have the groupField.</param>
/// <param name="MaxScore">Max score in this group</param>
/// <param name="Score">Overall aggregated score of this group (currently only set by join queries).</param>
/// <param name="ScoreDocs">Hits; this may be <see cref="Lucene.Search.FieldDoc"/> instances if the
///     withinGroupSort sorted by fields.</param>
/// <param name="TotalHits">Total hits within this group</param>
/// <param name="GroupSortValues">Matches the groupSort passed to <see cref="FirstPassGroupingCollector{T}"/>.</param>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public record GroupDocs<T>(float Score, float MaxScore, TotalHits TotalHits, ScoreDoc[] ScoreDocs, T GroupValue, object[] GroupSortValues)
{
}
