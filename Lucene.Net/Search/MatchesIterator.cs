using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Search;
public interface MatchesIterator
{
    /// <summary>
    /// Advance the iterator to the next match position
    /// </summary>
    /// <returns>{@code true} if matches have not been exhausted</returns>
    bool Next();
    /// <summary>
    /// The start position of the current match, or {@code -1} if positions are not available
    /// 
    /// <p>Should only be called after {@link #next()} has returned {@code true}
    /// </summary>
    int StartPosition();
    /// <summary>
    /// The end position of the current match, or {@code -1} if positions are not available
    /// 
    /// <p>Should only be called after {@link #next()} has returned {@code true}
    /// </summary>
    int EndPosition();
    /// <summary>
    /// The starting offset of the current match, or {@code -1} if offsets are not available
    /// 
    /// <p>Should only be called after {@link #next()} has returned {@code true}
    /// </summary>
    int StartOffset();
    /// <summary>
    /// The ending offset of the current match, or {@code -1} if offsets are not available
    /// 
    /// <p>Should only be called after {@link #next()} has returned {@code true}
    /// </summary>
    int EndOffset();
    /// <summary>
    /// Returns a MatchesIterator that iterates over the positions and offsets of individual terms
    /// within the current match
    /// 
    /// <p>Returns {@code null} if there are no submatches (ie the current iterator is at the leaf
    /// level)
    /// 
    /// <p>Should only be called after {@link #next()} has returned {@code true}
    /// </summary>
    MatchesIterator GetSubMatches();
    /// <summary>
    /// Returns the Query causing the current match
    /// 
    /// <p>If this {@link MatchesIterator} has been returned from a {@link #getSubMatches()} call, then
    /// returns a {@link TermQuery} equivalent to the current match
    /// 
    /// <p>Should only be called after {@link #next()} has returned {@code true}
    /// </summary>
    Query GetQuery();
}