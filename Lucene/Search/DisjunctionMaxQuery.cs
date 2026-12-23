using Lucene.Index;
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
public sealed class DisjunctionMaxQuery : Query, IEnumerable<Query>
{
    /* The subqueries */
    private readonly Multiset<Query> disjuncts = new Multiset<Query>();
    // used for toString()
    private readonly IList<Query> orderedQueries;
    /* Multiple of the non-max disjunct scores added into our final score.  Non-zero values support tie-breaking. */
    private readonly float tieBreakerMultiplier;
    /// <summary>
    /// Creates a new DisjunctionMaxQuery
    /// </summary>
    /// <param name = "disjuncts">a collection of all the disjunct queries to add</param>
    /// <param name = "tieBreakerMultiplier">the score of each non-maximum disjunct for a document is multiplied
    ///     by this weight and added into the final score. If non-zero, the value should be small, on
    ///     the order of 0.1, which says that 10 occurrences of word in a lower-scored field that is
    ///     also in a higher scored field is just as good as a unique word in the lower scored field
    ///     (i.e., one that is not in any higher scored field.</param>
    public DisjunctionMaxQuery(IEnumerable<Query> disjuncts, float tieBreakerMultiplier)
    {
        Objects.RequireNonNull(disjuncts, "Collection of Query objects must not be null");
        if (tieBreakerMultiplier < 0 || tieBreakerMultiplier > 1)
        {
            throw new ArgumentException("tieBreakerMultiplier must be in [0, 1]");
        }

        this.tieBreakerMultiplier = tieBreakerMultiplier;
        this.disjuncts.AddAll(disjuncts);
        // order from the caller
        this.orderedQueries = new List<Query>(disjuncts);
    }

    /// <summary>
    /// </summary>
    /// <returns>An {@code Iterator<Query>} over the disjuncts</returns>
    public IEnumerator<Query> GetEnumerator()
    {
        return GetDisjuncts().GetEnumerator();
    }

    /// <summary>
    /// </summary>
    /// <returns>the disjuncts.</returns>
    public ICollection<Query> GetDisjuncts()
    {
        return Collections.UnmodifiableCollection(orderedQueries);
    }

    /// <summary>
    /// </summary>
    /// <returns>tie breaker value for multiple matches.</returns>
    public float GetTieBreakerMultiplier()
    {
        return tieBreakerMultiplier;
    }

    /// <summary>
    /// Expert: the Weight for DisjunctionMaxQuery, used to normalize, score and explain these queries.
    /// 
    /// <p>NOTE: this API and implementation is subject to change suddenly in the next release.
    /// </summary>
    protected class DisjunctionMaxWeight : Weight
    {
        /// <summary>
        /// The Weights for our subqueries, in 1-1 correspondence with disjuncts
        /// </summary>
        protected readonly List<Weight> weights = new List<Weight>(); // The Weight's for our subqueries, in 1-1 correspondence with disjuncts
        private readonly ScoreMode scoreMode;
        /// <summary>
        /// Construct the Weight for this Query searched by searcher. Recursively construct subquery
        /// weights.
        /// </summary>
        public DisjunctionMaxWeight(DisjunctionMaxQuery pclass, IndexSearcher searcher, ScoreMode scoreMode, float boost) : base(pclass)
        {
            this.pclass = pclass;
            foreach (Query disjunctQuery in this.pclass.disjuncts)
            {
                weights.Add(searcher.CreateWeight(disjunctQuery, scoreMode, boost));
            }

            this.scoreMode = scoreMode;
        }

        public override Matches Matches(LeafReaderContext context, int doc)
        {
            IList<Matches> mis = new List<Matches>();
            foreach (Weight weight in weights)
            {
                Matches mi = weight.Matches(context, doc);
                if (mi != null)
                {
                    mis.Add(mi);
                }
            }

            return MatchesUtils.FromSubMatches(mis);
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            IList<ScorerSupplier> scorerSuppliers = new List<ScorerSupplier>();
            foreach (Weight w in weights)
            {
                ScorerSupplier ss = w.ScorerSupplier(context);
                if (ss != null)
                {
                    scorerSuppliers.Add(ss);
                }
            }

            if (scorerSuppliers.IsEmpty())
            {
                return null;
            }
            else if (scorerSuppliers.Count == 1)
            {
                return scorerSuppliers[0];
            }
            else
            {
                return new AnonymousScorerSupplier(this, scorerSuppliers);
            }
        }

        private sealed class AnonymousScorerSupplier : ScorerSupplier
        {
            private long cost = -1;
            public override Scorer Get(long leadCost)
            {
                IList<Scorer> scorers = new List<Scorer>();
                foreach (ScorerSupplier ss in scorerSuppliers)
                {
                    scorers.Add(ss[leadCost]);
                }

                return new DisjunctionMaxScorer(this.pclass.pclass.tieBreakerMultiplier, scorers, this.pclass.scoreMode, leadCost);
            }

            public override BulkScorer BulkScorer()
            {
                if (this.pclass.pclass.tieBreakerMultiplier == 0F && this.pclass.scoreMode == ScoreMode.TOP_SCORES)
                {
                    IList<BulkScorer> scorers = new List<BulkScorer>();
                    foreach (ScorerSupplier ss in scorerSuppliers)
                    {
                        scorers.Add(ss.BulkScorer());
                    }

                    return new DisjunctionMaxBulkScorer(scorers);
                }

                return base.BulkScorer();
            }

            public override long Cost()
            {
                if (cost == -1)
                {
                    long cost = 0;
                    foreach (ScorerSupplier ss in scorerSuppliers)
                    {
                        cost += ss.Cost();
                    }

                    this.cost = cost;
                }

                return cost;
            }

            public override void SetTopLevelScoringClause()
            {
                if (this.pclass.pclass.tieBreakerMultiplier == 0)
                {
                    foreach (ScorerSupplier ss in scorerSuppliers)
                    {
                        // sub scorers need to be able to skip too as calls to setMinCompetitiveScore get
                        // propagated
                        ss.SetTopLevelScoringClause();
                    }
                }
            }

            private readonly DisjunctionMaxWeight pclass;
            private readonly IList<ScorerSupplier> scorerSuppliers;
            public AnonymousScorerSupplier(DisjunctionMaxWeight pclass, IList<ScorerSupplier> scorerSuppliers)
            {
                this.pclass = pclass;
                this.scorerSuppliers = scorerSuppliers;
            }
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            if (weights.Count > AbstractMultiTermQueryConstantScoreWrapper<MultiTermQuery>.BOOLEAN_REWRITE_TERM_COUNT_THRESHOLD)
            {
                // Disallow caching large dismax queries to not encourage users
                // to build large dismax queries as a workaround to the fact that
                // we disallow caching large TermInSetQueries.
                return false;
            }

            foreach (Weight w in weights)
            {
                if (w.IsCacheable(ctx) == false)
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Explain the score we computed for doc
        /// </summary>
        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            bool match = false;
            double max = 0;
            double otherSum = 0;
            IList<Explanation> subsOnMatch = new List<Explanation>();
            IList<Explanation> subsOnNoMatch = new List<Explanation>();
            foreach (Weight wt in weights)
            {
                Explanation e = wt.Explain(context, doc);
                if (e.IsMatch())
                {
                    match = true;
                    subsOnMatch.Add(e);
                    double score = e.GetValue().DoubleValue();
                    if (score >= max)
                    {
                        otherSum += max;
                        max = score;
                    }
                    else
                    {
                        otherSum += score;
                    }
                }
                else if (match == false)
                {
                    subsOnNoMatch.Add(e);
                }
            }

            if (match)
            {
                float score = (float)((max + otherSum * this.pclass.tieBreakerMultiplier));
                string desc = this.pclass.tieBreakerMultiplier == 0.0F ? "max of:" : "max plus " + JavaText.Format(this.pclass.tieBreakerMultiplier) + " times others of:";
                return Explanation.Match(score, desc, subsOnMatch);
            }
            else
            {
                return Explanation.NoMatch("No matching clause", subsOnNoMatch);
            }
        }

        private readonly DisjunctionMaxQuery pclass;
    }

    // end of DisjunctionMaxWeight inner class
    /// <summary>
    /// Create the Weight used to score us
    /// </summary>
    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return new DisjunctionMaxWeight(this, searcher, scoreMode, boost);
    }

    /// <summary>
    /// Optimize our representation and our subqueries representations
    /// </summary>
    /// <returns>an optimized copy of us (which may not be a copy if there is nothing to optimize)</returns>
    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        if (disjuncts.IsEmpty())
        {
            return new MatchNoDocsQuery("empty DisjunctionMaxQuery");
        }

        if (disjuncts.Size() == 1)
        {
            return disjuncts.GetEnumerator().Next();
        }

        if (tieBreakerMultiplier == 1.0F)
        {
            BooleanQuery.Builder builder = new BooleanQuery.Builder();
            foreach (Query sub in disjuncts)
            {
                builder.Add(sub, BooleanClause.Occur.SHOULD);
            }

            return builder.Build();
        }

        bool actuallyRewritten = false;
        IList<Query> rewrittenDisjuncts = new List<Query>();
        foreach (Query sub in disjuncts)
        {
            Query rewrittenSub = sub.Rewrite(indexSearcher);
            if (rewrittenSub != sub || rewrittenSub is MatchNoDocsQuery)
            {
                actuallyRewritten = true;
            }

            if (rewrittenSub is MatchNoDocsQuery == false)
            {
                rewrittenDisjuncts.Add(rewrittenSub);
            }
        }

        if (actuallyRewritten == false)
        {
            return base.Rewrite(indexSearcher);
        }

        if (rewrittenDisjuncts.IsEmpty())
        {
            return new MatchNoDocsQuery("empty DisjunctionMaxQuery");
        }

        if (rewrittenDisjuncts.Count == 1)
        {
            return rewrittenDisjuncts[0];
        }

        return new DisjunctionMaxQuery(rewrittenDisjuncts, tieBreakerMultiplier);
    }

    public override void Visit(QueryVisitor visitor)
    {
        QueryVisitor v = visitor.GetSubVisitor(BooleanClause.Occur.SHOULD, this);
        foreach (Query q in disjuncts)
        {
            q.Visit(v);
        }
    }

    /// <summary>
    /// Prettyprint us.
    /// </summary>
    /// <param name = "field">the field to which we are applied</param>
    /// <returns>a string that shows what we do, of the form "(disjunct1 | disjunct2 | ... |
    ///     disjunctn)^boost"</returns>
    public override string ToString(string field)
    {
        return this.orderedQueries.Stream().Map(((subquery) =>
        {
            if (subquery is BooleanQuery)
            {
                // wrap sub-bools in parens
                return "(" + subquery.ToString(field) + ")";
            }

            return subquery.ToString(field);
        })).Collect(Collectors.Joining(" | ", "(", ")" + ((tieBreakerMultiplier != 0.0F) ? "~" + JavaText.Format(tieBreakerMultiplier) : "")));
    }

    /// <summary>
    /// Return true if we represent the same query as other
    /// </summary>
    /// <param name = "other">another object</param>
    /// <returns>true if other is a DisjunctionMaxQuery with the same boost and the same subqueries, in
    ///     the same order, as us</returns>
    public override bool Equals(Query other)
    {
        return SameClassAs(other) && EqualsTo((DisjunctionMaxQuery)(other));
    }

    private bool EqualsTo(DisjunctionMaxQuery other)
    {
        return tieBreakerMultiplier == other.tieBreakerMultiplier && Objects.Equals(disjuncts, other.disjuncts);
    }

    /// <summary>
    /// Compute a hash code for hashing us
    /// </summary>
    /// <returns>the hash code</returns>
    public override int GetHashCode()
    {
        int h = ClassHash();
        h = 31 * h + FloatUtils.FloatToIntBits(tieBreakerMultiplier);
        h = 31 * h + disjuncts.GetHashCode();
        return h;
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
