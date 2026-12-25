using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// <para>
/// Expert: Collectors are primarily meant to be used to gather raw results from a search, and
/// implement sorting or custom result filtering, collation, etc.
/// </para>
/// <para>
/// Lucene's core collectors are derived from <c>Collector</c> and <see cref="SimpleCollector"/>.
/// Likely your application can use one of these classes, or subclass <see cref="TopDocsCollector{T}"/>,
/// instead of implementing Collector directly:
/// </para>
/// <list type="bullet">
/// <item><description><see cref="TopDocsCollector{T}"/> is an abstract base class that assumes you will retrieve the top N
///       docs, according to some criteria, after collection is done.</description></item>
/// <item><description><see cref="TopScoreDocCollector"/> is a concrete subclass <see cref="TopDocsCollector{T}"/> and sorts
///       according to score + docID. This is used internally by the <see cref="IndexSearcher"/> search
///       methods that do not take an explicit <see cref="Sort"/>. It is likely the most frequently used
///       collector.</description></item>
/// <item><description><see cref="TopFieldCollector"/> subclasses <see cref="TopDocsCollector{T}"/> and sorts according to a
///       specified <see cref="Sort"/> object (sort by field). This is used internally by the <see cref="IndexSearcher"/> search methods that take an explicit <see cref="Sort"/>.</description></item>
/// <item><description><see cref="PositiveScoresOnlyCollector"/> wraps any other Collector and prevents collection of
///       hits whose score is &lt;= 0.0</description></item>
/// </list>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public interface ICollector
{
    /// <summary>
    /// Create a new <see cref="ILeafCollector">collector</see> to collect the given context.
    /// </summary>
    /// <param name="context">next atomic reader context</param>
    ILeafCollector GetLeafCollector(LeafReaderContext context);
    /// <summary>
    /// Indicates what features are required from the scorer.
    /// </summary>
    ScoreMode ScoreMode { get; }
    /// <summary>
    /// Set the <see cref="Weight"/> that will be used to produce scorers that will feed <see cref="ILeafCollector"/>s. This is typically useful to have access to <see cref="Weight.Count"/> from <c>Collector.GetLeafCollector</c>.
    /// </summary>
    void SetWeight(Weight weight)
    {
    }
}
