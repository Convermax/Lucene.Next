using Lucene.Search;

namespace Lucene.Queries.Intervals;

/// <summary>
/// <para>
/// An extension of MatchesIterator that allows it to be treated as an IntervalIterator
/// </para>
/// <para>
/// This is necessary to get access to <see cref="IntervalIterator.Gaps"/> and <see cref="IntervalIterator.Width"/> when constructing matches
/// </para>
/// </summary>
public interface IIntervalMatchesIterator : IMatchesIterator
{
    /// <summary>
    /// The number of top-level gaps inside the current match
    /// </summary>
    /// <seealso cref="IntervalIterator.Gaps"/>
    int Gaps { get; }
    /// <summary>
    /// The width of the current match
    /// </summary>
    /// <seealso cref="IntervalIterator.Width"/>
    int Width { get; }
}
