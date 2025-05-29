using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Search.BooleanClause;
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
public class BooleanQuery : Query, IEnumerable<BooleanClause>
{
    /// <summary>
    /// A builder for boolean queries.
    /// </summary>
    public class Builder
    {
        private int minimumNumberShouldMatch;
        private readonly IList<BooleanClause> clauses = new List();
        /// <summary>
        /// Sole constructor.
        /// </summary>
        public Builder()
        {
        }

        /// <summary>
        /// Specifies a minimum number of the optional BooleanClauses which must be satisfied.
        /// 
        /// <p>By default no optional clauses are necessary for a match (unless there are no required
        /// clauses). If this method is used, then the specified number of clauses is required.
        /// 
        /// <p>Use of this method is totally independent of specifying that any specific clauses are
        /// required (or prohibited). This number will only be compared against the number of matching
        /// optional clauses.
        /// </summary>
        /// <param name = "min">the number of optional clauses that must match</param>
        public virtual Org.Apache.Lucene.Search.BooleanQuery.Builder SetMinimumNumberShouldMatch(int min)
        {
            this.minimumNumberShouldMatch = min;
            return this;
        }

        /// <summary>
        /// Add a new clause to this {@link Builder}. Note that the order in which clauses are added does
        /// not have any impact on matching documents or query performance.
        /// </summary>
        /// <exception cref = "IndexSearcher.TooManyClauses">if the new number of clauses exceeds the maximum clause
        ///     number</exception>
        public virtual Org.Apache.Lucene.Search.BooleanQuery.Builder Add(BooleanClause clause)
        {
            // We do the final deep check for max clauses count limit during
            // <code>IndexSearcher.rewrite</code> but do this check to short
            // circuit in case a single query holds more than numClauses
            //
            // NOTE: this is not just an early check for optimization -- it's
            // neccessary to prevent run-away 'rewriting' of bad queries from
            // creating BQ objects that might eat up all the Heap.
            if (clauses.Count >= IndexSearcher.maxClauseCount)
            {
                throw new IndexSearcher.TooManyClauses();
            }

            clauses.Add(clause);
            return this;
        }

        /// <summary>
        /// Add a new clause to this {@link Builder}. Note that the order in which clauses are added does
        /// not have any impact on matching documents or query performance.
        /// </summary>
        /// <exception cref = "IndexSearcher.TooManyClauses">if the new number of clauses exceeds the maximum clause
        ///     number</exception>
        public virtual Org.Apache.Lucene.Search.BooleanQuery.Builder Add(Query query, Org.Apache.Lucene.Search.BooleanClause.Occur occur)
        {
            return Add(new BooleanClause(query, occur));
        }

        /// <summary>
        /// Create a new {@link BooleanQuery} based on the parameters that have been set on this builder.
        /// </summary>
        public virtual BooleanQuery Build()
        {
            return new BooleanQuery(minimumNumberShouldMatch, clauses.ToArray(new BooleanClause[0]));
        }
    }

    private readonly int minimumNumberShouldMatch;
    // used for toString() and getClauses()
    private readonly IList<BooleanClause> clauses;
    // used for equals/hashcode
    private readonly Dictionary<Org.Apache.Lucene.Search.BooleanClause.Occur, Collection<Query>> clauseSets;
    private BooleanQuery(int minimumNumberShouldMatch, BooleanClause[] clauses)
    {
        this.minimumNumberShouldMatch = minimumNumberShouldMatch;
        this.clauses = Collections.UnmodifiableList(Arrays.AsList(clauses));
        clauseSets = new EnumMap(typeof(Org.Apache.Lucene.Search.BooleanClause.Occur));
        // duplicates matter for SHOULD and MUST
        clauseSets.Put(Occur.SHOULD, new Multiset());
        clauseSets.Put(Occur.MUST, new Multiset());
        // but not for FILTER and MUST_NOT
        clauseSets.Put(Occur.FILTER, new HashSet());
        clauseSets.Put(Occur.MUST_NOT, new HashSet());
        foreach (BooleanClause clause in clauses)
        {
            clauseSets[clause.Occur()].Add(clause.Query());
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
    /// Return a list of the clauses of this {@link BooleanQuery}.
    /// </summary>
    public virtual IList<BooleanClause> Clauses()
    {
        return clauses;
    }

    /// <summary>
    /// Return the collection of queries for the given {@link Occur}.
    /// </summary>
    internal virtual Collection<Query> GetClauses(Org.Apache.Lucene.Search.BooleanClause.Occur occur)
    {
        return clauseSets[occur];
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
        return clauses.Count == 2 && IsPureDisjunction() && clauses[0].Query() is TermQuery && clauses[1].Query() is TermQuery;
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
            TermQuery termQuery = (TermQuery)(clauses[i].Query());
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
    /// Returns an iterator on the clauses in this query. It implements the {@link Iterable} interface
    /// to make it possible to do:
    /// 
    /// <pre class="prettyprint">for (BooleanClause clause : booleanQuery) {}</pre>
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
            Query query = clause.Query();
            // NOTE: rewritingNoScoring() should not call rewrite(), otherwise this
            // method could run in exponential time with the depth of the query as
            // every new level would rewrite 2x more than its parent level.
            Query rewritten = query;
            if (rewritten is BoostQuery)
            {
                rewritten = ((BoostQuery)(rewritten)).GetQuery();
            }

            if (rewritten is ConstantScoreQuery)
            {
                rewritten = ((ConstantScoreQuery)(rewritten)).GetQuery();
            }

            if (rewritten is BooleanQuery)
            {
                rewritten = ((BooleanQuery)(rewritten)).RewriteNoScoring();
            }

            BooleanClause.Occur occur = clause.Occur();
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

        // optimize 1-clause queries
        if (clauses.Count == 1)
        {
            BooleanClause c = clauses[0];
            Query query = c.Query();
            if (minimumNumberShouldMatch == 1 && c.Occur() == Occur.SHOULD)
            {
                return query;
            }
            else if (minimumNumberShouldMatch == 0)
            {
                switch (c.Occur())
                {
                    case SHOULD:
                    case MUST:
                        return query;
                    case FILTER:
                        // no scoring clauses, so return a score of 0
                        return new BoostQuery(new ConstantScoreQuery(query), 0);
                    case MUST_NOT:
                        // no positive clauses
                        return new MatchNoDocsQuery("pure negative BooleanQuery");
                    default:
                        throw new InvalidOperationException();
                        break;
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
                Query query = clause.Query();
                BooleanClause.Occur occur = clause.Occur();
                Query rewritten;
                if (occur == Occur.FILTER || occur == Occur.MUST_NOT)
                {
                    // Clauses that are not involved in scoring can get some extra simplifications
                    rewritten = new ConstantScoreQuery(query).Rewrite(indexSearcher);
                    if (rewritten is ConstantScoreQuery)
                    {
                        rewritten = ((ConstantScoreQuery)(rewritten)).GetQuery();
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
                            case SHOULD:
                            case MUST_NOT:
                                // the clause can be safely ignored
                                break;
                            case MUST:
                            case FILTER:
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
            foreach (Collection<Query> queries in clauseSets.Values())
            {
                clauseCount += queries.Count;
            }

            if (clauseCount != clauses.Count)
            {
                // since clauseSets implicitly deduplicates FILTER and MUST_NOT
                // clauses, this means there were duplicates
                BooleanQuery.Builder rewritten = new BooleanQuery.Builder();
                rewritten.SetMinimumNumberShouldMatch(minimumNumberShouldMatch);
                foreach (KeyValuePair<Org.Apache.Lucene.Search.BooleanClause.Occur, Collection<Query>> entry in clauseSets.EntrySet())
                {
                    Org.Apache.Lucene.Search.BooleanClause.Occur occur = entry.GetKey();
                    foreach (Query query in entry.GetValue())
                    {
                        rewritten.Add(query, occur);
                    }
                }

                return rewritten.Build();
            }
        }

        // Check whether some clauses are both required and excluded
        Collection<Query> mustNotClauses = clauseSets[Occur.MUST_NOT];
        if (!mustNotClauses.IsEmpty())
        {
            Predicate<Query> p = clauseSets[Occur.MUST].Contains();
            if (mustNotClauses.Stream().AnyMatch(p.Or(clauseSets[Occur.FILTER].Contains())))
            {
                return new MatchNoDocsQuery("FILTER or MUST clause also in MUST_NOT");
            }

            if (mustNotClauses.Contains(new MatchAllDocsQuery()))
            {
                return new MatchNoDocsQuery("MUST_NOT clause is MatchAllDocsQuery");
            }
        }

        // remove FILTER clauses that are also MUST clauses or that match all documents
        if (clauseSets[Occur.FILTER].Count > 0)
        {
            HashSet<Query> filters = new HashSet(clauseSets[Occur.FILTER]);
            bool modified = false;
            if (filters.Count > 1 || clauseSets[Occur.MUST].IsEmpty() == false)
            {
                modified = filters.Remove(new MatchAllDocsQuery());
            }

            modified |= filters.RemoveAll(clauseSets[Occur.MUST]);
            if (modified)
            {
                BooleanQuery.Builder builder = new BooleanQuery.Builder();
                builder.SetMinimumNumberShouldMatch(GetMinimumNumberShouldMatch());
                foreach (BooleanClause clause in clauses)
                {
                    if (clause.Occur() != Occur.FILTER)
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
            Collection<Query> filters = clauseSets[Occur.FILTER];
            Collection<Query> shoulds = clauseSets[Occur.SHOULD];
            HashSet<Query> intersection = new HashSet(filters);
            intersection.RetainAll(shoulds);
            if (intersection.IsEmpty() == false)
            {
                BooleanQuery.Builder builder = new BooleanQuery.Builder();
                int minShouldMatch = GetMinimumNumberShouldMatch();
                foreach (BooleanClause clause in clauses)
                {
                    if (intersection.Contains(clause.Query()))
                    {
                        if (clause.Occur() == Occur.SHOULD)
                        {
                            builder.Add(new BooleanClause(clause.Query(), Occur.MUST));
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

        // Deduplicate SHOULD clauses by summing up their boosts
        if (clauseSets[Occur.SHOULD].Count > 0 && minimumNumberShouldMatch <= 1)
        {
            Dictionary<Query, double> shouldClauses = new Dictionary();
            foreach (Query query in clauseSets[Occur.SHOULD])
            {
                double boost = 1;
                while (query is BoostQuery)
                {
                    BoostQuery bq = (BoostQuery)(query);
                    boost *= bq.GetBoost();
                    query = bq.GetQuery();
                }

                shouldClauses.Put(query, shouldClauses.GetOrDefault(query, 0D) + boost);
            }

            if (shouldClauses.Count != clauseSets[Occur.SHOULD].Count)
            {
                BooleanQuery.Builder builder = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(minimumNumberShouldMatch);
                foreach (KeyValuePair<Query, double> entry in shouldClauses.EntrySet())
                {
                    Query query = entry.GetKey();
                    float boost = entry.GetValue().FloatValue();
                    if (boost != 1F)
                    {
                        query = new BoostQuery(query, boost);
                    }

                    builder.Add(query, Occur.SHOULD);
                }

                foreach (BooleanClause clause in clauses)
                {
                    if (clause.Occur() != Occur.SHOULD)
                    {
                        builder.Add(clause);
                    }
                }

                return builder.Build();
            }
        }

        // Deduplicate MUST clauses by summing up their boosts
        if (clauseSets[Occur.MUST].Count > 0)
        {
            Dictionary<Query, double> mustClauses = new Dictionary();
            foreach (Query query in clauseSets[Occur.MUST])
            {
                double boost = 1;
                while (query is BoostQuery)
                {
                    BoostQuery bq = (BoostQuery)(query);
                    boost *= bq.GetBoost();
                    query = bq.GetQuery();
                }

                mustClauses.Put(query, mustClauses.GetOrDefault(query, 0D) + boost);
            }

            if (mustClauses.Count != clauseSets[Occur.MUST].Count)
            {
                BooleanQuery.Builder builder = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(minimumNumberShouldMatch);
                foreach (KeyValuePair<Query, double> entry in mustClauses.EntrySet())
                {
                    Query query = entry.GetKey();
                    float boost = entry.GetValue().FloatValue();
                    if (boost != 1F)
                    {
                        query = new BoostQuery(query, boost);
                    }

                    builder.Add(query, Occur.MUST);
                }

                foreach (BooleanClause clause in clauses)
                {
                    if (clause.Occur() != Occur.MUST)
                    {
                        builder.Add(clause);
                    }
                }

                return builder.Build();
            }
        }

        // Rewrite queries whose single scoring clause is a MUST clause on a
        // MatchAllDocsQuery to a ConstantScoreQuery
        {
            Collection<Query> musts = clauseSets[Occur.MUST];
            Collection<Query> filters = clauseSets[Occur.FILTER];
            if (musts.Count == 1 && filters.Count > 0)
            {
                Query must = musts.GetEnumerator().Next();
                float boost = 1F;
                if (must is BoostQuery)
                {
                    BoostQuery boostQuery = (BoostQuery)(must);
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
                        switch (clause.Occur())
                        {
                            case FILTER:
                            case MUST_NOT:
                                builder.Add(clause);
                                break;
                            case MUST:
                            case SHOULD:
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
                if (clause.Occur() == Occur.SHOULD && clause.Query() is BooleanQuery)
                {
                    BooleanQuery innerQuery = (BooleanQuery)(clause.Query());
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

        // SHOULD clause count less than or equal to minimumNumberShouldMatch
        // Important(this can only be processed after nested clauses have been flattened)
        {
            Collection<Query> shoulds = clauseSets[Occur.SHOULD];
            if (shoulds.Count > 0)
            {
                if (shoulds.Count < minimumNumberShouldMatch)
                {
                    return new MatchNoDocsQuery("SHOULD clause count less than minimumNumberShouldMatch");
                }

                if (shoulds.Count == minimumNumberShouldMatch)
                {
                    BooleanQuery.Builder builder = new BooleanQuery.Builder();
                    foreach (BooleanClause clause in clauses)
                    {
                        if (clause.Occur() == Occur.SHOULD)
                        {
                            builder.Add(clause.Query(), Occur.MUST);
                        }
                        else
                        {
                            builder.Add(clause);
                        }
                    }

                    return builder.Build();
                }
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
            buffer.Append(c.Occur().ToString());
            Query subQuery = c.Query();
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
    /// <ul>
    ///   <li>is also a {@link BooleanQuery},
    ///   <li>has the same value of {@link #getMinimumNumberShouldMatch()}
    ///   <li>has the same {@link Occur#SHOULD} clauses, regardless of the order
    ///   <li>has the same {@link Occur#MUST} clauses, regardless of the order
    ///   <li>has the same set of {@link Occur#FILTER} clauses, regardless of the order and regardless
    ///       of duplicates
    ///   <li>has the same set of {@link Occur#MUST_NOT} clauses, regardless of the order and
    ///       regardless of duplicates
    /// </ul>
    /// </summary>
    public override bool Equals(object o)
    {
        return SameClassAs(o) && EqualsTo(GetType().Cast(o));
    }

    private bool EqualsTo(BooleanQuery other)
    {
        return GetMinimumNumberShouldMatch() == other.GetMinimumNumberShouldMatch() && clauseSets.Equals(other.clauseSets);
    }

    private int ComputeHashCode()
    {
        int hashCode = Objects.Hash(minimumNumberShouldMatch, clauseSets);
        if (hashCode == 0)
        {
            hashCode = 1;
        }

        return hashCode;
    }

    // cached hash code is ok since boolean queries are immutable
    private int hashCode;
    public override int GetHashCode()
    {
        // no need for synchronization, in the worst case we would just compute the hash several times.
        if (hashCode == 0)
        {
            hashCode = ComputeHashCode();
            if (!(hashCode != 0))
                Debug.Fail("hashCode!=0");
        }

        if (!(hashCode == ComputeHashCode()))
            Debug.Fail("hashCode==ComputeHashCode()");
        return hashCode;
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}