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

namespace Lucene.Queries.Intervals;
public abstract class IntervalIterator : DocIdSetIterator
{
    /// <summary>
    /// When returned from {@link #nextInterval()}, indicates that there are no more matching intervals
    /// on the current document
    /// </summary>
    public static readonly int NO_MORE_INTERVALS = int.MaxValue;
    /// <summary>
    /// The start of the current interval
    /// 
    /// <p>Returns -1 if {@link #nextInterval()} has not yet been called and {@link #NO_MORE_INTERVALS}
    /// once the iterator is exhausted.
    /// </summary>
    public abstract int Start();
    /// <summary>
    /// The end of the current interval
    /// 
    /// <p>Returns -1 if {@link #nextInterval()} has not yet been called and {@link #NO_MORE_INTERVALS}
    /// once the iterator is exhausted.
    /// </summary>
    public abstract int End();
    /// <summary>
    /// The number of gaps within the current interval
    /// 
    /// <p>Note that this returns the number of gaps between the immediate sub-intervals of this
    /// interval, and does not include the gaps inside those sub-intervals.
    /// 
    /// <p>Should not be called before {@link #nextInterval()}, or after it has returned {@link
    /// #NO_MORE_INTERVALS}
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
    /// Advance the iterator to the next interval
    /// 
    /// <p>Should not be called after {@link DocIdSetIterator#NO_MORE_DOCS} is returned by {@link
    /// DocIdSetIterator#nextDoc()} or {@link DocIdSetIterator#advance(int)}. If that's the case in
    /// some existing code, please consider opening an issue. However, after {@link
    /// IntervalIterator#NO_MORE_INTERVALS} is returned by this method, it might be called again.
    /// </summary>
    /// <returns>the start of the next interval, or {@link IntervalIterator#NO_MORE_INTERVALS} if there
    ///     are no more intervals on the current document</returns>
    public abstract int NextInterval();
    /// <summary>
    /// An indication of the average cost of iterating over all intervals in a document
    /// </summary>
    /// <remarks>@seeTwoPhaseIterator#matchCost()</remarks>
    public abstract float MatchCost();
    public override string ToString()
    {
        return DocID() + ":[" + Start() + "->" + End() + "]";
    }
}