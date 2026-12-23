using Lucene.Index;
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
public abstract class IntervalsSource: IEquatable<object>
{
    /// <summary>
    /// Create an {@link IntervalIterator} exposing the minimum intervals defined by this {@link
    /// IntervalsSource}
    /// 
    /// <p>Returns {@code null} if no intervals for this field exist in this segment
    /// </summary>
    /// <param name = "field">the field to read positions from</param>
    /// <param name = "ctx">the context for which to return the iterator</param>
    public abstract IntervalIterator Intervals(string field, LeafReaderContext ctx);
    /// <summary>
    /// Return a {@link MatchesIterator} over the intervals defined by this {@link IntervalsSource} for
    /// a given document and field
    /// 
    /// <p>Returns {@code null} if no intervals exist in the given document and field
    /// </summary>
    /// <param name = "field">the field to read positions from</param>
    /// <param name = "ctx">the document's context</param>
    /// <param name = "doc">the document to return matches for</param>
    public abstract IntervalMatchesIterator Matches(string field, LeafReaderContext ctx, int doc);
    /// <summary>
    /// Expert: visit the tree of sources
    /// </summary>
    public abstract void Visit(string field, QueryVisitor visitor);
    /// <summary>
    /// Return the minimum possible width of an interval returned by this source
    /// </summary>
    public abstract int MinExtent();
    /// <summary>
    /// Return the maximum possible width of an interval returned by this source, or {@link
    /// Integer#MAX_VALUE} if the width is unbounded
    /// 
    /// <p>Sources whose minimum and maximum extents are equal always return intervals of the same
    /// width, which allows disjunctions of them to be combined without risking minimization problems.
    /// Sources that cannot guarantee a bound should return {@code Integer.MAX_VALUE}
    /// </summary>
    public abstract int MaxExtent();
    /// <summary>
    /// Expert: return the set of disjunctions that make up this IntervalsSource
    /// 
    /// <p>Most implementations can return {@code Collections.singleton(this)}
    /// </summary>
    public abstract ICollection<IntervalsSource> PullUpDisjunctions();
    public abstract override int GetHashCode();
    public abstract override bool Equals(object other);
    public abstract override string ToString();
}