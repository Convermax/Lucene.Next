using System.Collections;
using System.Text;
using Lucene.Index;
using Lucene.Search.Similarities;
using static Lucene.Search.BooleanClause;

namespace Lucene.Search;

/// <summary>
/// A Query that matches documents matching boolean combinations of other queries, e.g. <see cref="TermQuery"/>s, <see cref="PhraseQuery"/>s or other BooleanQuery instances.
/// </summary>
public class BooleanQuery : Query, IEnumerable<BooleanClause>
{
    /// <summary>
    /// A builder for boolean queries.
    /// </summary>
    public class Builder
    {
        private int minimumNumberShouldMatch;
        private readonly IList<BooleanClause> clauses = new List<BooleanClause>();
        /// <summary>
        /// Sole constructor.
        /// </summary>
        public Builder()
        {
        }

        /// <summary>
        /// <para>
        /// Specifies a minimum number of the optional BooleanClauses which must be satisfied.
        /// </para>
        /// <para>
        /// By default no optional clauses are necessary for a match (unless there are no required
        /// clauses). If this method is used, then the specified number of clauses is required.
        /// </para>
        /// <para>
        /// Use of this method is totally independent of specifying that any specific clauses are
        /// required (or prohibited). This number will only be compared against the number of matching
        /// optional clauses.
        /// </para>
        /// </summary>
        /// <param name="min">the number of optional clauses that must match</param>
        public virtual BooleanQuery.Builder SetMinimumNumberShouldMatch(int min)
        {
            this.minimumNumberShouldMatch = min;
            return this;
        }

        /// <summary>
        /// Add a new clause to this <c>Builder</c>. Note that the order in which clauses are added does
        /// not have any impact on matching documents or query performance.
        /// </summary>
        /// <exception cref="Lucene.Search.IndexSearcher.TooManyClauses">if the new number of clauses exceeds the maximum clause
        ///     number</exception>
        public virtual BooleanQuery.Builder Add(BooleanClause clause)
        {
            // We do the final deep check for max clauses count limit during
            // <code>IndexSearcher.rewrite</code> but do this check to short
            // circuit in case a single query holds more than numClauses
            //
            // NOTE: this is not just an early check for optimization -- it's
            // necessary to prevent run-away 'rewriting' of bad queries from
            // creating BQ objects that might eat up all the Heap.
            if (clauses.Count >= IndexSearcher.maxClauseCount)
            {
                throw new IndexSearcher.TooManyClauses();
            }

            clauses.Add(clause);
            return this;
        }

        /// <summary>
        /// Add a collection of BooleanClauses to this <c>Builder</c>. Note that the order in which
        /// clauses are added does not have any impact on matching documents or query performance.
        /// </summary>
        /// <exception cref="Lucene.Search.IndexSearcher.TooManyClauses">if the new number of clauses exceeds the maximum clause
        ///     number</exception>
        public virtual BooleanQuery.Builder Add(ICollection<BooleanClause> collection)
        {
            // see #addClause(BooleanClause)
            if ((clauses.Count + collection.Count) > IndexSearcher.maxClauseCount)
            {
                throw new IndexSearcher.TooManyClauses();
            }

            clauses.AddAll(collection);
            return this;
        }

        /// <summary>
        /// Add a new clause to this <c>Builder</c>. Note that the order in which clauses are added does
        /// not have any impact on matching documents or query performance.
        /// </summary>
        /// <exception cref="Lucene.Search.IndexSearcher.TooManyClauses">if the new number of clauses exceeds the maximum clause
        ///     number</exception>
        public virtual BooleanQuery.Builder Add(Query query, BooleanClause.Occur occur)
        {
            return Add(new BooleanClause(query, occur));
        }

        /// <summary>
        /// Create a new <see cref="BooleanQuery"/> based on the parameters that have been set on this builder.
        /// </summary>
        public virtual BooleanQuery Build()
        {
            return new BooleanQuery(minimumNumberShouldMatch, Collections.UnmodifiableList(clauses.ToList()));
        }
    }

    private readonly int minimumNumberShouldMatch;
    // used for toString() and getClauses()
    private readonly IList<BooleanClause> clauses;
    // WARNING: Do not let clauseSets escape from this class as it breaks immutability:
    // used for equals/hashCode
    private readonly Dictionary<BooleanClause.Occur, ICollection<Query>> clauseSets;
    private BooleanQuery(int minimumNumberShouldMatch, IList<BooleanClause> clauses)
    {
        this.minimumNumberShouldMatch = minimumNumberShouldMatch;
        this.clauses = clauses;
        clauseSets = new EnumMap<BooleanClause.Occur, ICollection<Query>>(typeof(BooleanClause.Occur));
        // duplicates matter for SHOULD and MUST, but not for FILTER and MUST_NOT
        // in the order of the enum, which is how Java's EnumMap lists them
        clauseSets.Put(Occur.MUST, new Multiset<Query>());
        clauseSets.Put(Occur.FILTER, new HashSet<Query>());
        clauseSets.Put(Occur.SHOULD, new Multiset<Query>());
        clauseSets.Put(Occur.MUST_NOT, new HashSet<Query>());
        foreach (BooleanClause clause in clauses)
        {
            clauseSets[clause.occur].Add(clause.query);
        }
    }

    /// <summary>
    /// Gets the minimum number of the optional BooleanClauses which must be satisfied.
    /// </summary>
    public virtual int GetMinimumNumberShouldMatch()
    {
        return minimumNumberShouldMatch;
    }

    /// <summary>
    /// Return a list of the clauses of this <see cref="BooleanQuery"/>.
    /// </summary>
    public virtual IList<BooleanClause> Clauses()
    {
        return clauses;
    }

    /// <summary>
    /// Return the collection of queries for the given <see cref="Occur"/>.
    /// </summary>
    public virtual ICollection<Query> GetClauses(BooleanClause.Occur occur)
    {
        // turn this immutable here, because we need to preserve the correct collection types for
        // equals/hashCode!
        return Collections.UnmodifiableCollection(clauseSets[occur]);
    }

    /// <summary>
    /// Whether this query is a pure disjunction, ie. it only has SHOULD clauses and it is enough for a
    /// single clause to match for this boolean query to match.
    /// </summary>
    internal virtual bool IsPureDisjunction()
    {
        return clauses.Count == GetClauses(Occur.SHOULD).Count && minimumNumberShouldMatch <= 1;
    }

    /// <summary>
    /// Whether this query is a two clause disjunction with two term query clauses.
    /// </summary>
    internal virtual bool IsTwoClausePureDisjunctionWithTerms()
    {
        return clauses.Count == 2 && IsPureDisjunction() && clauses[0].query is TermQuery && clauses[1].query is TermQuery;
    }

    /// <summary>
    /// Rewrite a single two clause disjunction query with terms to two term queries and a conjunction
    /// query using the inclusion–exclusion principle.
    /// </summary>
    internal virtual Query[] RewriteTwoClauseDisjunctionWithTermsForCount(IndexSearcher indexSearcher)
    {
        BooleanQuery.Builder newQuery = new BooleanQuery.Builder();
        Query[] queries = new Query[3];
        for (int i = 0; i < clauses.Count; i++)
        {
            TermQuery termQuery = (TermQuery)clauses[i].query;
            // Optimization will count term query several times so use cache to avoid multiple terms
            // dictionary lookups
            if (termQuery.GetTermStates() == null)
            {
                termQuery = new TermQuery(termQuery.GetTerm(), TermStates.Build(indexSearcher, termQuery.GetTerm(), false));
            }

            newQuery.Add(termQuery, Occur.MUST);
            queries[i] = termQuery;
        }

        queries[2] = newQuery.Build();
        return queries;
    }

    /// <summary>
    /// Returns an iterator on the clauses in this query. It implements the <see cref="IEnumerable{T}"/> interface
    /// to make it possible to do:
    ///
    /// <code>
    /// for (BooleanClause clause : booleanQuery) {}
    /// </code>
    /// </summary>
    public virtual IEnumerator<BooleanClause> GetEnumerator()
    {
        return clauses.GetEnumerator();
    }

    // Utility method for rewriting BooleanQuery when scores are not needed.
    // This is called from ConstantScoreQuery#rewrite
    internal virtual BooleanQuery RewriteNoScoring()
    {
        bool actuallyRewritten = false;
        BooleanQuery.Builder newQuery = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(GetMinimumNumberShouldMatch());
        bool keepShould = GetMinimumNumberShouldMatch() > 0 || (clauseSets[Occur.MUST].Count + clauseSets[Occur.FILTER].Count == 0);
        foreach (BooleanClause clause in clauses)
        {
            Query query = clause.query;
            // NOTE: rewritingNoScoring() should not call rewrite(), otherwise this
            // method could run in exponential time with the depth of the query as
            // every new level would rewrite 2x more than its parent level.
            Query rewritten = query;
            if (rewritten is BoostQuery bq)
            {
                rewritten = bq.GetQuery();
            }

            if (rewritten is ConstantScoreQuery csq)
            {
                rewritten = csq.GetQuery();
            }

            if (rewritten is BooleanQuery bq2)
            {
                rewritten = bq2.RewriteNoScoring();
            }

            BooleanClause.Occur occur = clause.occur;
            if (occur == Occur.SHOULD && keepShould == false)
            {
                // ignore clause
                actuallyRewritten = true;
            }
            else if (occur == Occur.MUST)
            {
                // replace MUST clauses with FILTER clauses
                newQuery.Add(rewritten, Occur.FILTER);
                actuallyRewritten = true;
            }
            else if (query != rewritten)
            {
                newQuery.Add(rewritten, occur);
                actuallyRewritten = true;
            }
            else
            {
                newQuery.Add(clause);
            }
        }

        if (actuallyRewritten == false)
        {
            return this;
        }

        return newQuery.Build();
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return new BooleanWeight(this, searcher, scoreMode, boost);
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        if (clauses.Count == 0)
        {
            return new MatchNoDocsQuery("empty BooleanQuery");
        }

        // Queries with no positive clauses have no matches
        if (clauses.Count == clauseSets[Occur.MUST_NOT].Count)
        {
            return new MatchNoDocsQuery("pure negative BooleanQuery");
        }

        // optimize 1-clause queries
        if (clauses.Count == 1)
        {
            BooleanClause c = clauses[0];
            Query query = c.query;
            if (minimumNumberShouldMatch == 1 && c.occur == Occur.SHOULD)
            {
                return query;
            }
            else if (minimumNumberShouldMatch == 0)
            {
                switch (c.occur)
                {
                    case Occur.SHOULD:
                    case Occur.MUST:
                        return query;
                    case Occur.FILTER:
                        // no scoring clauses, so return a score of 0
                        return new BoostQuery(new ConstantScoreQuery(query), 0);
                    case Occur.MUST_NOT:
                    default:
                        throw new InvalidOperationException();
                }
            }
        }

        // recursively rewrite
        {
            BooleanQuery.Builder builder = new BooleanQuery.Builder();
            builder.SetMinimumNumberShouldMatch(GetMinimumNumberShouldMatch());
            bool actuallyRewritten = false;
            foreach (BooleanClause clause in this)
            {
                Query query = clause.query;
                BooleanClause.Occur occur = clause.occur;
                Query rewritten;
                if (occur == Occur.FILTER || occur == Occur.MUST_NOT)
                {
                    // Clauses that are not involved in scoring can get some extra simplifications
                    rewritten = new ConstantScoreQuery(query).Rewrite(indexSearcher);
                    if (rewritten is ConstantScoreQuery csq)
                    {
                        rewritten = csq.GetQuery();
                    }
                }
                else
                {
                    rewritten = query.Rewrite(indexSearcher);
                }

                if (rewritten != query || query.GetType() == typeof(MatchNoDocsQuery))
                {
                    // rewrite clause
                    actuallyRewritten = true;
                    if (rewritten.GetType() == typeof(MatchNoDocsQuery))
                    {
                        switch (occur)
                        {
                            case Occur.SHOULD:
                            case Occur.MUST_NOT:
                                // the clause can be safely ignored
                                break;
                            case Occur.MUST:
                            case Occur.FILTER:
                                return rewritten;
                        }
                    }
                    else
                    {
                        builder.Add(rewritten, occur);
                    }
                }
                else
                {
                    // leave as-is
                    builder.Add(clause);
                }
            }

            if (actuallyRewritten)
            {
                return builder.Build();
            }
        }

        // remove duplicate FILTER and MUST_NOT clauses
        {
            int clauseCount = 0;
            foreach (ICollection<Query> queries in clauseSets.Values())
            {
                clauseCount += queries.Count;
            }

            if (clauseCount != clauses.Count)
            {
                // since clauseSets implicitly deduplicates FILTER and MUST_NOT
                // clauses, this means there were duplicates
                BooleanQuery.Builder rewritten = new BooleanQuery.Builder();
                rewritten.SetMinimumNumberShouldMatch(minimumNumberShouldMatch);
                foreach (var entry in clauseSets.EntrySet())
                {
                    BooleanClause.Occur occur = entry.GetKey();
                    foreach (Query query in entry.GetValue())
                    {
                        rewritten.Add(query, occur);
                    }
                }

                return rewritten.Build();
            }
        }

        // Check whether some clauses are both required and excluded
        ICollection<Query> mustNotClauses = clauseSets[Occur.MUST_NOT];
        if (!mustNotClauses.IsEmpty())
        {
            if (mustNotClauses.Stream().AnyMatch(clauseSets[Occur.FILTER].Contains))
            {
                return new MatchNoDocsQuery("FILTER clause also in MUST_NOT");
            }

            foreach (Query q in clauseSets[Occur.MUST])
            {
                Query unwrapped = q;
                if (q is BoostQuery boostQuery)
                {
                    unwrapped = boostQuery.GetQuery();
                }

                if (unwrapped is ConstantScoreQuery csq)
                {
                    unwrapped = csq.GetQuery();
                }

                if (mustNotClauses.Contains(unwrapped))
                {
                    return new MatchNoDocsQuery("MUST clause also in MUST_NOT");
                }
            }

            if (mustNotClauses.Contains(MatchAllDocsQuery.INSTANCE))
            {
                return new MatchNoDocsQuery("MUST_NOT clause is MatchAllDocsQuery");
            }
        }

        // remove FILTER clauses that are also MUST clauses or that match all documents
        if (clauseSets[Occur.FILTER].Count > 0)
        {
            HashSet<Query> filters = new HashSet<Query>(clauseSets[Occur.FILTER]);
            bool modified = false;
            if (filters.Count > 1 || clauseSets[Occur.MUST].IsEmpty() == false)
            {
                modified = filters.Remove(MatchAllDocsQuery.INSTANCE);
            }

            modified |= filters.RemoveAll(clauseSets[Occur.MUST]);
            if (modified)
            {
                BooleanQuery.Builder builder = new BooleanQuery.Builder();
                builder.SetMinimumNumberShouldMatch(GetMinimumNumberShouldMatch());
                foreach (BooleanClause clause in clauses)
                {
                    if (clause.occur != Occur.FILTER)
                    {
                        builder.Add(clause);
                    }
                }

                foreach (Query filter in filters)
                {
                    builder.Add(filter, Occur.FILTER);
                }

                return builder.Build();
            }
        }

        // convert FILTER clauses that are also SHOULD clauses to MUST clauses
        if (clauseSets[Occur.SHOULD].Count > 0 && clauseSets[Occur.FILTER].Count > 0)
        {
            ICollection<Query> filters = clauseSets[Occur.FILTER];
            ICollection<Query> shoulds = clauseSets[Occur.SHOULD];
            HashSet<Query> intersection = new HashSet<Query>(filters);
            intersection.RetainAll(shoulds);
            if (intersection.IsEmpty() == false)
            {
                BooleanQuery.Builder builder = new BooleanQuery.Builder();
                int minShouldMatch = GetMinimumNumberShouldMatch();
                foreach (BooleanClause clause in clauses)
                {
                    if (intersection.Contains(clause.query))
                    {
                        if (clause.occur == Occur.SHOULD)
                        {
                            builder.Add(new BooleanClause(clause.query, Occur.MUST));
                            minShouldMatch--;
                        }
                    }
                    else
                    {
                        builder.Add(clause);
                    }
                }

                builder.SetMinimumNumberShouldMatch(Math.Max(0, minShouldMatch));
                return builder.Build();
            }
        }

        // Deduplicate SHOULD clauses. Tracks total boost per query and which clauses have
        // explicit boosts. Uses Similarity.computeQueryTermWeight for unweighted duplicates
        // (e.g. "a a a"), falls back to linear boost sum when explicit boosts are present
        // (e.g. "a^2 a^3").
        if (clauseSets[Occur.SHOULD].Count > 0 && minimumNumberShouldMatch <= 1)
        {
            Query rewritten = DeduplicateClauses(indexSearcher, Occur.SHOULD);
            if (rewritten != null)
            {
                return rewritten;
            }
        }

        // Deduplicate MUST clauses — same approach as SHOULD above.
        if (clauseSets[Occur.MUST].Count > 0)
        {
            Query rewritten = DeduplicateClauses(indexSearcher, Occur.MUST);
            if (rewritten != null)
            {
                return rewritten;
            }
        }

        // Rewrite queries whose single scoring clause is a MUST clause on a
        // MatchAllDocsQuery to a ConstantScoreQuery
        {
            ICollection<Query> musts = clauseSets[Occur.MUST];
            ICollection<Query> filters = clauseSets[Occur.FILTER];
            if (musts.Count == 1 && filters.Count > 0)
            {
                Query must = musts.GetEnumerator().Next();
                float boost = 1F;
                if (must is BoostQuery boostQuery)
                {
                    must = boostQuery.GetQuery();
                    boost = boostQuery.GetBoost();
                }

                if (must.GetType() == typeof(MatchAllDocsQuery))
                {
                    // our single scoring clause matches everything: rewrite to a CSQ on the filter
                    // ignore SHOULD clause for now
                    BooleanQuery.Builder builder = new BooleanQuery.Builder();
                    foreach (BooleanClause clause in clauses)
                    {
                        switch (clause.occur)
                        {
                            case Occur.FILTER:
                            case Occur.MUST_NOT:
                                builder.Add(clause);
                                break;
                            case Occur.MUST:
                            case Occur.SHOULD:
                            default:
                                // ignore
                                break;
                        }
                    }

                    Query rewritten = builder.Build();
                    rewritten = new ConstantScoreQuery(rewritten);
                    if (boost != 1F)
                    {
                        rewritten = new BoostQuery(rewritten, boost);
                    }

                    // now add back the SHOULD clauses
                    builder = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(GetMinimumNumberShouldMatch()).Add(rewritten, Occur.MUST);
                    foreach (Query query in clauseSets[Occur.SHOULD])
                    {
                        builder.Add(query, Occur.SHOULD);
                    }

                    rewritten = builder.Build();
                    return rewritten;
                }
            }
        }

        // Flatten nested disjunctions, this is important for block-max WAND to perform well
        if (minimumNumberShouldMatch <= 1)
        {
            BooleanQuery.Builder builder = new BooleanQuery.Builder();
            builder.SetMinimumNumberShouldMatch(minimumNumberShouldMatch);
            bool actuallyRewritten = false;
            foreach (BooleanClause clause in clauses)
            {
                if (clause.occur == Occur.SHOULD && clause.query is BooleanQuery innerQuery)
                {
                    if (innerQuery.IsPureDisjunction())
                    {
                        actuallyRewritten = true;
                        foreach (BooleanClause innerClause in innerQuery.Clauses())
                        {
                            builder.Add(innerClause);
                        }
                    }
                    else
                    {
                        builder.Add(clause);
                    }
                }
                else
                {
                    builder.Add(clause);
                }
            }

            if (actuallyRewritten)
            {
                return builder.Build();
            }
        }

        // Inline required / prohibited clauses. This helps run filtered conjunctive queries more
        // efficiently by providing all clauses to the block-max AND scorer.
        {
            BooleanQuery.Builder builder = new BooleanQuery.Builder();
            builder.SetMinimumNumberShouldMatch(minimumNumberShouldMatch);
            bool actuallyRewritten = false;
            foreach (BooleanClause outerClause in clauses)
            {
                if (outerClause.IsRequired() && outerClause.query is BooleanQuery innerQuery)
                {
                    // Inlining prohibited clauses is not legal if the query is a pure negation, since pure
                    // negations have no matches. It works because the inner BooleanQuery would have first
                    // rewritten to a MatchNoDocsQuery if it only had prohibited clauses.
                    if (Asserts.Enabled && !(innerQuery.GetClauses(Occur.MUST_NOT).Count != innerQuery.Clauses().Count))
                        throw new InvalidOperationException("innerQuery.GetClauses(Occur.MUST_NOT).Count!=innerQuery.Clauses().Count");
                    if (innerQuery.GetMinimumNumberShouldMatch() == 0 && innerQuery.GetClauses(Occur.SHOULD).IsEmpty())
                    {
                        actuallyRewritten = true;
                        foreach (BooleanClause innerClause in innerQuery)
                        {
                            BooleanClause.Occur innerOccur = innerClause.occur;
                            if (innerOccur == Occur.FILTER || innerOccur == Occur.MUST_NOT || outerClause.occur == Occur.MUST)
                            {
                                builder.Add(innerClause);
                            }
                            else
                            {
                                if (Asserts.Enabled && !(outerClause.occur == Occur.FILTER && innerOccur == Occur.MUST))
                                    throw new InvalidOperationException("outerClause.Occur()==Occur.FILTER&&innerOccur==Occur.MUST");
                                // In this case we need to change the occur of the inner query from MUST to FILTER.
                                builder.Add(innerClause.query, Occur.FILTER);
                            }
                        }
                    }
                    else
                    {
                        builder.Add(outerClause);
                    }
                }
                else
                {
                    builder.Add(outerClause);
                }
            }

            if (actuallyRewritten)
            {
                return builder.Build();
            }
        }

        // SHOULD clause count less than or equal to minimumNumberShouldMatch
        // Important(this can only be processed after nested clauses have been flattened)
        {
            ICollection<Query> shoulds = clauseSets[Occur.SHOULD];
            if (shoulds.Count < minimumNumberShouldMatch)
            {
                return new MatchNoDocsQuery("SHOULD clause count less than minimumNumberShouldMatch");
            }

            if (shoulds.Count > 0 && shoulds.Count == minimumNumberShouldMatch)
            {
                BooleanQuery.Builder builder = new BooleanQuery.Builder();
                foreach (BooleanClause clause in clauses)
                {
                    if (clause.occur == Occur.SHOULD)
                    {
                        builder.Add(clause.query, Occur.MUST);
                    }
                    else
                    {
                        builder.Add(clause);
                    }
                }

                return builder.Build();
            }
        }

        // Inline SHOULD clauses from the only MUST clause
        {
            if (clauseSets[Occur.SHOULD].IsEmpty() && clauseSets[Occur.MUST].Count == 1 && clauseSets[Occur.MUST].GetEnumerator().Next() is BooleanQuery inner && inner.clauses.Count == inner.clauseSets[Occur.SHOULD].Count)
            {
                BooleanQuery.Builder rewritten = new BooleanQuery.Builder();
                foreach (BooleanClause clause in clauses)
                {
                    if (clause.occur != Occur.MUST)
                    {
                        rewritten.Add(clause);
                    }
                }

                foreach (BooleanClause innerClause in inner.Clauses())
                {
                    rewritten.Add(innerClause);
                }

                rewritten.SetMinimumNumberShouldMatch(Math.Max(1, inner.GetMinimumNumberShouldMatch()));
                return rewritten.Build();
            }
        }

        return base.Rewrite(indexSearcher);
    }

    public override void Visit(QueryVisitor visitor)
    {
        QueryVisitor sub = visitor.GetSubVisitor(Occur.MUST, this);
        foreach (BooleanClause.Occur occur in clauseSets.KeySet())
        {
            if (clauseSets[occur].Count > 0)
            {
                if (occur == Occur.MUST)
                {
                    foreach (Query q in clauseSets[occur])
                    {
                        q.Visit(sub);
                    }
                }
                else
                {
                    QueryVisitor v = sub.GetSubVisitor(occur, this);
                    foreach (Query q in clauseSets[occur])
                    {
                        q.Visit(v);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Prints a user-readable version of this query.
    /// </summary>
    public override string ToString(string field)
    {
        StringBuilder buffer = new StringBuilder();
        bool needParens = GetMinimumNumberShouldMatch() > 0;
        if (needParens)
        {
            buffer.Append("(");
        }

        int i = 0;
        foreach (BooleanClause c in this)
        {
            buffer.Append(c.occur.Name());
            Query subQuery = c.query;
            if (subQuery is BooleanQuery)
            {
                // wrap sub-bools in parens
                buffer.Append("(");
                buffer.Append(subQuery.ToString(field));
                buffer.Append(")");
            }
            else
            {
                buffer.Append(subQuery.ToString(field));
            }

            if (i != clauses.Count - 1)
            {
                buffer.Append(" ");
            }

            i += 1;
        }

        if (needParens)
        {
            buffer.Append(")");
        }

        if (GetMinimumNumberShouldMatch() > 0)
        {
            buffer.Append('~');
            buffer.Append(GetMinimumNumberShouldMatch());
        }

        return buffer.ToString();
    }

    /// <summary>
    /// Compares the specified object with this boolean query for equality. Returns true if and only if
    /// the provided object
    ///
    /// <list type="bullet">
    /// <item><description>is also a <see cref="BooleanQuery"/>,</description></item>
    /// <item><description>has the same value of <see cref="GetMinimumNumberShouldMatch()"/></description></item>
    /// <item><description>has the same <c>Occur.SHOULD</c> clauses, regardless of the order</description></item>
    /// <item><description>has the same <c>Occur.MUST</c> clauses, regardless of the order</description></item>
    /// <item><description>has the same set of <c>Occur.FILTER</c> clauses, regardless of the order and regardless
    ///       of duplicates</description></item>
    /// <item><description>has the same set of <c>Occur.MUST_NOT</c> clauses, regardless of the order and
    ///       regardless of duplicates</description></item>
    /// </list>
    /// </summary>
    public override bool Equals(Query o)
    {
        return SameClassAs(o) && EqualsTo((BooleanQuery)o);
    }

    private bool EqualsTo(BooleanQuery other)
    {
        return GetMinimumNumberShouldMatch() == other.GetMinimumNumberShouldMatch() &&
            CollectionUtils.Equals(clauseSets, other.clauseSets,
            (l, r) => l is Multiset<Query> lm && r is Multiset<Query> rm
                ? lm.Equals(rm)
                : l is HashSet<Query> lh && r is HashSet<Query> rh && lh.SetEquals(rh)
        );
    }

    private int ComputeHashCode()
    {
        int clauseSetsHash = 0;
        foreach (var (occur, queries) in clauseSets)
        {
            int queriesHash = 0;
            foreach (Query query in queries)
            {
                queriesHash += query.GetHashCode();
            }

            clauseSetsHash += occur.GetHashCode() ^ queriesHash;
        }

        int hashCode = Objects.Hash(minimumNumberShouldMatch, clauseSetsHash);
        if (hashCode == 0)
        {
            hashCode = 1;
        }

        return hashCode;
    }

    /// <summary>
    /// Deduplicates clauses of the given <c>occur</c> type by merging repeated queries into a single
    /// clause with a combined boost. Unweighted duplicates use <c>Similarity.ComputeQueryTermWeight</c>; explicit boosts are summed linearly.
    /// </summary>
    /// <returns>a rewritten <see cref="BooleanQuery"/> if duplicates were found, or <c>null</c> if no
    ///     deduplication was needed.</returns>
    private Query DeduplicateClauses(IndexSearcher indexSearcher, BooleanClause.Occur occur)
    {
        Dictionary<Query, double> boosts = new Dictionary<Query, double>();
        HashSet<Query> boostedClauses = new HashSet<Query>();
        foreach (Query outerQ in clauseSets[occur])
        {
            Query query = outerQ;
            double boost = 1;
            bool hasBoosted = false;
            while (query is BoostQuery)
            {
                BoostQuery bq = (BoostQuery)query;
                boost *= bq.GetBoost();
                query = bq.GetQuery();
                hasBoosted = true;
            }

            boosts.Merge(query, boost, (l, r) => l + r);
            if (hasBoosted)
            {
                boostedClauses.Add(query);
            }
        }

        if (boosts.Count == clauseSets[occur].Count)
        {
            return null;
        }

        Similarity similarity = indexSearcher.GetSimilarity();
        BooleanQuery.Builder builder = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(minimumNumberShouldMatch);
        foreach (KeyValuePair<Query, double> entry in boosts.EntrySet())
        {
            Query query = entry.GetKey();
            double boostSum = entry.GetValue();
            // Only apply similarity-based query term weighting when all occurrences have the
            // default boost of 1.0 (the common case from query parsers). When explicit boosts
            // are present (e.g. programmatic BoostQuery), preserve the original linear sum.
            float boost = boostedClauses.Contains(query) ? (float)boostSum : similarity.ComputeQueryTermWeight(checked((int)MathUtils.Round(boostSum)));
            if (boost != 1F)
            {
                query = new BoostQuery(query, boost);
            }

            builder.Add(query, occur);
        }

        foreach (BooleanClause clause in clauses)
        {
            if (clause.occur != occur)
            {
                builder.Add(clause);
            }
        }

        return builder.Build();
    }

    // cached hash code is ok since boolean queries are immutable
    private int hashCode;
    public override int GetHashCode()
    {
        // no need for synchronization, in the worst case we would just compute the hash several times.
        if (hashCode == 0)
        {
            hashCode = ComputeHashCode();
            if (Asserts.Enabled && !(hashCode != 0))
                throw new InvalidOperationException("hashCode!=0");
        }

        if (Asserts.Enabled && !(hashCode == ComputeHashCode()))
            throw new InvalidOperationException("hashCode==ComputeHashCode()");
        return hashCode;
    }

    /// <summary>
    /// Returns an iterator on the clauses in this query. It implements the <see cref="IEnumerable{T}"/> interface
    /// to make it possible to do:
    ///
    /// <code>
    /// for (BooleanClause clause : booleanQuery) {}
    /// </code>
    /// </summary>
    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
