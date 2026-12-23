using Lucene.Search;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Queries.Spans;
public abstract class Spans : DocIdSetIterator
{
    public static readonly int NO_MORE_POSITIONS = int.MaxValue;
    /// <summary>
    /// Returns the next start position for the current doc. There is always at least one start/end
    /// position per doc. After the last start/end position at the current doc this returns {@link
    /// #NO_MORE_POSITIONS}.
    /// </summary>
    public abstract int NextStartPosition();
    /// <summary>
    /// Returns the start position in the current doc, or -1 when {@link #nextStartPosition} was not
    /// yet called on the current doc. After the last start/end position at the current doc this
    /// returns {@link #NO_MORE_POSITIONS}.
    /// </summary>
    public abstract int StartPosition();
    /// <summary>
    /// Returns the end position for the current start position, or -1 when {@link #nextStartPosition}
    /// was not yet called on the current doc. After the last start/end position at the current doc
    /// this returns {@link #NO_MORE_POSITIONS}.
    /// </summary>
    public abstract int EndPosition();
    /// <summary>
    /// Return the width of the match, which is typically used to sloppy freq. It is only legal to call
    /// this method when the iterator is on a valid doc ID and positioned. The return value must be
    /// positive, and lower values means that the match is better.
    /// </summary>
    public abstract int Width();
    /// <summary>
    /// Collect postings data from the leaves of the current Spans.
    /// 
    /// <p>This method should only be called after {@link #nextStartPosition()}, and before {@link
    /// #NO_MORE_POSITIONS} has been reached.
    /// </summary>
    /// <param name = "collector">a SpanCollector</param>
    /// <remarks>@lucene.experimental</remarks>
    public abstract void Collect(SpanCollector collector);
    /// <summary>
    /// Return an estimation of the cost of using the positions of this {@link Spans} for any single
    /// document, but only after {@link #asTwoPhaseIterator} returned {@code null}. Otherwise this
    /// method should not be called. The returned value is independent of the current document.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public abstract float PositionsCost();
    /// <summary>
    /// Optional method: Return a {@link TwoPhaseIterator} view of this {@link Scorer}. A return value
    /// of {@code null} indicates that two-phase iteration is not supported.
    /// </summary>
    /// <remarks>@seeScorer#twoPhaseIterator()</remarks>
    public virtual TwoPhaseIterator AsTwoPhaseIterator()
    {
        return null;
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        Type clazz = GetType();
        sb.Append(clazz.IsAnonymousClass() ? clazz.GetName() : clazz.GetSimpleName());
        sb.Append("(doc=").Append(DocID());
        sb.Append(",start=").Append(StartPosition());
        sb.Append(",end=").Append(EndPosition());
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