using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// <para>
/// Expert: Calculate query weights and build query scorers.
/// </para>
/// <para>
/// The purpose of <see cref="Weight"/> is to ensure searching does not modify a <see cref="Query"/>, so that
/// a <see cref="Query"/> instance can be reused.
/// </para>
/// <para>
/// <see cref="IndexSearcher"/> dependent state of the query should reside in the <see cref="Weight"/>.
/// </para>
/// <para>
/// <c>Lucene.Index.LeafReader</c> dependent state should reside in the <see cref="GetScorer"/>.
/// </para>
/// <para>
/// Since <see cref="Weight"/> creates <see cref="GetScorer"/> instances for a given <c>Lucene.Index.LeafReaderContext</c> (<c>Scorer(Lucene.Index.LeafReaderContext)</c>) callers must maintain the relationship
/// between the searcher's top-level <see cref="IndexReaderContext"/> and the context used to create a
/// <see cref="GetScorer"/>.
/// </para>
/// <para>
/// A <c>Weight</c> is used in the following way:
/// </para>
/// <list type="number">
/// <item><description>A <c>Weight</c> is constructed by a top-level query, given a <c>IndexSearcher</c> (<see cref="Query.CreateWeight(IndexSearcher, ScoreMode, float)"/>).</description></item>
/// <item><description>A <c>Scorer</c> is constructed by <c>Scorer(Lucene.Index.LeafReaderContext)</c>.</description></item>
/// </list>
/// </summary>
/// <remarks>Since: 2.9</remarks>
public abstract class Weight
{
    protected internal readonly Query parentQuery;
    /// <summary>
    /// Sole constructor, typically invoked by sub-classes.
    /// </summary>
    /// <param name="query">the parent query</param>
    protected Weight(Query query)
    {
        this.parentQuery = query;
    }

    /// <summary>
    /// <para>
    /// Returns <see cref="Lucene.Search.IMatches"/> for a specific document, or <c>null</c> if the document does not match
    /// the parent query
    /// </para>
    /// <para>
    /// A query match that contains no position information (for example, a Point or DocValues
    /// query) will return <see cref="MatchesUtils.MatchWithNoTerms"/>
    /// </para>
    /// </summary>
    /// <param name="context">the reader's context to create the <see cref="Lucene.Search.IMatches"/> for</param>
    /// <param name="doc">the document's id relative to the given context's reader</param>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual IMatches GetMatches(LeafReaderContext context, int doc)
    {
        ScorerSupplier scorerSupplier = GetScorerSupplier(context);
        if (scorerSupplier == null)
        {
            return null;
        }

        Scorer scorer = scorerSupplier[1];
        TwoPhaseIterator twoPhase = scorer.GetTwoPhaseIterator();
        if (twoPhase == null)
        {
            if (scorer.GetIterator().Advance(doc) != doc)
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

        return MatchesUtils.MatchWithNoTerms;
    }

    /// <summary>
    /// An explanation of the score computation for the named document.
    /// </summary>
    /// <param name="context">the readers context to create the <see cref="Explanation"/> for.</param>
    /// <param name="doc">the document's id relative to the given context's reader</param>
    /// <returns>an Explanation for the score</returns>
    /// <exception cref="IOException">if an <see cref="IOException"/> occurs</exception>
    public abstract Explanation Explain(LeafReaderContext context, int doc);
    /// <summary>
    /// The query that this concerns.
    /// </summary>
    public Query Query => parentQuery;

    /// <summary>
    /// <para>
    /// Optional method that delegates to scorerSupplier.
    /// </para>
    /// <para>
    /// Returns a <see cref="Lucene.Search.Scorer"/> which can iterate in order over all matching documents and assign
    /// them a score. A scorer for the same <see cref="LeafReaderContext"/> instance may be requested
    /// multiple times as part of a single search call.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> null can be returned if no documents will be scored by this query.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: The returned <see cref="Lucene.Search.Scorer"/> does not have <c>LeafReader.GetLiveDocs()</c>
    /// applied, they need to be checked on top.
    /// </para>
    /// </summary>
    /// <param name="context">the <c>lucene.index.LeafReaderContext</c> for which to return the
    ///     <see cref="Lucene.Search.Scorer"/>.</param>
    /// <returns>a <see cref="Lucene.Search.Scorer"/> which scores documents in/out-of order.</returns>
    /// <exception cref="IOException">if there is a low-level I/O error</exception>
    public Scorer GetScorer(LeafReaderContext context)
    {
        ScorerSupplier scorerSupplier = GetScorerSupplier(context);
        if (scorerSupplier == null)
        {
            return null;
        }

        return scorerSupplier[long.MaxValue];
    }

    /// <summary>
    /// <para>
    /// Get a <see cref="Lucene.Search.ScorerSupplier"/>, which allows knowing the cost of the <see cref="Lucene.Search.Scorer"/> before
    /// building it. A scorer supplier for the same <see cref="LeafReaderContext"/> instance may be requested
    /// multiple times as part of a single search call.
    /// </para>
    /// <para>
    /// <b>Note:</b> It must return null if the scorer is null.
    /// </para>
    /// </summary>
    /// <param name="context">the leaf reader context</param>
    /// <returns>a <see cref="Lucene.Search.ScorerSupplier"/> providing the scorer, or null if scorer is null</returns>
    /// <exception cref="IOException">if an IOException occurs</exception>
    /// <seealso cref="Lucene.Search.Scorer"/>
    /// <seealso cref="DefaultScorerSupplier"/>
    public abstract ScorerSupplier GetScorerSupplier(LeafReaderContext context);
    /// <summary>
    /// Helper method that delegates to <see cref="GetScorerSupplier(LeafReaderContext)"/>. It is implemented
    /// as
    ///
    /// <code>
    /// ScorerSupplier scorerSupplier = scorerSupplier(context);
    /// if (scorerSupplier == null) {
    ///   // No docs match
    ///   return null;
    /// }
    ///
    /// scorerSupplier.setTopLevelScoringClause();
    /// return scorerSupplier.GetBulkScorer();
    /// </code>
    ///
    /// A bulk scorer for the same <see cref="LeafReaderContext"/> instance may be requested multiple times
    /// as part of a single search call.
    /// </summary>
    public BulkScorer GetBulkScorer(LeafReaderContext context)
    {
        ScorerSupplier scorerSupplier = GetScorerSupplier(context);
        if (scorerSupplier == null)
        {
            // No docs match
            return null;
        }

        scorerSupplier.SetTopLevelScoringClause();
        return scorerSupplier.GetBulkScorer();
    }

    /// <summary>
    /// <para>
    /// Counts the number of live documents that match a given <c>Weight.ParentQuery</c> in a leaf.
    /// </para>
    /// <para>
    /// The default implementation returns -1 for every query. This indicates that the count could
    /// not be computed in sub-linear time.
    /// </para>
    /// <para>
    /// Specific query classes should override it to provide other accurate sub-linear
    /// implementations (that actually return the count). Look at <see cref="MatchAllDocsQuery.CreateWeight(IndexSearcher, ScoreMode, float)"/> for an example
    /// </para>
    /// <para>
    /// We use this property of the function to count hits in <see cref="IndexSearcher.Count(Query)"/>.
    /// </para>
    /// </summary>
    /// <param name="context">the <c>lucene.index.LeafReaderContext</c> for which to return the
    ///     count.</param>
    /// <returns>integer count of the number of matches</returns>
    /// <exception cref="IOException">if there is a low-level I/O error</exception>
    public virtual int Count(LeafReaderContext context)
    {
        return -1;
    }

    /// <summary>
    /// A wrap for default scorer supplier.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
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

        public override long Cost => scorer.GetIterator().Cost;
    }

    /// <summary>
    /// Just wraps a Scorer and performs top scoring using it.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    protected internal class DefaultBulkScorer : BulkScorer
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
            this.twoPhase = scorer.GetTwoPhaseIterator();
            if (twoPhase == null)
            {
                this.iterator = scorer.GetIterator();
            }
            else
            {
                this.iterator = twoPhase.approximation;
            }
        }

        public override long Cost => iterator.Cost;

        public override int Score(ILeafCollector collector, IBits acceptDocs, int min, int max)
        {
            collector.SetScorer(scorer);
            DocIdSetIterator competitiveIterator = collector.GetCompetitiveIterator();
            if (competitiveIterator != null)
            {
                if (competitiveIterator.DocID > min)
                {
                    min = competitiveIterator.DocID;
                    // The competitive iterator may not match any docs in the range.
                    min = Math.Min(min, max);
                }
            }

            if (iterator.DocID < min)
            {
                if (iterator.DocID == min - 1)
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
                IEndingCollector ending = IEndingCollector.Ask(collector);
                if (ending == null)
                {
                    ScoreIterator(collector, acceptDocs, iterator, max);
                }
                else if (ScoreIterator(ending, collector, acceptDocs, iterator, max) == false)
                {
                    return DocIdSetIterator.NoMoreDocs;
                }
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

            return iterator.DocID;
        }

        private static void ScoreIterator(ILeafCollector collector, IBits acceptDocs, DocIdSetIterator iterator, int max)
        {
            for (int doc = iterator.DocID; doc < max; doc = iterator.NextDoc())
            {
                if (acceptDocs == null || acceptDocs[doc])
                {
                    collector.Collect(doc);
                }
            }
        }

        // False if the collector wants no more documents
        private static bool ScoreIterator(IEndingCollector ending, ILeafCollector collector, IBits acceptDocs, DocIdSetIterator iterator, int max)
        {
            bool ended = false;
            for (int doc = iterator.DocID; doc < max && ended == false; doc = iterator.NextDoc())
            {
                if (acceptDocs == null || acceptDocs[doc])
                {
                    collector.Collect(doc);
                    ended = ending.HasEnded;
                }
            }

            ending.CallerAsks = false;
            return ended == false;
        }

        private static void ScoreTwoPhaseIterator(ILeafCollector collector, IBits acceptDocs, DocIdSetIterator iterator, TwoPhaseIterator twoPhase, int max)
        {
            for (int doc = iterator.DocID; doc < max; doc = iterator.NextDoc())
            {
                if ((acceptDocs == null || acceptDocs[doc]) && twoPhase.Matches())
                {
                    collector.Collect(doc);
                }
            }
        }

        private static void ScoreCompetitiveIterator(ILeafCollector collector, IBits acceptDocs, DocIdSetIterator iterator, DocIdSetIterator competitiveIterator, int max)
        {
            for (int doc = iterator.DocID; doc < max;)
            {
                // invariant
                if (Asserts.Enabled && !(competitiveIterator.DocID <= doc))
                    throw new InvalidOperationException("competitiveIterator.DocID()<=doc");
                if (competitiveIterator.DocID < doc)
                {
                    int competitiveNext = competitiveIterator.Advance(doc);
                    if (competitiveNext != doc)
                    {
                        doc = iterator.Advance(competitiveNext);
                        continue;
                    }
                }

                if (acceptDocs == null || acceptDocs[doc])
                {
                    collector.Collect(doc);
                }

                doc = iterator.NextDoc();
            }
        }

        private static void ScoreTwoPhaseOrCompetitiveIterator(ILeafCollector collector, IBits acceptDocs, DocIdSetIterator iterator, TwoPhaseIterator twoPhase, DocIdSetIterator competitiveIterator, int max)
        {
            for (int doc = iterator.DocID; doc < max;)
            {
                // invariant
                if (Asserts.Enabled && !(competitiveIterator.DocID <= doc))
                    throw new InvalidOperationException("competitiveIterator.DocID()<=doc");
                if (competitiveIterator.DocID < doc)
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

    public abstract bool IsCacheable(LeafReaderContext ctx);
}
