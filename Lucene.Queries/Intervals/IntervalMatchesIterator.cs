using Lucene.Search;

namespace Lucene.Queries.Intervals;

public interface IntervalMatchesIterator : MatchesIterator
{
    /// <summary>
    /// The number of top-level gaps inside the current match
    /// </summary>
    /// <remarks>@seeIntervalIterator#gaps()</remarks>
    int Gaps();
    /// <summary>
    /// The width of the current match
    /// </summary>
    /// <remarks>@seeIntervalIterator#width()</remarks>
    int Width();
}
