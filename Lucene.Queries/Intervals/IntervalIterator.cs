using Lucene.Search;

namespace Lucene.Queries.Intervals;

/// <summary>
/// <para>
/// A <see cref="DocIdSetIterator"/> that also allows iteration over matching intervals in a document.
/// </para>
/// <para>
/// Once the iterator is positioned on a document by calling <c>Advance(int)</c> or <c>NextDoc()</c>, intervals may be retrieved by calling <c>NextInterval()</c> until <c>NO_MORE_INTERVALS</c> is returned.
/// </para>
/// <para>
/// The limits of the current interval are returned by <c>Start()</c> and <c>End()</c>. When
/// the iterator has been moved to a new document, but before <c>NextInterval()</c> has been
/// called, both these methods return <c>-1</c>.
/// </para>
/// <para>
/// Note that it is possible for a document to return <c>NO_MORE_INTERVALS</c> on the first call
/// to <c>NextInterval()</c>
/// </para>
/// </summary>
public abstract class IntervalIterator : DocIdSetIterator
{
    /// <summary>
    /// When returned from <see cref="NextInterval()"/>, indicates that there are no more matching intervals
    /// on the current document
    /// </summary>
    public static readonly int NO_MORE_INTERVALS = int.MaxValue;
    /// <summary>
    /// <para>
    /// The start of the current interval
    /// </para>
    /// <para>
    /// Returns -1 if <see cref="NextInterval()"/> has not yet been called and <see cref="NO_MORE_INTERVALS"/>
    /// once the iterator is exhausted.
    /// </para>
    /// </summary>
    public abstract int Start();
    /// <summary>
    /// <para>
    /// The end of the current interval
    /// </para>
    /// <para>
    /// Returns -1 if <see cref="NextInterval()"/> has not yet been called and <see cref="NO_MORE_INTERVALS"/>
    /// once the iterator is exhausted.
    /// </para>
    /// </summary>
    public abstract int End();
    /// <summary>
    /// <para>
    /// The number of gaps within the current interval
    /// </para>
    /// <para>
    /// Note that this returns the number of gaps between the immediate sub-intervals of this
    /// interval, and does not include the gaps inside those sub-intervals.
    /// </para>
    /// <para>
    /// Should not be called before <see cref="NextInterval()"/>, or after it has returned <see cref="NO_MORE_INTERVALS"/>
    /// </para>
    /// </summary>
    public abstract int Gaps();
    /// <summary>
    /// The width of the current interval
    /// </summary>
    public virtual int Width()
    {
        return End() - Start() + 1;
    }

    /// <summary>
    /// <para>
    /// Advance the iterator to the next interval
    /// </para>
    /// <para>
    /// Should not be called after <c>DocIdSetIterator.NO_MORE_DOCS</c> is returned by <c>DocIdSetIterator.NextDoc()</c> or <c>DocIdSetIterator.Advance(int)</c>. If that's the case in
    /// some existing code, please consider opening an issue. However, after <see cref="IntervalIterator.NO_MORE_INTERVALS"/> is returned by this method, it might be called again.
    /// </para>
    /// </summary>
    /// <returns>the start of the next interval, or <see cref="IntervalIterator.NO_MORE_INTERVALS"/> if there
    ///     are no more intervals on the current document</returns>
    public abstract int NextInterval();
    /// <summary>
    /// An indication of the average cost of iterating over all intervals in a document
    /// </summary>
    /// <remarks>See <c>TwoPhaseIterator.MatchCost()</c></remarks>
    public abstract float MatchCost();
    public override string ToString()
    {
        return DocID() + ":[" + Start() + "->" + End() + "]";
    }
}
