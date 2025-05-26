using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Util;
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
public abstract class Weight : SegmentCacheable
{
    protected readonly Query parentQuery;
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
            if (twoPhase.Approximation().Advance(doc) != doc || twoPhase.Matches() == false)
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
    /// <param name = "context">the {@link org.apache.lucene.index.LeafReaderContext} for which to return the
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
    /// <pre class="prettyprint">
    /// ScorerSupplier scorerSupplier = scorerSupplier(context);
    /// if (scorerSupplier == null) {
    ///   // No docs match
    ///   return null;
    /// }
    /// 
    /// scorerSupplier.setTopLevelScoringClause();
    /// return scorerSupplier.bulkScorer();
    /// </pre>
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
    /// <param name = "context">the {@link org.apache.lucene.index.LeafReaderContext} for which to return the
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
    protected class DefaultBulkScorer : BulkScorer
    {
        private readonly Scorer scorer;
        private readonly DocIdSetIterator iterator;
        private readonly TwoPhaseIterator twoPhase;
        /// <summary>
        /// Sole constructor.
        /// </summary>
        public DefaultBulkScorer(Scorer scorer)
        {
            if (scorer == null)
            {
                throw new NullReferenceException();
            }

            this.scorer = scorer;
            this.iterator = scorer.GetEnumerator();
            this.twoPhase = scorer.TwoPhaseIterator();
        }

        public override long Cost()
        {
            return iterator.Cost();
        }

        public override int Score(LeafCollector collector, Bits acceptDocs, int min, int max)
        {
            collector.SetScorer(scorer);
            DocIdSetIterator scorerIterator = twoPhase == null ? iterator : twoPhase.Approximation();
            DocIdSetIterator competitiveIterator = collector.CompetitiveIterator();
            if (competitiveIterator == null && scorerIterator.DocID() == -1 && min == 0 && max == DocIdSetIterator.NO_MORE_DOCS)
            {
                ScoreAll(collector, scorerIterator, twoPhase, acceptDocs);
                return DocIdSetIterator.NO_MORE_DOCS;
            }
            else
            {
                return ScoreRange(collector, scorerIterator, twoPhase, competitiveIterator, acceptDocs, min, max);
            }
        }

        /// <summary>
        /// Specialized method to bulk-score a range of hits; we separate this from {@link #scoreAll} to
        /// help out hotspot. See <a 
        ///href="https://issues.apache.org/jira/browse/LUCENE-5487">LUCENE-5487</a>
        /// </summary>
        internal static int ScoreRange(LeafCollector collector, DocIdSetIterator iterator, TwoPhaseIterator twoPhase, DocIdSetIterator competitiveIterator, Bits acceptDocs, int min, int max)
        {
            if (competitiveIterator != null)
            {
                if (competitiveIterator.DocID() > min)
                {
                    min = competitiveIterator.DocID();
                    // The competitive iterator may not match any docs in the range.
                    min = Math.Min(min, max);
                }
            }

            int doc = iterator.DocID();
            if (doc < min)
            {
                if (doc == min - 1)
                {
                    doc = iterator.NextDoc();
                }
                else
                {
                    doc = iterator.Advance(min);
                }
            }

            if (twoPhase == null && competitiveIterator == null)
            {
                // Optimize simple iterators with collectors that can't skip
                while (doc < max)
                {
                    if (acceptDocs == null || acceptDocs[doc])
                    {
                        collector.Collect(doc);
                    }

                    doc = iterator.NextDoc();
                }
            }
            else
            {
                while (doc < max)
                {
                    if (competitiveIterator != null)
                    {
                        if (!(competitiveIterator.DocID() <= doc))
                            Debug.Fail("competitiveIterator.DocID()<=doc");
                        if (competitiveIterator.DocID() < doc)
                        {
                            competitiveIterator.Advance(doc);
                        }

                        if (competitiveIterator.DocID() != doc)
                        {
                            doc = iterator.Advance(competitiveIterator.DocID());
                            continue;
                        }
                    }

                    if ((acceptDocs == null || acceptDocs[doc]) && (twoPhase == null || twoPhase.Matches()))
                    {
                        collector.Collect(doc);
                    }

                    doc = iterator.NextDoc();
                }
            }

            return doc;
        }

        /// <summary>
        /// Specialized method to bulk-score all hits; we separate this from {@link #scoreRange} to help
        /// out hotspot. See <a href="https://issues.apache.org/jira/browse/LUCENE-5487">LUCENE-5487</a>
        /// </summary>
        internal static void ScoreAll(LeafCollector collector, DocIdSetIterator iterator, TwoPhaseIterator twoPhase, Bits acceptDocs)
        {
            if (twoPhase == null)
            {
                for (int doc = iterator.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = iterator.NextDoc())
                {
                    if (acceptDocs == null || acceptDocs[doc])
                    {
                        collector.Collect(doc);
                    }
                }
            }
            else
            {
                // The scorer has an approximation, so run the approximation first, then check acceptDocs,
                // then confirm
                for (int doc = iterator.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = iterator.NextDoc())
                {
                    if ((acceptDocs == null || acceptDocs[doc]) && twoPhase.Matches())
                    {
                        collector.Collect(doc);
                    }
                }
            }
        }
    }

    public abstract bool IsCacheable(Org.Apache.Lucene.Index.LeafReaderContext ctx);
}