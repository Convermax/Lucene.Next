using Lucene.Index;
using Lucene.Search;

namespace Lucene.Queries.Intervals;

/// <summary>
/// <para>
/// A helper class for <see cref="IntervalQuery"/> that provides an <see cref="IntervalIterator"/> for a given
/// field and segment
/// </para>
/// <para>
/// Static constructor functions for various different sources can be found in the <see cref="GetIntervals"/> class
/// </para>
/// </summary>
public abstract class IntervalsSource : IEquatable<object>
{
    /// <summary>
    /// <para>
    /// Create an <see cref="IntervalIterator"/> exposing the minimum intervals defined by this <see cref="IntervalsSource"/>
    /// </para>
    /// <para>
    /// Returns <c>null</c> if no intervals for this field exist in this segment
    /// </para>
    /// </summary>
    /// <param name="field">the field to read positions from</param>
    /// <param name="ctx">the context for which to return the iterator</param>
    public abstract IntervalIterator GetIntervals(string field, LeafReaderContext ctx);
    /// <summary>
    /// <para>
    /// Return a <see cref="IMatchesIterator"/> over the intervals defined by this <see cref="IntervalsSource"/> for
    /// a given document and field
    /// </para>
    /// <para>
    /// Returns <c>null</c> if no intervals exist in the given document and field
    /// </para>
    /// </summary>
    /// <param name="field">the field to read positions from</param>
    /// <param name="ctx">the document's context</param>
    /// <param name="doc">the document to return matches for</param>
    public abstract IIntervalMatchesIterator Matches(string field, LeafReaderContext ctx, int doc);
    /// <summary>
    /// Expert: visit the tree of sources
    /// </summary>
    public abstract void Visit(string field, QueryVisitor visitor);
    /// <summary>
    /// Return the minimum possible width of an interval returned by this source
    /// </summary>
    public abstract int MinExtent { get; }
    /// <summary>
    /// <para>
    /// Return the maximum possible width of an interval returned by this source, or <c>int.MaxValue</c> if the width is unbounded
    /// </para>
    /// <para>
    /// Sources whose minimum and maximum extents are equal always return intervals of the same
    /// width, which allows disjunctions of them to be combined without risking minimization problems.
    /// Sources that cannot guarantee a bound should return <c>Integer.MaxValue</c>
    /// </para>
    /// </summary>
    public abstract int MaxExtent { get; }
    /// <summary>
    /// <para>
    /// Expert: return the set of disjunctions that make up this IntervalsSource
    /// </para>
    /// <para>
    /// Sources that minimize their subintervals (for example, ordered and unordered) can miss
    /// matches if the subinterval can vary in width across a document. To avoid this, sources can pull
    /// up the disjunctions of their sub-sources and rewrite themselves so that, for example, <c>ordered("a", or("b", "c d"))</c> becomes <c>or(ordered("a", "b"), ordered("a", "c d"))</c>.
    /// </para>
    /// <para>
    /// Sources that combine or wrap other sources should ask them for their disjunctions, and
    /// rebuild themselves around each one. Most other implementations can return <c>Collections.singleton(this)</c>
    /// </para>
    /// </summary>
    /// <param name="maxGaps">the maximum gaps that the parent will accept in an interval of this source, or
    ///     <c>int.MaxValue</c> if it does not limit them</param>
    public abstract ICollection<IntervalsSource> PullUpDisjunctions(int maxGaps);
    public abstract override int GetHashCode();
    public abstract override bool Equals(object other);
    public abstract override string ToString();
}
