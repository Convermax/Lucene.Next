using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Search.BooleanClause;
using Org.Apache.Lucene.Search.Similarities;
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
internal sealed class BooleanWeight : Weight
{
    /// <summary>
    /// The Similarity implementation.
    /// </summary>
    internal readonly Similarity similarity;
    internal readonly BooleanQuery query;
    protected class WeightedBooleanClause
    {
        internal readonly BooleanClause clause;
        internal readonly Weight weight;
        internal WeightedBooleanClause(BooleanClause clause, Weight weight)
        {
            this.clause = clause;
            this.weight = weight;
        }
    }

    internal readonly List<WeightedBooleanClause> weightedClauses;
    internal readonly ScoreMode scoreMode;
    internal BooleanWeight(BooleanQuery query, IndexSearcher searcher, ScoreMode scoreMode, float boost) : base(query)
    {
        this.query = query;
        this.scoreMode = scoreMode;
        this.similarity = searcher.GetSimilarity();
        weightedClauses = new List();
        foreach (BooleanClause c in query)
        {
            Weight w = searcher.CreateWeight(c.Query(), c.IsScoring() ? scoreMode : ScoreMode.COMPLETE_NO_SCORES, boost);
            weightedClauses.Add(new WeightedBooleanClause(c, w));
        }
    }

    public override Explanation Explain(LeafReaderContext context, int doc)
    {
        int minShouldMatch = query.GetMinimumNumberShouldMatch();
        IList<Explanation> subs = new List();
        bool fail = false;
        int matchCount = 0;
        int shouldMatchCount = 0;
        foreach (WeightedBooleanClause wc in weightedClauses)
        {
            Weight w = wc.weight;
            BooleanClause c = wc.clause;
            Explanation e = w.Explain(context, doc);
            if (e.IsMatch())
            {
                if (c.IsScoring())
                {
                    subs.Add(e);
                }
                else if (c.IsRequired())
                {
                    subs.Add(Explanation.Match(0F, "match on required clause, product of:", Explanation.Match(0F, Occur.FILTER + " clause"), e));
                }
                else if (c.IsProhibited())
                {
                    subs.Add(Explanation.NoMatch("match on prohibited clause (" + c.Query().ToString() + ")", e));
                    fail = true;
                }

                if (!c.IsProhibited())
                {
                    matchCount++;
                }

                if (c.Occur() == Occur.SHOULD)
                {
                    shouldMatchCount++;
                }
            }
            else if (c.IsRequired())
            {
                subs.Add(Explanation.NoMatch("no match on required clause (" + c.Query().ToString() + ")", e));
                fail = true;
            }
        }

        if (fail)
        {
            return Explanation.NoMatch("Failure to meet condition(s) of required/prohibited clause(s)", subs);
        }
        else if (matchCount == 0)
        {
            return Explanation.NoMatch("No matching clauses", subs);
        }
        else if (shouldMatchCount < minShouldMatch)
        {
            return Explanation.NoMatch("Failure to match minimum number of optional clauses: " + minShouldMatch, subs);
        }
        else
        {
            // Replicating the same floating-point errors as the scorer does is quite
            // complex (essentially because of how ReqOptSumScorer casts intermediate
            // contributions to the score to floats), so in order to make sure that
            // explanations have the same value as the score, we pull a scorer and
            // use it to compute the score.
            Scorer scorer = Scorer(context);
            int advanced = scorer.GetEnumerator().Advance(doc);
            if (!(advanced == doc))
                Debug.Fail("advanced==doc");
            return Explanation.Match(scorer.Score(), "sum of:", subs);
        }
    }

    public override Matches Matches(LeafReaderContext context, int doc)
    {
        int minShouldMatch = query.GetMinimumNumberShouldMatch();
        IList<Matches> matches = new List();
        int shouldMatchCount = 0;
        foreach (WeightedBooleanClause wc in weightedClauses)
        {
            Weight w = wc.weight;
            BooleanClause bc = wc.clause;
            Matches m = w.Matches(context, doc);
            if (bc.IsProhibited())
            {
                if (m != null)
                {
                    return null;
                }
            }

            if (bc.IsRequired())
            {
                if (m == null)
                {
                    return null;
                }

                matches.Add(m);
            }

            if (bc.Occur() == Occur.SHOULD)
            {
                if (m != null)
                {
                    matches.Add(m);
                    shouldMatchCount++;
                }
            }
        }

        if (shouldMatchCount < minShouldMatch)
        {
            return null;
        }

        return MatchesUtils.FromSubMatches(matches);
    }

    // Return a BulkScorer for the optional clauses only,
    // or null if it is not applicable
    // pkg-private for forcing use of BooleanScorer in tests
    internal BulkScorer OptionalBulkScorer(LeafReaderContext context)
    {
        if (scoreMode == ScoreMode.TOP_SCORES)
        {
            if (!query.IsPureDisjunction())
            {
                return null;
            }

            IList<ScorerSupplier> optional = new List();
            foreach (WeightedBooleanClause wc in weightedClauses)
            {
                Weight w = wc.weight;
                BooleanClause c = wc.clause;
                if (c.Occur() != Occur.SHOULD)
                {
                    continue;
                }

                ScorerSupplier scorer = w.ScorerSupplier(context);
                if (scorer != null)
                {
                    optional.Add(scorer);
                }
            }

            if (optional.Count <= 1)
            {
                return null;
            }

            IList<Scorer> optionalScorers = new List();
            foreach (ScorerSupplier ss in optional)
            {
                optionalScorers.Add(ss[long.MaxValue]);
            }

            return new MaxScoreBulkScorer(context.Reader().MaxDoc(), optionalScorers);
        }

        IList<BulkScorer> optional = new List<BulkScorer>();
        foreach (WeightedBooleanClause wc in weightedClauses)
        {
            Weight w = wc.weight;
            BooleanClause c = wc.clause;
            if (c.Occur() != Occur.SHOULD)
            {
                continue;
            }

            BulkScorer subScorer = w.BulkScorer(context);
            if (subScorer != null)
            {
                optional.Add(subScorer);
            }
        }

        if (optional.Count == 0)
        {
            return null;
        }

        if (query.GetMinimumNumberShouldMatch() > optional.Count)
        {
            return null;
        }

        if (optional.Count == 1)
        {
            return optional[0];
        }

        return new BooleanScorer(optional, Math.Max(1, query.GetMinimumNumberShouldMatch()), scoreMode.NeedsScores());
    }

    public override int Count(LeafReaderContext context)
    {
        int numDocs = context.Reader().NumDocs();
        int positiveCount;
        if (query.IsPureDisjunction())
        {
            return OptCount(context, Occur.SHOULD);
        }

        if ((query.GetClauses(Occur.FILTER).IsEmpty() == false || query.GetClauses(Occur.MUST).IsEmpty() == false) && query.GetMinimumNumberShouldMatch() == 0)
        {
            positiveCount = ReqCount(context);
        }
        else
        {
            // The query has a non-zero min-should match. We could handles some cases, e.g.
            // minShouldMatch=N and we can find N SHOULD clauses that match all docs, but are there
            // real-world queries that would benefit from Lucene handling this case?
            positiveCount = -1;
        }

        if (positiveCount == 0)
        {
            return 0;
        }

        int prohibitedCount = OptCount(context, Occur.MUST_NOT);
        if (prohibitedCount == -1)
        {
            return -1;
        }
        else if (prohibitedCount == 0)
        {
            return positiveCount;
        }
        else if (prohibitedCount == numDocs)
        {
            return 0;
        }
        else if (positiveCount == numDocs)
        {
            return numDocs - prohibitedCount;
        }
        else
        {
            return -1;
        }
    }

    /// <summary>
    /// Return the number of matches of required clauses, or -1 if unknown, or numDocs if there are no
    /// required clauses.
    /// </summary>
    private int ReqCount(LeafReaderContext context)
    {
        int numDocs = context.Reader().NumDocs();
        int reqCount = numDocs;
        foreach (WeightedBooleanClause weightedClause in weightedClauses)
        {
            if (weightedClause.clause.IsRequired() == false)
            {
                continue;
            }

            int count = weightedClause.weight.Count(context);
            if (count == -1 || count == 0)
            {
                // If the count of one clause is unknown, then the count of the conjunction is unknown too.
                // If one clause doesn't match any docs then the conjunction doesn't match any docs either.
                return count;
            }
            else if (count == numDocs)
            {
            }
            else if (reqCount == numDocs)
            {
                // all clauses seen so far match all docs, so the count of the new clause is also the count
                // of the conjunction
                reqCount = count;
            }
            else
            {
                // We have two clauses whose count is in [1, numDocs), we can't figure out the number of
                // docs that match the conjunction without running the query.
                return -1;
            }
        }

        return reqCount;
    }

    /// <summary>
    /// Return the number of matches of optional clauses, or -1 if unknown, or 0 if there are no
    /// optional clauses.
    /// </summary>
    private int OptCount(LeafReaderContext context, Org.Apache.Lucene.Search.BooleanClause.Occur occur)
    {
        int numDocs = context.Reader().NumDocs();
        int optCount = 0;
        bool unknownCount = false;
        foreach (WeightedBooleanClause weightedClause in weightedClauses)
        {
            if (weightedClause.clause.Occur() != occur)
            {
                continue;
            }

            int count = weightedClause.weight.Count(context);
            if (count == -1)
            {
                // If one clause has a number of matches that is unknown, let's be more aggressive to check
                // whether remain clauses could match all docs.
                unknownCount = true;
                continue;
            }
            else if (count == numDocs)
            {
                // If either clause matches all docs, then the disjunction matches all docs.
                return count;
            }
            else if (count == 0)
            {
            }
            else if (optCount == 0)
            {
                // This is the first clause we see that has a non-zero count, it becomes the count of the
                // disjunction.
                optCount = count;
            }
            else
            {
                // We have two clauses whose count is in [1, numDocs), we can't figure out the number of
                // docs that match the disjunction without running the query.
                unknownCount = true;
            }
        }

        // If at least one of clauses has a number of matches that is unknown and no clause matches all
        // docs, then the number of matches of
        // the disjunction is unknown
        return unknownCount ? -1 : optCount;
    }

    public override bool IsCacheable(LeafReaderContext ctx)
    {
        if (query.Clauses().Count > AbstractMultiTermQueryConstantScoreWrapper.BOOLEAN_REWRITE_TERM_COUNT_THRESHOLD)
        {
            // Disallow caching large boolean queries to not encourage users
            // to build large boolean queries as a workaround to the fact that
            // we disallow caching large TermInSetQueries.
            return false;
        }

        foreach (WeightedBooleanClause wc in weightedClauses)
        {
            Weight w = wc.weight;
            if (w.IsCacheable(ctx) == false)
                return false;
        }

        return true;
    }

    public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
    {
        int minShouldMatch = query.GetMinimumNumberShouldMatch();
        Dictionary<Org.Apache.Lucene.Search.BooleanClause.Occur, Collection<ScorerSupplier>> scorers = new EnumMap(typeof(Org.Apache.Lucene.Search.BooleanClause.Occur));
        foreach (Org.Apache.Lucene.Search.BooleanClause.Occur occur in Occur.Values())
        {
            scorers.Put(occur, new List());
        }

        foreach (WeightedBooleanClause wc in weightedClauses)
        {
            Weight w = wc.weight;
            BooleanClause c = wc.clause;
            ScorerSupplier subScorer = w.ScorerSupplier(context);
            if (subScorer == null)
            {
                if (c.IsRequired())
                {
                    return null;
                }
            }
            else
            {
                scorers[c.Occur()].Add(subScorer);
            }
        }

        if (scorers[Occur.SHOULD].Count == minShouldMatch)
        {
            // any optional clauses are in fact required
            scorers[Occur.MUST].AddAll(scorers[Occur.SHOULD]);
            scorers[Occur.SHOULD].Clear();
            minShouldMatch = 0;
        }

        if (scorers[Occur.FILTER].IsEmpty() && scorers[Occur.MUST].IsEmpty() && scorers[Occur.SHOULD].IsEmpty())
        {
            // no required and optional clauses.
            return null;
        }
        else if (scorers[Occur.SHOULD].Count < minShouldMatch)
        {
            // either >1 req scorer, or there are 0 req scorers and at least 1
            // optional scorer. Therefore if there are not enough optional scorers
            // no documents will be matched by the query
            return null;
        }

        if (scoreMode.NeedsScores() == false && minShouldMatch == 0 && scorers[Occur.MUST].Count + scorers[Occur.FILTER].Count > 0)
        {
            // Purely optional clauses are useless without scoring.
            scorers[Occur.SHOULD].Clear();
        }

        return new BooleanScorerSupplier(this, scorers, scoreMode, minShouldMatch, context.Reader().MaxDoc());
    }
}