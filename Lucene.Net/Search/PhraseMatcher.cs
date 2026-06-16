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

namespace Lucene.Search;
public abstract class PhraseMatcher
{
    private readonly float matchCost;
    internal PhraseMatcher(float matchCost)
    {
        this.matchCost = matchCost;
    }

    /// <summary>
    /// Approximation that only matches documents that have all terms.
    /// </summary>
    internal abstract DocIdSetIterator Approximation();
    /// <summary>
    /// Approximation that is aware of impacts.
    /// </summary>
    internal abstract ImpactsDISI ImpactsApproximation();
    /// <summary>
    /// An upper bound on the number of possible matches on this document.
    /// 
    /// <p>This may be called before {@link #resetPositions()} to enable early termination of
    /// non-competitive documents in {@link ScoreMode#TOP_SCORES} mode, as long as the {@link
    /// #approximation()} has been advanced to the target document. Implementations must lazily load
    /// any required state (e.g. term frequencies) on first access per document.
    /// </summary>
    internal abstract float MaxFreq();
    /// <summary>
    /// Called after {@link #approximation} has been advanced to load positions for matching.
    /// </summary>
    public abstract void ResetPositions();
    /// <summary>
    /// Find the next match on the current document, returning {@code false} if there are none.
    /// </summary>
    public abstract bool NextMatch();
    /// <summary>
    /// The slop-adjusted weight of the current match
    /// 
    /// <p>The sum of the slop-adjusted weights is used as the freq for scoring
    /// </summary>
    internal abstract float SloppyWeight();
    /// <summary>
    /// The start position of the current match
    /// </summary>
    internal abstract int StartPosition();
    /// <summary>
    /// The end position of the current match
    /// </summary>
    internal abstract int EndPosition();
    /// <summary>
    /// The start offset of the current match
    /// </summary>
    internal abstract int StartOffset();
    /// <summary>
    /// The end offset of the current match
    /// </summary>
    internal abstract int EndOffset();
    /// <summary>
    /// An estimate of the average cost of finding all matches on a document
    /// </summary>
    /// <remarks>@seeTwoPhaseIterator#matchCost()</remarks>
    public virtual float GetMatchCost()
    {
        return matchCost;
    }
}