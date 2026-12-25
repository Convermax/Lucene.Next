using System.Collections;
using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// A query that generates the union of documents produced by its subqueries, and that scores each
/// document with the maximum score for that document as produced by any subquery, plus a tie
/// breaking increment for any additional matching subqueries. This is useful when searching for a
/// word in multiple fields with different boost factors (so that the fields cannot be combined
/// equivalently into a single search field). We want the primary score to be the one associated with
/// the highest boost, not the sum of the field scores (as BooleanQuery would give). If the query is
/// "albino elephant" this ensures that "albino" matching one field and "elephant" matching another
/// gets a higher score than "albino" matching both fields. To get this result, use both BooleanQuery
/// and DisjunctionMaxQuery: for each term a DisjunctionMaxQuery searches for it in each field, while
/// the set of these DisjunctionMaxQuery's is combined into a BooleanQuery. The tie breaker
/// capability allows results that include the same term in multiple fields to be judged better than
/// results that include this term in only the best of those multiple fields, without confusing this
/// with the better case of two different terms in the multiple fields.
/// </summary>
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

    /// <returns>An <c>Iterator&lt;Query&gt;</c> over the disjuncts</returns>
    public IEnumerator<Query> GetEnumerator()
    {
        return Disjuncts.GetEnumerator();
    }

    /// <summary>
    /// </summary>
    /// <returns>the disjuncts.</returns>
    public ICollection<Query> Disjuncts => Collections.UnmodifiableCollection(orderedQueries);

    /// <summary>
    /// </summary>
    /// <returns>tie breaker value for multiple matches.</returns>
    public float TieBreakerMultiplier => tieBreakerMultiplier;

    /// <summary>
    /// <para>
    /// Expert: the Weight for DisjunctionMaxQuery, used to normalize, score and explain these queries.
    /// </para>
    /// <para>
    /// NOTE: this API and implementation is subject to change suddenly in the next release.
    /// </para>
    /// </summary>
    internal class DisjunctionMaxWeight : Weight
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

        public override IMatches GetMatches(LeafReaderContext context, int doc)
        {
            IList<IMatches> mis = new List<IMatches>();
            foreach (Weight weight in weights)
            {
                IMatches mi = weight.GetMatches(context, doc);
                if (mi != null)
                {
                    mis.Add(mi);
                }
            }

            return MatchesUtils.FromSubMatches(mis);
        }

        public override ScorerSupplier GetScorerSupplier(LeafReaderContext context)
        {
            IList<ScorerSupplier> scorerSuppliers = new List<ScorerSupplier>();
            foreach (Weight w in weights)
            {
                ScorerSupplier ss = w.GetScorerSupplier(context);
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

            public override BulkScorer GetBulkScorer()
            {
                if (this.pclass.pclass.tieBreakerMultiplier == 0F && this.pclass.scoreMode == ScoreMode.TopScores)
                {
                    IList<BulkScorer> scorers = new List<BulkScorer>();
                    foreach (ScorerSupplier ss in scorerSuppliers)
                    {
                        scorers.Add(ss.GetBulkScorer());
                    }

                    return new DisjunctionMaxBulkScorer(scorers);
                }

                return base.GetBulkScorer();
            }

            public override long Cost
            {
                get
                {
                    if (cost == -1)
                    {
                        long cost = 0;
                        foreach (ScorerSupplier ss in scorerSuppliers)
                        {
                            cost += ss.Cost;
                        }

                        this.cost = cost;
                    }

                    return cost;
                }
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
            if (weights.Count > AbstractMultiTermQueryConstantScoreWrapper<MultiTermQuery>.BooleanRewriteTermCountThreshold)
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
                if (e.IsMatch)
                {
                    match = true;
                    subsOnMatch.Add(e);
                    double score = e.Value.DoubleValue;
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
                float score = (float)(max + otherSum * this.pclass.tieBreakerMultiplier);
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
        if (disjuncts.IsEmpty)
        {
            return new MatchNoDocsQuery("empty DisjunctionMaxQuery");
        }

        if (disjuncts.Count == 1)
        {
            return disjuncts.GetEnumerator().Next();
        }

        if (tieBreakerMultiplier == 1.0F)
        {
            BooleanQuery.Builder builder = new BooleanQuery.Builder();
            foreach (Query sub in disjuncts)
            {
                builder.Add(sub, Occur.Should);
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
        QueryVisitor v = visitor.GetSubVisitor(Occur.Should, this);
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
        return this.orderedQueries.Stream().Map((subquery) =>
        {
            if (subquery is BooleanQuery)
            {
                // wrap sub-bools in parens
                return "(" + subquery.ToString(field) + ")";
            }

            return subquery.ToString(field);
        }).Collect(Collectors.Joining(" | ", "(", ")" + ((tieBreakerMultiplier != 0.0F) ? "~" + JavaText.Format(tieBreakerMultiplier) : "")));
    }

    /// <summary>
    /// Return true if we represent the same query as other
    /// </summary>
    /// <param name = "other">another object</param>
    /// <returns>true if other is a DisjunctionMaxQuery with the same boost and the same subqueries, in
    ///     the same order, as us</returns>
    public override bool Equals(Query other)
    {
        return SameClassAs(other) && EqualsTo((DisjunctionMaxQuery)other);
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
        int h = ClassHash;
        h = 31 * h + FloatUtils.FloatToIntBits(tieBreakerMultiplier);
        h = 31 * h + disjuncts.GetHashCode();
        return h;
    }

    /// <returns>An <c>Iterator&lt;Query&gt;</c> over the disjuncts</returns>
    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
