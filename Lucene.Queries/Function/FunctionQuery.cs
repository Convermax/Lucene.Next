using Lucene.Index;
using Lucene.Search;

namespace Lucene.Queries.Function;

/// <summary>
/// Returns a score for each document based on a ValueSource, often some function of the value of a
/// field.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="ValueSourceScorer"/>
public class FunctionQuery : Query
{
    internal readonly ValueSource func;
    /// <summary>
    /// </summary>
    /// <param name = "func">defines the function to be used for scoring</param>
    public FunctionQuery(ValueSource func)
    {
        this.func = func;
    }

    /// <summary>
    /// </summary>
    /// <returns>The associated ValueSource</returns>
    public virtual ValueSource GetValueSource()
    {
        return func;
    }

    /// <summary>
    /// Creates FunctionQuery scorer instances
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    protected class FunctionWeight : Weight
    {
        protected readonly IndexSearcher searcher;
        protected internal readonly float boost;
        protected internal readonly Dictionary<object, object> context;
        public FunctionWeight(FunctionQuery pclass, IndexSearcher searcher, float boost) : base(pclass)
        {
            this.searcher = searcher;
            this.pclass = pclass;
            this.context = ValueSource.NewContext(searcher);
            this.pclass.func.CreateWeight(context, searcher);
            this.boost = boost;
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            var scorer = new AllScorer(pclass, context, this, boost);
            return new DefaultScorerSupplier(scorer);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return false;
        }

        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            return ((AllScorer)Scorer(context)).Explain(doc);
        }

        private readonly FunctionQuery pclass;
    }

    public override void Visit(QueryVisitor visitor)
    {
        visitor.VisitLeaf(this);
    }

    /// <summary>
    /// Scores all documents, applying the function to each document
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    protected class AllScorer : Scorer
    {
        internal readonly IndexReader reader;
        internal readonly FunctionWeight weight;
        internal readonly int maxDoc;
        internal readonly float boost;
        internal readonly DocIdSetIterator iterator;
        internal readonly FunctionValues vals;
        public AllScorer(FunctionQuery pclass, LeafReaderContext context, FunctionWeight w, float boost)
        {
            this.pclass = pclass;
            this.weight = w;
            this.boost = boost;
            this.reader = context.Reader();
            this.maxDoc = reader.MaxDoc();
            iterator = DocIdSetIterator.All(context.Reader().MaxDoc());
            vals = this.pclass.func.GetValues(weight.context, context);
        }

        public override DocIdSetIterator GetEnumerator()
        {
            return iterator;
        }

        public override int DocID()
        {
            return iterator.DocID();
        }

        public override float Score()
        {
            float val = vals.FloatVal(DocID());
            if (val >= 0 == false)
            {
                // this covers NaN as well since comparisons with NaN return false
                return 0;
            }
            else
            {
                return boost * val;
            }
        }

        public override float GetMaxScore(int upTo)
        {
            return float.PositiveInfinity;
        }

        public virtual Explanation Explain(int doc)
        {
            Explanation expl = vals.Explain(doc);
            if (expl.GetValue().FloatValue() < 0)
            {
                expl = Explanation.Match(0, "truncated score, max of:", Explanation.Match(0F, "minimum score"), expl);
            }
            else if (float.IsNaN(expl.GetValue().FloatValue()))
            {
                expl = Explanation.Match(0, "score, computed as (score == NaN ? 0 : score) since NaN is an illegal score from:", expl);
            }

            return Explanation.Match(boost * expl.GetValue().FloatValue(), "FunctionQuery(" + this.pclass.func + "), product of:", vals.Explain(doc), Explanation.Match(weight.boost, "boost"));
        }

        private readonly FunctionQuery pclass;
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return new FunctionQuery.FunctionWeight(this, searcher, boost);
    }

    /// <summary>
    /// Prints a user-readable version of this query.
    /// </summary>
    public override string ToString(string field)
    {
        return func.ToString();
    }

    /// <summary>
    /// Returns true if <c>o</c> is equal to this.
    /// </summary>
    public override bool Equals(Query other)
    {
        return SameClassAs(other) && func.Equals(((FunctionQuery)other).func);
    }

    public override int GetHashCode()
    {
        return ClassHash() ^ func.GetHashCode();
    }
}
