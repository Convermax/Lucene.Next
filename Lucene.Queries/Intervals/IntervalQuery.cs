using Lucene.Index;
using Lucene.Search;

namespace Lucene.Queries.Intervals;

/// <summary>
/// <para>
/// A query that retrieves documents containing intervals returned from an <see cref="IntervalsSource"/>
/// </para>
/// <para>
/// Static constructor functions for various different sources can be found in the <see cref="Intervals"/> class
/// </para>
/// <para>
/// Scores for this query are computed as a function of the sloppy frequency of intervals
/// appearing in a particular document. Sloppy frequency is calculated from the number of matching
/// intervals, and their width, with wider intervals contributing lower values. The scores can be
/// adjusted with two optional parameters:
/// </para>
/// <list type="bullet">
/// <item><description>pivot - the sloppy frequency value at which the overall score of the document will equal
///       0.5. The default value is 1</description></item>
/// <item><description>exp - higher values of this parameter make the function grow more slowly below the pivot
///       and faster higher than the pivot. The default value is 1</description></item>
/// </list>
/// <para>
/// Optimal values for both pivot and exp depend on the type of queries and corpus of documents being
/// queried.
/// </para>
/// <para>
/// Scores are bounded to between 0 and 1. For higher contributions, wrap the query in a <c>Lucene.Search.BoostQuery</c>
/// </para>
/// </summary>
public sealed class IntervalQuery : Query
{
    private readonly string field;
    private readonly IntervalsSource intervalsSource;
    private readonly IntervalScoreFunction scoreFunction;
    /// <summary>
    /// Create a new IntervalQuery
    /// </summary>
    /// <param name="field">the field to query</param>
    /// <param name="intervalsSource">an <see cref="IntervalsSource"/> to retrieve intervals from</param>
    public IntervalQuery(string field, IntervalsSource intervalsSource) : this(field, intervalsSource, IntervalScoreFunction.SaturationFunction(1))
    {
    }

    /// <summary>
    /// Create a new IntervalQuery with a scoring pivot
    /// </summary>
    /// <param name="field">the field to query</param>
    /// <param name="intervalsSource">an <see cref="IntervalsSource"/> to retrieve intervals from</param>
    /// <param name="pivot">the sloppy frequency value at which the score will be 0.5, must be within (0,
    ///     +Infinity)</param>
    public IntervalQuery(string field, IntervalsSource intervalsSource, float pivot) : this(field, intervalsSource, IntervalScoreFunction.SaturationFunction(pivot))
    {
    }

    /// <summary>
    /// Create a new IntervalQuery with a scoring pivot and exponent
    /// </summary>
    /// <param name="field">the field to query</param>
    /// <param name="intervalsSource">an <see cref="IntervalsSource"/> to retrieve intervals from</param>
    /// <param name="pivot">the sloppy frequency value at which the score will be 0.5, must be within (0,
    ///     +Infinity)</param>
    /// <param name="exp">exponent, higher values make the function grow slower before 'pivot' and faster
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
        IntervalQuery that = (IntervalQuery)o;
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
            IntervalScorer scorer = (IntervalScorer)Scorer(context);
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

        public override IMatches Matches(LeafReaderContext context, int doc)
        {
            return MatchesUtils.ForField(this.pclass.field, () =>
            {
                IMatchesIterator mi = this.pclass.intervalsSource.Matches(this.pclass.field, context, doc);
                if (mi == null)
                {
                    return null;
                }

                return new AnonymousFilterMatchesIterator(mi, this);
            });
        }

        private sealed class AnonymousFilterMatchesIterator : FilterMatchesIterator
        {
            public override Query GetQuery()
            {
                return new IntervalQuery(this.pclass.pclass.field, this.pclass.pclass.intervalsSource);
            }

            private readonly IntervalWeight pclass;
            public AnonymousFilterMatchesIterator(IMatchesIterator mi, IntervalWeight pclass) : base(mi)
            {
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
