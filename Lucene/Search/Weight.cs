using Lucene.Index;
using Lucene.Util;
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
public abstract class Weight /*: SegmentCacheable*/
{
    public readonly Query parentQuery;
    /// <summary>
    /// Sole constructor, typically invoked by sub-classes.
    /// </summary>
    /// <param name = "query">the parent query</param>
    protected Weight(Query query)
    {
        this.parentQuery = query;
    }

    /// <summary>
    /// Returns {@link Matches} for a specific document, or {@code null} if the document does not match
    /// the parent query
    /// 
    /// <p>A query match that contains no position information (for example, a Point or DocValues
    /// query) will return {@link MatchesUtils#MATCH_WITH_NO_TERMS}
    /// </summary>
    /// <param name = "context">the reader's context to create the {@link Matches} for</param>
    /// <param name = "doc">the document's id relative to the given context's reader</param>
    /// <remarks>@lucene.experimental</remarks>
    public virtual Matches Matches(LeafReaderContext context, int doc)
    {
        ScorerSupplier scorerSupplier = ScorerSupplier(context);
        if (scorerSupplier == null)
        {
            return null;
        }

        Scorer scorer = scorerSupplier[1];
        TwoPhaseIterator twoPhase = scorer.TwoPhaseIterator();
        if (twoPhase == null)
        {
            if (scorer.GetEnumerator().Advance(doc) != doc)
            {
                return null;
            }
        }
        else
        {
            if (twoPhase.approximation.Advance(doc) != doc || twoPhase.Matches() == false)
            {
                return null;
            }
        }

        return MatchesUtils.MATCH_WITH_NO_TERMS;
    }

    /// <summary>
    /// An explanation of the score computation for the named document.
    /// </summary>
    /// <param name = "context">the readers context to create the {@link Explanation} for.</param>
    /// <param name = "doc">the document's id relative to the given context's reader</param>
    /// <returns>an Explanation for the score</returns>
    /// <exception cref = "IOException">if an {@link IOException} occurs</exception>
    public abstract Explanation Explain(LeafReaderContext context, int doc);
    /// <summary>
    /// The query that this concerns.
    /// </summary>
    public Query GetQuery()
    {
        return parentQuery;
    }

    /// <summary>
    /// Optional method that delegates to scorerSupplier.
    /// 
    /// <p>Returns a {@link Scorer} which can iterate in order over all matching documents and assign
    /// them a score. A scorer for the same {@link LeafReaderContext} instance may be requested
    /// multiple times as part of a single search call.
    /// 
    /// <p><b>NOTE:</b> null can be returned if no documents will be scored by this query.
    /// 
    /// <p><b>NOTE</b>: The returned {@link Scorer} does not have {@link LeafReader#getLiveDocs()}
    /// applied, they need to be checked on top.
    /// </summary>
    /// <param name = "context">the {@link lucene.index.LeafReaderContext} for which to return the
    ///     {@link Scorer}.</param>
    /// <returns>a {@link Scorer} which scores documents in/out-of order.</returns>
    /// <exception cref = "IOException">if there is a low-level I/O error</exception>
    public Scorer Scorer(LeafReaderContext context)
    {
        ScorerSupplier scorerSupplier = ScorerSupplier(context);
        if (scorerSupplier == null)
        {
            return null;
        }

        return scorerSupplier[long.MaxValue];
    }

    /// <summary>
    /// Get a {@link ScorerSupplier}, which allows knowing the cost of the {@link Scorer} before
    /// building it. A scorer supplier for the same {@link LeafReaderContext} instance may be requested
    /// multiple times as part of a single search call.
    /// 
    /// <p><strong>Note:</strong> It must return null if the scorer is null.
    /// </summary>
    /// <param name = "context">the leaf reader context</param>
    /// <returns>a {@link ScorerSupplier} providing the scorer, or null if scorer is null</returns>
    /// <exception cref = "IOException">if an IOException occurs</exception>
    /// <remarks>
    /// @seeScorer
    /// @seeDefaultScorerSupplier
    /// </remarks>
    public abstract ScorerSupplier ScorerSupplier(LeafReaderContext context);
    /// <summary>
    /// Helper method that delegates to {@link #scorerSupplier(LeafReaderContext)}. It is implemented
    /// as
    /// 
    /// <pre><code class="language-java">
    /// ScorerSupplier scorerSupplier = scorerSupplier(context);
    /// if (scorerSupplier == null) {
    ///   // No docs match
    ///   return null;
    /// }
    /// 
    /// scorerSupplier.setTopLevelScoringClause();
    /// return scorerSupplier.bulkScorer();
    /// </code></pre>
    /// 
    /// A bulk scorer for the same {@link LeafReaderContext} instance may be requested multiple times
    /// as part of a single search call.
    /// </summary>
    public BulkScorer BulkScorer(LeafReaderContext context)
    {
        ScorerSupplier scorerSupplier = ScorerSupplier(context);
        if (scorerSupplier == null)
        {
            // No docs match
            return null;
        }

        scorerSupplier.SetTopLevelScoringClause();
        return scorerSupplier.BulkScorer();
    }

    /// <summary>
    /// Counts the number of live documents that match a given {@link Weight#parentQuery} in a leaf.
    /// 
    /// <p>The default implementation returns -1 for every query. This indicates that the count could
    /// not be computed in sub-linear time.
    /// 
    /// <p>Specific query classes should override it to provide other accurate sub-linear
    /// implementations (that actually return the count). Look at {@link
    /// MatchAllDocsQuery#createWeight(IndexSearcher, ScoreMode, float)} for an example
    /// 
    /// <p>We use this property of the function to count hits in {@link IndexSearcher#count(Query)}.
    /// </summary>
    /// <param name = "context">the {@link lucene.index.LeafReaderContext} for which to return the
    ///     count.</param>
    /// <returns>integer count of the number of matches</returns>
    /// <exception cref = "IOException">if there is a low-level I/O error</exception>
    public virtual int Count(LeafReaderContext context)
    {
        return -1;
    }

    /// <summary>
    /// A wrap for default scorer supplier.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    protected sealed class DefaultScorerSupplier : ScorerSupplier
    {
        private readonly Scorer scorer;
        public DefaultScorerSupplier(Scorer scorer)
        {
            this.scorer = Objects.RequireNonNull(scorer, "Scorer must not be null");
        }

        public override Scorer Get(long leadCost)
        {
            return scorer;
        }

        public override long Cost()
        {
            return scorer.GetEnumerator().Cost();
        }
    }

    /// <summary>
    /// Just wraps a Scorer and performs top scoring using it.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public class DefaultBulkScorer : BulkScorer
    {
        private readonly Scorer scorer;
        private readonly DocIdSetIterator iterator;
        private readonly TwoPhaseIterator twoPhase;
        /// <summary>
        /// Sole constructor.
        /// </summary>
        public DefaultBulkScorer(Scorer scorer)
        {
            this.scorer = Objects.RequireNonNull(scorer);
            this.twoPhase = scorer.TwoPhaseIterator();
            if (twoPhase == null)
            {
                this.iterator = scorer.GetEnumerator();
            }
            else
            {
                this.iterator = twoPhase.approximation;
            }
        }

        public override long Cost()
        {
            return iterator.Cost();
        }

        public override int Score(LeafCollector collector, Bits acceptDocs, int min, int max)
        {
            collector.SetScorer(scorer);
            DocIdSetIterator competitiveIterator = collector.CompetitiveIterator();
            if (competitiveIterator != null)
            {
                if (competitiveIterator.DocID() > min)
                {
                    min = competitiveIterator.DocID();
                    // The competitive iterator may not match any docs in the range.
                    min = Math.Min(min, max);
                }
            }

            if (iterator.DocID() < min)
            {
                if (iterator.DocID() == min - 1)
                {
                    iterator.NextDoc();
                }
                else
                {
                    iterator.Advance(min);
                }
            }

            // These various specializations help save some null checks in a hot loop, but as importantly
            // if not more importantly, they help reduce the polymorphism of calls sites to nextDoc() and
            // collect() because only a subset of collectors produce a competitive iterator, and the set
            // of implementing classes for two-phase approximations is smaller than the set of doc id set
            // iterator implementations.
            if (twoPhase == null && competitiveIterator == null)
            {
                // Optimize simple iterators with collectors that can't skip
                ScoreIterator(collector, acceptDocs, iterator, max);
            }
            else if (competitiveIterator == null)
            {
                ScoreTwoPhaseIterator(collector, acceptDocs, iterator, twoPhase, max);
            }
            else if (twoPhase == null)
            {
                ScoreCompetitiveIterator(collector, acceptDocs, iterator, competitiveIterator, max);
            }
            else
            {
                ScoreTwoPhaseOrCompetitiveIterator(collector, acceptDocs, iterator, twoPhase, competitiveIterator, max);
            }

            return iterator.DocID();
        }

        private static void ScoreIterator(LeafCollector collector, Bits acceptDocs, DocIdSetIterator iterator, int max)
        {
            for (int doc = iterator.DocID(); doc < max; doc = iterator.NextDoc())
            {
                if (acceptDocs == null || acceptDocs[doc])
                {
                    collector.Collect(doc);
                }
            }
        }

        private static void ScoreTwoPhaseIterator(LeafCollector collector, Bits acceptDocs, DocIdSetIterator iterator, TwoPhaseIterator twoPhase, int max)
        {
            for (int doc = iterator.DocID(); doc < max; doc = iterator.NextDoc())
            {
                if ((acceptDocs == null || acceptDocs[doc]) && twoPhase.Matches())
                {
                    collector.Collect(doc);
                }
            }
        }

        private static void ScoreCompetitiveIterator(LeafCollector collector, Bits acceptDocs, DocIdSetIterator iterator, DocIdSetIterator competitiveIterator, int max)
        {
            for (int doc = iterator.DocID(); doc < max;)
            {
                // invariant
                if (Asserts.Enabled && !(competitiveIterator.DocID() <= doc))
                    throw new InvalidOperationException("competitiveIterator.DocID()<=doc");
                if (competitiveIterator.DocID() < doc)
                {
                    int competitiveNext = competitiveIterator.Advance(doc);
                    if (competitiveNext != doc)
                    {
                        doc = iterator.Advance(competitiveNext);
                        continue;
                    }
                }

                if ((acceptDocs == null || acceptDocs[doc]))
                {
                    collector.Collect(doc);
                }

                doc = iterator.NextDoc();
            }
        }

        private static void ScoreTwoPhaseOrCompetitiveIterator(LeafCollector collector, Bits acceptDocs, DocIdSetIterator iterator, TwoPhaseIterator twoPhase, DocIdSetIterator competitiveIterator, int max)
        {
            for (int doc = iterator.DocID(); doc < max;)
            {
                // invariant
                if (Asserts.Enabled && !(competitiveIterator.DocID() <= doc))
                    throw new InvalidOperationException("competitiveIterator.DocID()<=doc");
                if (competitiveIterator.DocID() < doc)
                {
                    int competitiveNext = competitiveIterator.Advance(doc);
                    if (competitiveNext != doc)
                    {
                        doc = iterator.Advance(competitiveNext);
                        continue;
                    }
                }

                if ((acceptDocs == null || acceptDocs[doc]) && twoPhase.Matches())
                {
                    collector.Collect(doc);
                }

                doc = iterator.NextDoc();
            }
        }
    }

    public abstract bool IsCacheable(Lucene.Index.LeafReaderContext ctx);
}