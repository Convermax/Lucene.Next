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

namespace Lucene.Queries.Intervals;
public sealed class IntervalQuery : Query
{
    private readonly string field;
    private readonly IntervalsSource intervalsSource;
    private readonly IntervalScoreFunction scoreFunction;
    /// <summary>
    /// Create a new IntervalQuery
    /// </summary>
    /// <param name = "field">the field to query</param>
    /// <param name = "intervalsSource">an {@link IntervalsSource} to retrieve intervals from</param>
    public IntervalQuery(string field, IntervalsSource intervalsSource) : this(field, intervalsSource, IntervalScoreFunction.SaturationFunction(1))
    {
    }

    /// <summary>
    /// Create a new IntervalQuery with a scoring pivot
    /// </summary>
    /// <param name = "field">the field to query</param>
    /// <param name = "intervalsSource">an {@link IntervalsSource} to retrieve intervals from</param>
    /// <param name = "pivot">the sloppy frequency value at which the score will be 0.5, must be within (0,
    ///     +Infinity)</param>
    public IntervalQuery(string field, IntervalsSource intervalsSource, float pivot) : this(field, intervalsSource, IntervalScoreFunction.SaturationFunction(pivot))
    {
    }

    /// <summary>
    /// Create a new IntervalQuery with a scoring pivot and exponent
    /// </summary>
    /// <param name = "field">the field to query</param>
    /// <param name = "intervalsSource">an {@link IntervalsSource} to retrieve intervals from</param>
    /// <param name = "pivot">the sloppy frequency value at which the score will be 0.5, must be within (0,
    ///     +Infinity)</param>
    /// <param name = "exp">exponent, higher values make the function grow slower before 'pivot' and faster
    ///     after 'pivot', must be in (0, +Infinity)</param>
    public IntervalQuery(string field, IntervalsSource intervalsSource, float pivot, float exp) : this(field, intervalsSource, IntervalScoreFunction.SigmoidFunction(pivot, exp))
    {
    }

    private IntervalQuery(string field, IntervalsSource intervalsSource, IntervalScoreFunction scoreFunction)
    {
        Objects.RequireNonNull(field, "null field aren't accepted");
        Objects.RequireNonNull(intervalsSource, "null intervalsSource aren't accepted");
        Objects.RequireNonNull(scoreFunction, "null searchStrategy aren't accepted");
        this.field = field;
        this.intervalsSource = intervalsSource;
        this.scoreFunction = scoreFunction;
    }

    /// <summary>
    /// The field to query
    /// </summary>
    public string GetField()
    {
        return field;
    }

    public override string ToString(string field)
    {
        return (!GetField().Equals(field) ? GetField() + ":" : "") + intervalsSource.ToString();
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return new IntervalWeight(this, boost);
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(field))
        {
            intervalsSource.Visit(field, visitor);
        }
    }

    public override bool Equals(Query o)
    {
        if (this == o)
            return true;
        if (o == null || !SameClassAs(o))
            return false;
        IntervalQuery that = (IntervalQuery)(o);
        return Objects.Equals(field, that.field) && Objects.Equals(intervalsSource, that.intervalsSource);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(field?.GetHashCode() ?? 0, intervalsSource?.GetHashCode() ?? 0);
    }

    private class IntervalWeight : Weight
    {
        internal readonly float boost;
        public IntervalWeight(IntervalQuery pclass, float boost) : base(pclass)
        {
            this.pclass = pclass;
            this.boost = boost;
        }

        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            IntervalScorer scorer = (IntervalScorer)(Scorer(context));
            if (scorer != null)
            {
                int newDoc = scorer.GetEnumerator().Advance(doc);
                if (newDoc == doc)
                {
                    float freq = scorer.Freq();
                    return this.pclass.scoreFunction.Explain(pclass.ToString(), boost, freq);
                }
            }

            return Explanation.NoMatch("no matching intervals");
        }

        public override Matches Matches(LeafReaderContext context, int doc)
        {
            return MatchesUtils.ForField(this.pclass.field, (() =>
            {
                MatchesIterator mi = this.pclass.intervalsSource.Matches(this.pclass.field, context, doc);
                if (mi == null)
                {
                    return null;
                }

                return new AnonymousFilterMatchesIterator(mi, this);
            }));
        }

        private sealed class AnonymousFilterMatchesIterator : FilterMatchesIterator
        {
            public override Query GetQuery()
            {
                return new IntervalQuery(this.pclass.pclass.field, this.pclass.pclass.intervalsSource);
            }

            private readonly Lucene.Search.MatchesIterator mi;
            private readonly IntervalWeight pclass;
            public AnonymousFilterMatchesIterator(Lucene.Search.MatchesIterator mi, IntervalWeight pclass) : base(mi)
            {
                this.mi = mi;
                this.pclass = pclass;
            }
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            IntervalIterator intervals = this.pclass.intervalsSource.Intervals(this.pclass.field, context);
            if (intervals == null)
            {
                return null;
            }

            var scorer = new IntervalScorer(intervals, this.pclass.intervalsSource.MinExtent(), boost, this.pclass.scoreFunction);
            return new DefaultScorerSupplier(scorer);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return true;
        }

        private readonly IntervalQuery pclass;
    }
}