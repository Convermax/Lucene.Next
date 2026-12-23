using Lucene.Index;
using Lucene.Search;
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

namespace Lucene.Queries.Function;
public sealed class FunctionScoreQuery : Query
{
    private readonly Query @in;
    private readonly DoubleValuesSource source;
    /// <summary>
    /// Create a new FunctionScoreQuery
    /// </summary>
    /// <param name = "in">the query to wrap</param>
    /// <param name = "source">a source of scores</param>
    public FunctionScoreQuery(Query @in, DoubleValuesSource source)
    {
        this.@in = @in;
        this.source = source;
    }

    /// <summary>
    /// </summary>
    /// <returns>the wrapped Query</returns>
    public Query GetWrappedQuery()
    {
        return @in;
    }

    /// <summary>
    /// </summary>
    /// <returns>the underlying value source</returns>
    public DoubleValuesSource GetSource()
    {
        return source;
    }

    /// <summary>
    /// Returns a FunctionScoreQuery where the scores of a wrapped query are multiplied by the value of
    /// a DoubleValuesSource.
    /// 
    /// <p>If the source has no value for a particular document, the score for that document is
    /// preserved as-is.
    /// </summary>
    /// <param name = "in">the query to boost</param>
    /// <param name = "boost">a {@link DoubleValuesSource} containing the boost values</param>
    public static FunctionScoreQuery BoostByValue(Query @in, DoubleValuesSource boost)
    {
        return new FunctionScoreQuery(@in, new MultiplicativeBoostValuesSource(boost));
    }

    /// <summary>
    /// Returns a FunctionScoreQuery where the scores of a wrapped query are multiplied by a boost
    /// factor if the document being scored also matches a separate boosting query.
    /// 
    /// <p>Documents that do not match the boosting query have their scores preserved.
    /// 
    /// <p>This may be used to 'demote' documents that match the boosting query, by passing in a
    /// boostValue between 0 and 1.
    /// </summary>
    /// <param name = "in">the query to boost</param>
    /// <param name = "boostMatch">the boosting query</param>
    /// <param name = "boostValue">the amount to boost documents which match the boosting query</param>
    public static FunctionScoreQuery BoostByQuery(Query @in, Query boostMatch, float boostValue)
    {
        return new FunctionScoreQuery(@in, new MultiplicativeBoostValuesSource(new QueryBoostValuesSource(DoubleValuesSource.FromQuery(boostMatch), boostValue)));
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        ScoreMode sm;
        if (scoreMode.NeedsScores() && source.NeedsScores())
        {
            sm = ScoreMode.COMPLETE;
        }
        else
        {
            sm = ScoreMode.COMPLETE_NO_SCORES;
        }

        Weight inner = @in.CreateWeight(searcher, sm, 1F);
        if (scoreMode.NeedsScores() == false)
        {
            return inner;
        }

        return new FunctionScoreWeight(this, inner, source.Rewrite(searcher), boost);
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        Query rewritten = @in.Rewrite(indexSearcher);
        if (rewritten == @in)
        {
            return this;
        }

        return new FunctionScoreQuery(rewritten, source);
    }

    public override void Visit(QueryVisitor visitor)
    {
        @in.Visit(visitor.GetSubVisitor(BooleanClause.Occur.MUST, this));
    }

    public override string ToString(string field)
    {
        return "FunctionScoreQuery(" + @in.ToString(field) + ", scored by " + source.ToString() + ")";
    }

    public override bool Equals(Query o)
    {
        if (this == o)
            return true;
        if (o == null || !SameClassAs(o))
            return false;
        FunctionScoreQuery that = (FunctionScoreQuery)(o);
        return Objects.Equals(@in, that.@in) && Objects.Equals(source, that.source);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(@in?.GetHashCode() ?? 0, source?.GetHashCode() ?? 0);
    }

    private class FunctionScoreWeight : Weight
    {
        internal readonly Weight inner;
        internal readonly DoubleValuesSource valueSource;
        internal readonly float boost;
        internal FunctionScoreWeight(Query query, Weight inner, DoubleValuesSource valueSource, float boost) : base(query)
        {
            this.inner = inner;
            this.valueSource = valueSource;
            this.boost = boost;
        }

        public override Matches Matches(LeafReaderContext context, int doc)
        {
            return inner.Matches(context, doc);
        }

        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            Explanation scoreExplanation = inner.Explain(context, doc);
            if (scoreExplanation.IsMatch() == false)
            {
                return scoreExplanation;
            }

            Scorer scorer = inner.Scorer(context);
            DoubleValues values = valueSource.GetValues(context, DoubleValuesSource.FromScorer(scorer));
            int advanced = scorer.GetEnumerator().Advance(doc);
            if (Asserts.Enabled && !(advanced == doc))
                throw new InvalidOperationException("advanced==doc");
            double value;
            Explanation expl;
            if (values.AdvanceExact(doc))
            {
                value = values.DoubleValue();
                expl = valueSource.Explain(context, doc, scoreExplanation);
                if (value < 0)
                {
                    value = 0;
                    expl = Explanation.Match(0, "truncated score, max of:", Explanation.Match(0F, "minimum score"), expl);
                }
                else if (double.IsNaN(value))
                {
                    value = 0;
                    expl = Explanation.Match(0, "score, computed as (score == NaN ? 0 : score) since NaN is an illegal score from:", expl);
                }
            }
            else
            {
                value = 0;
                expl = valueSource.Explain(context, doc, scoreExplanation);
            }

            if (expl.IsMatch() == false)
            {
                expl = Explanation.Match(0F, "weight(" + GetQuery().ToString() + ") using default score of 0 because the function produced no value:", expl);
            }
            else if (boost != 1F)
            {
                expl = Explanation.Match((float)((value * boost)), "weight(" + GetQuery().ToString() + "), product of:", Explanation.Match(boost, "boost"), expl);
            }
            else
            {
                expl = Explanation.Match(expl.GetValue(), "weight(" + GetQuery().ToString() + "), result of:", expl);
            }

            return expl;
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            Scorer @in = inner.Scorer(context);
            if (@in == null)
            {
                return null;
            }

            DoubleValues scores = valueSource.GetValues(context, DoubleValuesSource.FromScorer(@in));
            var scorer = new AnonymousFilterScorer(@in, this, scores);
            return new DefaultScorerSupplier(scorer);
        }

        private sealed class AnonymousFilterScorer : FilterScorer
        {
            public override float Score()
            {
                if (scores.AdvanceExact(DocID()))
                {
                    double factor = scores.DoubleValue();
                    if (factor >= 0)
                    {
                        return (float)((factor * this.pclass.boost));
                    }
                }

                // default: missing value, negative value or NaN
                return 0;
            }

            public override int AdvanceShallow(int target)
            {
                int innerShallow = @in.AdvanceShallow(target);
                int scoreShallow = scores.AdvanceShallow(target);
                return Math.Min(innerShallow, scoreShallow);
            }

            public override float GetMaxScore(int upTo)
            {
                float innerMaxScore = @in.GetMaxScore(upTo);
                float valueMaxScore = scores.GetMaxScore(upTo);
                if (Float.IsInfinite(valueMaxScore))
                {
                    return float.PositiveInfinity;
                }

                return innerMaxScore * valueMaxScore * pclass.boost;
            }

            private readonly Lucene.Search.Scorer @in;
            private readonly FunctionScoreWeight pclass;
            private readonly DoubleValues scores;
            public AnonymousFilterScorer(Lucene.Search.Scorer @in, FunctionScoreWeight pclass, DoubleValues scores) : base(@in)
            {
                this.@in = @in;
                this.pclass = pclass;
                this.scores = scores;
            }
        }

        public override int Count(LeafReaderContext context)
        {
            return inner.Count(context);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return inner.IsCacheable(ctx) && valueSource.IsCacheable(ctx);
        }
    }

    internal class MultiplicativeBoostValuesSource : DoubleValuesSource
    {
        internal readonly DoubleValuesSource boost;
        internal MultiplicativeBoostValuesSource(DoubleValuesSource boost)
        {
            this.boost = boost;
        }

        public override DoubleValues GetValues(LeafReaderContext ctx, DoubleValues scores)
        {
            DoubleValues @in = DoubleValues.WithDefault(boost.GetValues(ctx, scores), 1);
            return new AnonymousDoubleValues(this, scores, @in);
        }

        private sealed class AnonymousDoubleValues : DoubleValues
        {
            public override double DoubleValue()
            {
                return scores.DoubleValue() * this.@in.DoubleValue();
            }

            public override bool AdvanceExact(int doc)
            {
                return this.@in.AdvanceExact(doc);
            }

            private readonly DoubleValues scores;
            private readonly DoubleValues @in;

            public AnonymousDoubleValues(MultiplicativeBoostValuesSource pclass, DoubleValues scores, DoubleValues @in)
            {
                this.scores = scores;
                this.@in = @in;
            }
        }

        public override bool NeedsScores()
        {
            return true;
        }

        public override DoubleValuesSource Rewrite(IndexSearcher reader)
        {
            return new MultiplicativeBoostValuesSource(boost.Rewrite(reader));
        }

        public override bool Equals(object o)
        {
            if (this == o)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            MultiplicativeBoostValuesSource that = (MultiplicativeBoostValuesSource)(o);
            return Objects.Equals(boost, that.boost);
        }

        public override Explanation Explain(LeafReaderContext ctx, int docId, Explanation scoreExplanation)
        {
            if (scoreExplanation.IsMatch() == false)
            {
                return scoreExplanation;
            }

            Explanation boostExpl = boost.Explain(ctx, docId, scoreExplanation);
            if (boostExpl.IsMatch() == false)
            {
                return scoreExplanation;
            }

            return Explanation.Match(scoreExplanation.GetValue().DoubleValue() * boostExpl.GetValue().DoubleValue(), "product of:", scoreExplanation, boostExpl);
        }

        public override int GetHashCode()
        {
            return boost.GetHashCode();
        }

        public override string ToString()
        {
            return "boost(" + boost.ToString() + ")";
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return boost.IsCacheable(ctx);
        }

    }

    private class QueryBoostValuesSource : DoubleValuesSource
    {
        private readonly DoubleValuesSource query;
        private readonly float boost;
        internal QueryBoostValuesSource(DoubleValuesSource query, float boost)
        {
            this.query = query;
            this.boost = boost;
        }

        public override DoubleValues GetValues(LeafReaderContext ctx, DoubleValues scores)
        {
            DoubleValues @in = query.GetValues(ctx, null);
            return DoubleValues.WithDefault(new AnonymousDoubleValues1(this, @in), 1);
        }

        private sealed class AnonymousDoubleValues1 : DoubleValues
        {
            private readonly QueryBoostValuesSource pclass;
            private readonly DoubleValues @in;

            public AnonymousDoubleValues1(QueryBoostValuesSource pclass, DoubleValues @in)
            {
                this.pclass = pclass;
                this.@in = @in;
            }

            public override double DoubleValue()
            {
                return this.pclass.boost;
            }

            public override bool AdvanceExact(int doc)
            {
                return @in.AdvanceExact(doc);
            }
        }

        public override bool NeedsScores()
        {
            return false;
        }

        public override DoubleValuesSource Rewrite(IndexSearcher reader)
        {
            return new QueryBoostValuesSource(query.Rewrite(reader), boost);
        }

        public override bool Equals(object o)
        {
            if (this == o)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            QueryBoostValuesSource that = (QueryBoostValuesSource)(o);
            return FloatUtils.Compare(that.boost, boost) == 0 && Objects.Equals(query, that.query);
        }

        public override int GetHashCode()
        {
            return Objects.Hash(query?.GetHashCode() ?? 0, boost);
        }

        public override string ToString()
        {
            return "queryboost(" + query + ")^" + JavaText.Format(boost);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return query.IsCacheable(ctx);
        }

        public override Explanation Explain(LeafReaderContext ctx, int docId, Explanation scoreExplanation)
        {
            Explanation inner = query.Explain(ctx, docId, scoreExplanation);
            if (inner.IsMatch() == false)
            {
                return inner;
            }

            return Explanation.Match(boost, "Matched boosting query " + query.ToString());
        }

        private readonly FunctionScoreQuery pclass;
    }
}