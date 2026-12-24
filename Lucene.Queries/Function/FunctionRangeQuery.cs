using Lucene.Index;
using Lucene.Search;

namespace Lucene.Queries.Function;

/// <summary>
/// <para>
/// A Query wrapping a <see cref="ValueSource"/> that matches docs in which the values in the value source
/// match a configured range. The score is the float value. This can be a slow query if run by itself
/// since it must visit all docs; ideally it's combined with other queries. It's mostly a wrapper
/// around <see cref="FunctionValues.GetRangeScorer(LeafReaderContext, string, string, bool, bool)"/>.
/// </para>
/// <para>
/// A similar class is <c>org.apache.lucene.search.DocValuesRangeQuery</c> in the sandbox module.
/// That one is constant scoring.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="FunctionQuery">(constant scoring)</seealso>
public class FunctionRangeQuery : Query
{
    private readonly ValueSource valueSource;
    // These two are declared as strings because FunctionValues.getRangeScorer takes String args and
    // parses them.
    private readonly string lowerVal;
    private readonly string upperVal;
    private readonly bool includeLower;
    private readonly bool includeUpper;
    public FunctionRangeQuery(ValueSource valueSource, Number lowerVal, Number upperVal, bool includeLower, bool includeUpper) : this(valueSource, lowerVal == null ? null : lowerVal.ToString(), upperVal == null ? null : upperVal.ToString(), includeLower, includeUpper)
    {
    }

    public FunctionRangeQuery(ValueSource valueSource, string lowerVal, string upperVal, bool includeLower, bool includeUpper)
    {
        this.valueSource = valueSource;
        this.lowerVal = lowerVal;
        this.upperVal = upperVal;
        this.includeLower = includeLower;
        this.includeUpper = includeUpper;
    }

    public virtual ValueSource GetValueSource()
    {
        return valueSource;
    }

    public virtual string GetLowerVal()
    {
        return lowerVal;
    }

    public virtual string GetUpperVal()
    {
        return upperVal;
    }

    public virtual bool IsIncludeLower()
    {
        return includeLower;
    }

    public virtual bool IsIncludeUpper()
    {
        return includeUpper;
    }

    public override string ToString(string field)
    {
        return "frange(" + valueSource + "):" + (includeLower ? '[' : '{') + (lowerVal == null ? "*" : lowerVal) + " TO " + (upperVal == null ? "*" : upperVal) + (includeUpper ? ']' : '}');
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && EqualsTo((FunctionRangeQuery)other);
    }

    private bool EqualsTo(FunctionRangeQuery other)
    {
        return includeLower == other.includeLower && includeUpper == other.includeUpper && Objects.Equals(valueSource, other.valueSource) && Objects.Equals(lowerVal, other.lowerVal) && Objects.Equals(upperVal, other.upperVal);
    }

    public override int GetHashCode()
    {
        return ClassHash() ^ Objects.Hash(valueSource?.GetHashCode() ?? 0, lowerVal?.GetHashCode() ?? 0, upperVal?.GetHashCode() ?? 0, includeLower.GetHashCode(), includeUpper.GetHashCode());
    }

    public override void Visit(QueryVisitor visitor)
    {
        visitor.VisitLeaf(this);
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return new FunctionRangeWeight(this, searcher);
    }

    private class FunctionRangeWeight : Weight
    {
        private readonly Dictionary<object, object> vsContext;
        public FunctionRangeWeight(FunctionRangeQuery pclass, IndexSearcher searcher) : base(pclass)
        {
            this.pclass = pclass;
            vsContext = ValueSource.NewContext(searcher);
            this.pclass.// callback on valueSource tree
            valueSource.CreateWeight(vsContext, searcher);
        }

        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            FunctionValues functionValues = this.pclass.valueSource.GetValues(vsContext, context);
            // note: by using ValueSourceScorer directly, we avoid calling scorer.advance(doc) and
            // checking if true, which can be slow since if that doc doesn't match, it has to linearly
            // find the next matching
            ValueSourceScorer scorer = (ValueSourceScorer)Scorer(context);
            if (scorer.Matches(doc))
            {
                scorer.GetEnumerator().Advance(doc);
                return Explanation.Match(scorer.Score(), pclass.ToString(), functionValues.Explain(doc));
            }
            else
            {
                return Explanation.NoMatch(pclass.ToString(), functionValues.Explain(doc));
            }
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            FunctionValues functionValues = this.pclass.valueSource.GetValues(vsContext, context);
            var scorer = functionValues.GetRangeScorer(context, this.pclass.lowerVal, this.pclass.upperVal, this.pclass.includeLower, this.pclass.includeUpper);
            return new DefaultScorerSupplier(scorer);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return false;
        }

        private readonly FunctionRangeQuery pclass;
    }
}
