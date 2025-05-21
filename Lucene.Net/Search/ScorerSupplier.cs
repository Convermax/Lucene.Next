using static Org.Apache.Lucene.Search.Weight;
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
public abstract class ScorerSupplier
{
    /// <summary>
    /// Get the {@link Scorer}. This may not return {@code null} and must be called at most once.
    /// </summary>
    /// <param name = "leadCost">Cost of the scorer that will be used in order to lead iteration. This can be
    ///     interpreted as an upper bound of the number of times that {@link DocIdSetIterator#nextDoc},
    ///     {@link DocIdSetIterator#advance} and {@link TwoPhaseIterator#matches} will be called. Under
    ///     doubt, pass {@link Long#MAX_VALUE}, which will produce a {@link Scorer} that has good
    ///     iteration capabilities.</param>
    public abstract Scorer Get(long leadCost);
    /// <summary>
    /// Optional method: Get a scorer that is optimized for bulk-scoring. The default implementation
    /// iterates matches from the {@link Scorer} but some queries can have more efficient approaches
    /// for matching all hits.
    /// </summary>
    public virtual BulkScorer BulkScorer()
    {
        return new DefaultBulkScorer(Get(long.MaxValue));
    }

    /// <summary>
    /// Get an estimate of the {@link Scorer} that would be returned by {@link #get}. This may be a
    /// costly operation, so it should only be called if necessary.
    /// </summary>
    /// <remarks>@seeDocIdSetIterator#cost</remarks>
    public abstract long Cost();
    /// <summary>
    /// Inform this {@link ScorerSupplier} that its returned scorers produce scores that get passed to
    /// the collector, as opposed to partial scores that then need to get combined (e.g. summed up).
    /// Note that this method also gets called if scores are not requested, e.g. because the score mode
    /// is {@link ScoreMode#COMPLETE_NO_SCORES}, so implementations should look at both the score mode
    /// and this boolean to know whether to prepare for reacting to {@link
    /// Scorer#setMinCompetitiveScore(float)} calls.
    /// </summary>
    public virtual void SetTopLevelScoringClause()
    {
    }

    public Org.Apache.Lucene.Search.Scorer this[long leadCost]
    {
        get
        {
            return Get(leadCost);
        }
    }
}