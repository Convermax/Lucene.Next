using System.Text;
using Lucene.Search;

namespace Lucene.Queries.Spans;

/// <summary>
/// Iterates through combinations of start/end positions per-doc. Each start/end position represents
/// a range of term positions within the current document. These are enumerated in order, by
/// increasing document number, within that by increasing start position and finally by increasing
/// end position.
/// </summary>
public abstract class Spans : DocIdSetIterator
{
    public static readonly int NoMorePositions = int.MaxValue;
    /// <summary>
    /// Returns the next start position for the current doc. There is always at least one start/end
    /// position per doc. After the last start/end position at the current doc this returns <see cref="NoMorePositions"/>.
    /// </summary>
    public abstract int NextStartPosition();
    /// <summary>
    /// Returns the start position in the current doc, or -1 when <see cref="NextStartPosition"/> was not
    /// yet called on the current doc. After the last start/end position at the current doc this
    /// returns <see cref="NoMorePositions"/>.
    /// </summary>
    public abstract int StartPosition { get; }
    /// <summary>
    /// Returns the end position for the current start position, or -1 when <see cref="NextStartPosition"/>
    /// was not yet called on the current doc. After the last start/end position at the current doc
    /// this returns <see cref="NoMorePositions"/>.
    /// </summary>
    public abstract int EndPosition { get; }
    /// <summary>
    /// Return the width of the match, which is typically used to sloppy freq. It is only legal to call
    /// this method when the iterator is on a valid doc ID and positioned. The return value must be
    /// positive, and lower values means that the match is better.
    /// </summary>
    public abstract int Width { get; }
    /// <summary>
    /// <para>
    /// Collect postings data from the leaves of the current Spans.
    /// </para>
    /// <para>
    /// This method should only be called after <see cref="NextStartPosition()"/>, and before <see cref="NoMorePositions"/> has been reached.
    /// </para>
    /// </summary>
    /// <param name="collector">a SpanCollector</param>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public abstract void Collect(ISpanCollector collector);
    /// <summary>
    /// Return an estimation of the cost of using the positions of this <see cref="Spans"/> for any single
    /// document, but only after <see cref="AsTwoPhaseIterator"/> returned <c>null</c>. Otherwise this
    /// method should not be called. The returned value is independent of the current document.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public abstract float PositionsCost { get; }
    /// <summary>
    /// Optional method: Return a <see cref="TwoPhaseIterator"/> view of this <see cref="Scorer"/>. A return value
    /// of <c>null</c> indicates that two-phase iteration is not supported.
    /// </summary>
    /// <remarks>See <c>Scorer.GetTwoPhaseIterator()</c></remarks>
    public virtual TwoPhaseIterator AsTwoPhaseIterator()
    {
        return null;
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        Type clazz = GetType();
        sb.Append(clazz.IsAnonymousClass() ? clazz.GetName() : clazz.GetSimpleName());
        sb.Append("(doc=").Append(DocID);
        sb.Append(",start=").Append(StartPosition);
        sb.Append(",end=").Append(EndPosition);
        sb.Append(")");
        return sb.ToString();
    }

    /// <summary>
    /// Called before the current doc's frequency is calculated
    /// </summary>
    protected internal virtual void DoStartCurrentDoc()
    {
    }

    /// <summary>
    /// Called each time the scorer's SpanScorer is advanced during frequency calculation
    /// </summary>
    protected internal virtual void DoCurrentSpans()
    {
    }
}
