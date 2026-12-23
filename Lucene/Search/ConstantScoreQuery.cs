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
        if (rewritten is BoostQuery bq)
        {
            rewritten = bq.GetQuery();
        }
        else if (rewritten is ConstantScoreQuery csq)
        {
            rewritten = csq.GetQuery();
        }
        else if (rewritten is BooleanQuery boolQ)
        {
            rewritten = boolQ.RewriteNoScoring();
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
    protected internal class ConstantBulkScorer : BulkScorer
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
            return new AnonymousFilterLeafCollector(collector, this);
        }

        private sealed class AnonymousFilterScorable : FilterScorable
        {
            private readonly ConstantBulkScorer pclass;

            public AnonymousFilterScorable(Scorable @in, ConstantBulkScorer pclass) : base(@in)
            {
                this.pclass = pclass;
            }

            public override float Score()
            {
                return this.pclass.theScore;
            }
        }

        private sealed class AnonymousFilterLeafCollector : FilterLeafCollector, LeafCollector
        {
            private readonly ConstantBulkScorer pclass;

            public AnonymousFilterLeafCollector(LeafCollector @in, ConstantBulkScorer pclass) : base(@in)
            {
                this.pclass = pclass;
            }

            public override void SetScorer(Scorable scorer)
            {
                // we must wrap again here, but using the scorer passed in as parameter:
                @in.SetScorer(new AnonymousFilterScorable(scorer,pclass));
            }

            public void Collect(DocIdStream stream)
            {
                @in.Collect(stream);
            }

            public void CollectRange(int min, int max)
            {
                @in.CollectRange(min, max);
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
            return new AnonymousConstantScoreWeight(this, boost, innerWeight, scoreMode);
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
                return new ConstantScoreScorer(this.pclass.Score(), scoreMode, innerScorer.GetEnumerator());
            }
            else
            {
                return new ConstantScoreScorer(this.pclass.Score(), scoreMode, twoPhaseIterator);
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

            return new ConstantBulkScorer(innerScorer, innerWeight, this.pclass.Score());
        }

        public override long Cost()
        {
            return innerScorerSupplier.Cost();
        }

        private readonly ScorerSupplier innerScorerSupplier;
        private readonly AnonymousConstantScoreWeight pclass;
        private readonly Weight innerWeight;
        private readonly ScoreMode scoreMode;

        public AnonymousScorerSupplier(ScorerSupplier innerScorerSupplier, AnonymousConstantScoreWeight pclass, Weight innerWeight, ScoreMode scoreMode)
        {
            this.innerScorerSupplier = innerScorerSupplier;
            this.pclass = pclass;
            this.innerWeight = innerWeight;
            this.scoreMode = scoreMode;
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

            return new AnonymousScorerSupplier(innerScorerSupplier, this, innerWeight, scoreMode);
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

        private readonly Lucene.Search.Query query;
        private readonly float boost;
        private readonly Weight innerWeight;
        private readonly ScoreMode scoreMode;

        public AnonymousConstantScoreWeight(Lucene.Search.Query query, float boost, Weight innerWeight, ScoreMode scoreMode) : base(query, boost)
        {
            this.boost = boost;
            this.innerWeight = innerWeight;
            this.scoreMode = scoreMode;
        }
    }

    public override string ToString(string field)
    {
        return "ConstantScore(" + query.ToString(field) + ')';
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && query.Equals(((ConstantScoreQuery)(other)).query);
    }

    public override int GetHashCode()
    {
        return 31 * ClassHash() + query.GetHashCode();
    }
}