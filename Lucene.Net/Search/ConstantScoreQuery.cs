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
public sealed class ConstantScoreQuery : Query
{
    private readonly Query query;
    /// <summary>
    /// Strips off scores from the passed in Query. The hits will get a constant score of 1.
    /// </summary>
    public ConstantScoreQuery(Query query)
    {
        this.query = Objects.RequireNonNull(query, "Query must not be null");
    }

    /// <summary>
    /// Returns the encapsulated query.
    /// </summary>
    public Query GetQuery()
    {
        return query;
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        Query rewritten = query.Rewrite(indexSearcher);
        // Do some extra simplifications that are legal since scores are not needed on the wrapped
        // query.
        if (rewritten is BoostQuery)
        {
            rewritten = ((BoostQuery)(rewritten)).GetQuery();
        }
        else if (rewritten is ConstantScoreQuery)
        {
            rewritten = ((ConstantScoreQuery)(rewritten)).GetQuery();
        }
        else if (rewritten is BooleanQuery)
        {
            rewritten = ((BooleanQuery)(rewritten)).RewriteNoScoring();
        }

        if (rewritten.GetType() == typeof(MatchNoDocsQuery))
        {
            // bubble up MatchNoDocsQuery
            return rewritten;
        }

        if (rewritten != query)
        {
            return new ConstantScoreQuery(rewritten);
        }

        if (rewritten.GetType() == typeof(ConstantScoreQuery))
        {
            return rewritten;
        }

        if (rewritten.GetType() == typeof(BoostQuery))
        {
            return new ConstantScoreQuery(((BoostQuery)(rewritten)).GetQuery());
        }

        return base.Rewrite(indexSearcher);
    }

    public override void Visit(QueryVisitor visitor)
    {
        query.Visit(visitor.GetSubVisitor(BooleanClause.Occur.FILTER, this));
    }

    /// <summary>
    /// We return this as our {@link BulkScorer} so that if the CSQ wraps a query with its own
    /// optimized top-level scorer (e.g. BooleanScorer) we can use that top-level scorer.
    /// </summary>
    protected class ConstantBulkScorer : BulkScorer
    {
        internal readonly BulkScorer bulkScorer;
        internal readonly Weight weight;
        internal readonly float theScore;
        public ConstantBulkScorer(BulkScorer bulkScorer, Weight weight, float theScore)
        {
            this.bulkScorer = bulkScorer;
            this.weight = weight;
            this.theScore = theScore;
        }

        public override int Score(LeafCollector collector, Bits acceptDocs, int min, int max)
        {
            return bulkScorer.Score(WrapCollector(collector), acceptDocs, min, max);
        }

        private LeafCollector WrapCollector(LeafCollector collector)
        {
            return new AnonymousFilterLeafCollector(collector);
        }

        private sealed class AnonymousFilterScorable : FilterScorable
        {
            public override float Score()
            {
                return this.pclass.theScore;
            }
        }

        private sealed class AnonymousFilterLeafCollector : FilterLeafCollector
        {
            public override void SetScorer(Scorable scorer)
            {
                // we must wrap again here, but using the scorer passed in as parameter:
                @in.SetScorer(new AnonymousFilterScorable(scorer));
            }
        }

        public override long Cost()
        {
            return bulkScorer.Cost();
        }
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        // If the score mode is exhaustive then pass COMPLETE_NO_SCORES, otherwise pass TOP_DOCS to make
        // sure to not disable any of the dynamic pruning optimizations for queries sorted by field or
        // top scores.
        ScoreMode innerScoreMode;
        if (scoreMode.IsExhaustive())
        {
            innerScoreMode = ScoreMode.COMPLETE_NO_SCORES;
        }
        else
        {
            innerScoreMode = ScoreMode.TOP_DOCS;
        }

        Weight innerWeight = searcher.CreateWeight(query, innerScoreMode, 1F);
        if (scoreMode.NeedsScores())
        {
            return new AnonymousConstantScoreWeight(this, boost, innerWeight);
        }
        else
        {
            return innerWeight;
        }
    }

    private sealed class AnonymousScorerSupplier : ScorerSupplier
    {
        public override Scorer Get(long leadCost)
        {
            Scorer innerScorer = innerScorerSupplier[leadCost];
            TwoPhaseIterator twoPhaseIterator = innerScorer.TwoPhaseIterator();
            if (twoPhaseIterator == null)
            {
                return new ConstantScoreScorer(Score(), scoreMode, innerScorer.GetEnumerator());
            }
            else
            {
                return new ConstantScoreScorer(Score(), scoreMode, twoPhaseIterator);
            }
        }

        public override BulkScorer BulkScorer()
        {
            if (scoreMode.IsExhaustive() == false)
            {
                return base.BulkScorer();
            }

            BulkScorer innerScorer = innerScorerSupplier.BulkScorer();
            if (innerScorer == null)
            {
                return null;
            }

            return new ConstantBulkScorer(innerScorer, innerWeight, Score());
        }

        public override long Cost()
        {
            return innerScorerSupplier.Cost();
        }

        private readonly ScorerSupplier innerScorerSupplier;
        public AnonymousScorerSupplier(ScorerSupplier innerScorerSupplier)
        {
            this.innerScorerSupplier = innerScorerSupplier;
        }
    }

    private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
    {
        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            ScorerSupplier innerScorerSupplier = innerWeight.ScorerSupplier(context);
            if (innerScorerSupplier == null)
            {
                return null;
            }

            return new AnonymousScorerSupplier(innerScorerSupplier);
        }

        public override Matches Matches(LeafReaderContext context, int doc)
        {
            return innerWeight.Matches(context, doc);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return innerWeight.IsCacheable(ctx);
        }

        public override int Count(LeafReaderContext context)
        {
            return innerWeight.Count(context);
        }

        private readonly Org.Apache.Lucene.Search.Query query;
        private readonly float boost;
        private readonly Weight innerWeight;
        public AnonymousConstantScoreWeight(Org.Apache.Lucene.Search.Query query, float boost, Weight innerWeight) : base(query, boost)
        {
            this.boost = boost;
            this.innerWeight = innerWeight;
        }
    }

    public override string ToString(string field)
    {
        return new StringBuilder("ConstantScore(").Append(query.ToString(field)).Append(')').ToString();
    }

    public override bool Equals(object other)
    {
        return SameClassAs(other) && query.Equals(((ConstantScoreQuery)(other)).query);
    }

    public override int GetHashCode()
    {
        return 31 * ClassHash() + query.GetHashCode();
    }
}